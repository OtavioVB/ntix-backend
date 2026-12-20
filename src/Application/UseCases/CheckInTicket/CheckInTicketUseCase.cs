using Application.UseCases.Base;
using Application.UseCases.Base.Events;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Domain.BoundedContexts.EventContext.Entities;
using Domain.BoundedContexts.OrderContext.Entities;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.CrossCutting.NotificationContext.Interfaces;
using Domain.ValueObjects;
using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Events.Interfaces;
using Infra.PostgreSql.Repositories.Events.Models;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Application.UseCases.CheckInTicket;

/// <summary>
/// Check-in de um ingresso na portaria (REQ18, RN1 a RN12). Numa transação: confere o evento e o ingresso da produtora (com trava no ingresso),
/// aplica as regras do domínio, marca o ingresso como utilizado e grava o snapshot. A recusa desfaz a transação e devolve a notificação,
/// com o <c>refusal</c> quando a tela precisa dos dados.
/// </summary>
public sealed class CheckInTicketUseCase : IUseCase<CheckInTicketUseCaseInput, CheckInTicketOutput>
{
    public const string EVENT_NOT_FOUND_NOTIFICATION_CODE = "EVENT_NOT_FOUND";
    private const string EVENT_NOT_FOUND_NOTIFICATION_MESSAGE = "O evento informado não existe.";

    public const string TICKET_NOT_FOUND_NOTIFICATION_CODE = "TICKET_NOT_FOUND";
    private const string TICKET_NOT_FOUND_NOTIFICATION_MESSAGE = "O ingresso informado não foi encontrado.";

    public const string CHECK_IN_TICKET_CANCELED_NOTIFICATION_CODE = "CHECK_IN_TICKET_CANCELED";
    private const string CHECK_IN_TICKET_CANCELED_NOTIFICATION_MESSAGE = "A validação do ingresso foi cancelada.";

    private readonly IProducerRepository _producerRepository;
    private readonly IProducerUserRepository _producerUserRepository;
    private readonly IEventRepository _eventRepository;
    private readonly ITicketCheckInRepository _ticketCheckInRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CheckInTicketUseCase> _logger;

    public CheckInTicketUseCase(
        IProducerRepository producerRepository,
        IProducerUserRepository producerUserRepository,
        IEventRepository eventRepository,
        ITicketCheckInRepository ticketCheckInRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<CheckInTicketUseCase> logger)
    {
        _producerRepository = producerRepository;
        _producerUserRepository = producerUserRepository;
        _eventRepository = eventRepository;
        _ticketCheckInRepository = ticketCheckInRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<MethodResult<CheckInTicketOutput>> ExecuteAsync(CheckInTicketUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);
        using var activity = CheckInTicketDiagnostics.ACTIVITY_SOURCE.StartAuditableActivity("CheckInTicket", auditableInfo);

        try
        {
            // O usuário que valida vem do token (sub), nunca de corpo ou rota.
            var producerUserId = IdValueObject.Build(auditableInfo.IsValid ? auditableInfo.ExecutionUser : null);

            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult, producerUserId.MethodResult);

            if (validationResult.IsError)
                return InvalidData(validationResult);

            var now = GetPersistedUtcNow();

            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var producerId = await _producerRepository.GetIdBySlugAsync(input.ProducerSlug.Value, cancellationToken);

            var eventModel = producerId is null
                ? null
                : await _eventRepository.GetByIdAsync(producerId.Value, input.EventId.Value, cancellationToken);

            if (eventModel is null)
                return await RejectAsync(input.EventId.Value, CheckInTicketDiagnostics.OUTCOME_REFUSED, [Notification.Error(EVENT_NOT_FOUND_NOTIFICATION_CODE, EVENT_NOT_FOUND_NOTIFICATION_MESSAGE)]);

            // Defesa em profundidade: o usuário do token precisa ser desta produtora. Outro caso responde como evento inexistente, sem vazar.
            var producerUser = await _producerUserRepository.GetByIdAsync(producerUserId.Value, cancellationToken);

            if (producerUser is null || producerUser.ProducerId != producerId!.Value)
            {
                CheckInTicketLog.ExecutorOutsideProducer(_logger, producerUserId.Value, producerId!.Value);

                return await RejectAsync(input.EventId.Value, CheckInTicketDiagnostics.OUTCOME_REFUSED, [Notification.Error(EVENT_NOT_FOUND_NOTIFICATION_CODE, EVENT_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            // Trava no ingresso (RN12): a segunda leitura simultânea espera e vê o ingresso já utilizado.
            var ticketModel = await _ticketCheckInRepository.GetTicketForCheckInAsync(producerId.Value, input.TicketCode.Value, cancellationToken);

            if (ticketModel is null)
                return await RejectAsync(input.EventId.Value, CheckInTicketDiagnostics.OUTCOME_REFUSED, [Notification.Error(TICKET_NOT_FOUND_NOTIFICATION_CODE, TICKET_NOT_FOUND_NOTIFICATION_MESSAGE)]);

            var eventEntity = EventConversions.ToEvent(eventModel);
            var eventId = IdValueObject.Build(eventModel.Id.ToString());
            var ticket = ToTicket(ticketModel);

            var checkInResult = ValidateCheckIn(ticket, eventId, eventEntity, now);

            if (checkInResult.IsError)
                return await RejectCheckInAsync(checkInResult, ticketModel, eventModel.Id, cancellationToken);

            var checkIn = checkInResult.Output!;

            // Barreira condicional: se a baixa não mudou nenhuma linha, outra transação já marcou o ingresso.
            if (!await _ticketCheckInRepository.MarkAsUsedAsync(ticketModel.Id, cancellationToken))
            {
                var usedTicketResult = ValidateCheckIn(ticket with { Status = TicketStatus.USED }, eventId, eventEntity, now);

                return await RejectCheckInAsync(usedTicketResult, ticketModel, eventModel.Id, cancellationToken);
            }

            await _ticketCheckInRepository.InsertAsync(
                BuildTicketCheckInModel(ticketModel, eventModel, producerUser, producerId.Value, checkIn, input.Device, auditableInfo.CorrelationId),
                cancellationToken);

            await _unitOfWork.CommitAsync(cancellationToken);

            RecordOutcome(CheckInTicketDiagnostics.OUTCOME_CHECKED_IN);

            CheckInTicketLog.CheckedIn(
                logger: _logger,
                checkInId: checkIn.Id.Value,
                ticketId: ticketModel.Id,
                eventId: eventModel.Id,
                producerId: producerId.Value,
                producerUserId: producerUser.Id);

            return MethodResult<CheckInTicketOutput>.Success(BuildOutput(ticketModel, producerUser, checkIn));
        }
        catch (Exception ex)
        {
            await RollbackAsync();

            if (IsCanceled(ex, cancellationToken))
                return CanceledResult(input);

            LogFailure(input, ex);

            throw;
        }
    }

    // O PostgreSQL guarda microssegundos: o instante é truncado para a resposta ser igual ao que fica gravado.
    private DateTime GetPersistedUtcNow()
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        return now.AddTicks(-(now.Ticks % 10));
    }

    // Ingresso e evento conferidos pelo domínio, na ordem das regras (RN4 a RN9).
    private static MethodResult<TicketCheckIn> ValidateCheckIn(Ticket ticket, IdValueObject eventId, Event eventEntity, DateTime now)
        => ticket.CheckIn(
            eventId: eventId,
            eventStatus: eventEntity.Status,
            startsAt: eventEntity.Details.Period.StartsAt,
            endsAt: eventEntity.Details.Period.EndsAt,
            now: now);

    private static TicketCheckInModel BuildTicketCheckInModel(
        TicketForCheckInModel ticketModel,
        EventModel eventModel,
        ProducerUserModel producerUser,
        Guid producerId,
        TicketCheckIn checkIn,
        CheckInDeviceValueObject device,
        Guid correlationId)
        => new(
            Id: checkIn.Id.Value,
            TicketId: ticketModel.Id,
            TicketCode: ticketModel.Code,
            EventId: eventModel.Id,
            ProducerId: producerId,
            EventTitle: eventModel.Title,
            ProducerUserId: producerUser.Id,
            ProducerUserName: producerUser.Name,
            CustomerId: ticketModel.CustomerId,
            CustomerName: ticketModel.CustomerName,
            BatchName: ticketModel.BatchName,
            CheckedInAt: checkIn.CheckedInAt.Value,
            IpAddress: device.IpAddress.IsValid ? device.IpAddress.Value : null,
            UserAgent: device.UserAgent.IsValid ? device.UserAgent.Value : null,
            BrowserName: device.BrowserName.IsValid ? device.BrowserName.Value : null,
            BrowserVersion: device.BrowserVersion.IsValid ? device.BrowserVersion.Value : null,
            OperatingSystem: device.OperatingSystem.IsValid ? device.OperatingSystem.Value : null,
            OperatingSystemVersion: device.OperatingSystemVersion.IsValid ? device.OperatingSystemVersion.Value : null,
            DeviceBrand: device.DeviceBrand.IsValid ? device.DeviceBrand.Value : null,
            DeviceModel: device.DeviceModel.IsValid ? device.DeviceModel.Value : null,
            CreatedCorrelationId: correlationId);

    private static CheckInTicketOutput BuildOutput(TicketForCheckInModel ticketModel, ProducerUserModel producerUser, TicketCheckIn checkIn)
        => new(
            TicketCode: TicketCodeValueObject.Build(ticketModel.Code),
            CustomerName: FullNameValueObject.Build(ticketModel.CustomerName),
            BatchName: BatchNameValueObject.Build(ticketModel.BatchName),
            CheckedInAt: checkIn.CheckedInAt,
            ValidatedBy: FullNameValueObject.Build(producerUser.Name));

    private MethodResult<CheckInTicketOutput> InvalidData(MethodResult validationResult)
    {
        RecordOutcome(CheckInTicketDiagnostics.OUTCOME_VALIDATION_FAILED);

        CheckInTicketLog.InvalidData(_logger, string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

        return MethodResult<CheckInTicketOutput>.Error(validationResult.Notifications);
    }

    private MethodResult<CheckInTicketOutput> CanceledResult(CheckInTicketUseCaseInput input)
    {
        RecordOutcome(CheckInTicketDiagnostics.OUTCOME_CANCELED);

        CheckInTicketLog.Canceled(_logger, EventIdForLog(input));

        return MethodResult<CheckInTicketOutput>.Error([Notification.Error(CHECK_IN_TICKET_CANCELED_NOTIFICATION_CODE, CHECK_IN_TICKET_CANCELED_NOTIFICATION_MESSAGE)]);
    }

    private void LogFailure(CheckInTicketUseCaseInput input, Exception ex)
    {
        // Só o tipo da exceção: a mensagem crua pode trazer parâmetros do banco.
        CheckInTicketLog.Failed(_logger, EventIdForLog(input), ex.GetType().Name);

        Activity.Current?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);

        RecordOutcome(CheckInTicketDiagnostics.OUTCOME_ERROR);
    }

    private static bool IsCanceled(Exception ex, CancellationToken cancellationToken)
        => ex is OperationCanceledException || cancellationToken.IsCancellationRequested;

    private static string EventIdForLog(CheckInTicketUseCaseInput input)
        => input.EventId.IsValid ? input.EventId.Value.ToString() : "inválido";

    private static Ticket ToTicket(TicketForCheckInModel model)
        => new(
            Id: IdValueObject.Build(model.Id.ToString()),
            OrderItemId: IdValueObject.Build(model.OrderItemId.ToString()),
            OrderId: IdValueObject.Build(model.OrderId.ToString()),
            CustomerId: IdValueObject.Build(model.CustomerId.ToString()),
            EventId: IdValueObject.Build(model.EventId.ToString()),
            Code: model.Code,
            HolderName: model.HolderName,
            Status: TicketStatusValueObject.Build(model.Status).Value,
            CreatedAt: model.CreatedAt,
            CreatedCorrelationId: IdValueObject.Build(model.CreatedCorrelationId.ToString()));

    private async Task<MethodResult<CheckInTicketOutput>> RejectCheckInAsync(MethodResult<TicketCheckIn> checkInResult, TicketForCheckInModel ticketModel, Guid eventId, CancellationToken cancellationToken)
    {
        CheckInRefusalOutput? refusal = null;

        if (checkInResult.Notifications.Any(notification => notification.Code == Ticket.TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE))
        {
            refusal = new CheckInRefusalOutput(EventName: EventTitleValueObject.Build(ticketModel.EventTitle));
        }
        else if (checkInResult.Notifications.Any(notification => notification.Code == Ticket.TICKET_ALREADY_USED_NOTIFICATION_CODE))
        {
            // Quem validou e quando vêm do snapshot gravado na primeira leitura (RN5).
            var snapshot = await _ticketCheckInRepository.GetByTicketAsync(ticketModel.Id, cancellationToken)
                ?? throw new InvalidOperationException("Ingresso utilizado sem snapshot do check-in.");

            refusal = new CheckInRefusalOutput(
                CheckedInAt: DateTimeValueObject.Build(snapshot.CheckedInAt),
                ValidatedBy: FullNameValueObject.Build(snapshot.ProducerUserName));
        }

        return await RejectAsync(eventId, CheckInTicketDiagnostics.OUTCOME_REFUSED, checkInResult.Notifications, refusal);
    }

    private async Task<MethodResult<CheckInTicketOutput>> RejectAsync(Guid eventId, string outcome, INotification[] notifications, CheckInRefusalOutput? refusal = null)
    {
        await RollbackAsync();

        RecordOutcome(outcome);

        CheckInTicketLog.Refused(_logger, eventId, string.Join(", ", notifications.Select(notification => notification.Code)));

        return refusal is null
            ? MethodResult<CheckInTicketOutput>.Error(notifications)
            : MethodResult<CheckInTicketOutput>.Error(notifications, new CheckInTicketOutput(Refusal: refusal));
    }

    private static void RecordOutcome(string outcome)
        => Activity.Current?.SetTag("ntix.outcome", outcome);

    private async Task RollbackAsync()
    {
        try
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            CheckInTicketLog.RollbackFailed(_logger, ex);
        }
    }
}
