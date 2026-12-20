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
/// com o <c>refusal</c> quando a tela precisa dos dados. Recusa de produtora e usuário conferidos é gravada depois do rollback, em transação própria
/// (contrato v2); cancelamento e erro inesperado não gravam recusa.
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
                return await InvalidDataAsync(input, auditableInfo, producerUserId, validationResult, cancellationToken);

            var now = GetPersistedUtcNow();

            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            // Produtora e usuário são conferidos antes do evento: a recusa só é gravada quando eles existem e batem (contrato v2).
            var context = await ResolveContextAsync(input, producerUserId.Value, cancellationToken);

            if (context is null || context.Event is null)
            {
                INotification[] eventNotFound = [Notification.Error(EVENT_NOT_FOUND_NOTIFICATION_CODE, EVENT_NOT_FOUND_NOTIFICATION_MESSAGE)];

                return await RejectAsync(input, CheckInTicketDiagnostics.OUTCOME_REFUSED, eventNotFound, BuildRefusal(input, auditableInfo, context, eventNotFound, now, ticket: null));
            }

            // Trava no ingresso (RN12): a segunda leitura simultânea espera e vê o ingresso já utilizado.
            var ticketModel = await _ticketCheckInRepository.GetTicketForCheckInAsync(context.ProducerId, input.TicketCode.Value, cancellationToken);

            if (ticketModel is null)
            {
                INotification[] ticketNotFound = [Notification.Error(TICKET_NOT_FOUND_NOTIFICATION_CODE, TICKET_NOT_FOUND_NOTIFICATION_MESSAGE)];

                return await RejectAsync(input, CheckInTicketDiagnostics.OUTCOME_REFUSED, ticketNotFound, BuildRefusal(input, auditableInfo, context, ticketNotFound, now, ticket: null));
            }

            var eventModel = context.Event;
            var eventEntity = EventConversions.ToEvent(eventModel);
            var eventId = IdValueObject.Build(eventModel.Id.ToString());
            var ticket = ToTicket(ticketModel);

            var checkInResult = ValidateCheckIn(ticket, eventId, eventEntity, now);

            if (checkInResult.IsError)
                return await RejectCheckInAsync(checkInResult, input, auditableInfo, context, ticketModel, now, cancellationToken);

            var checkIn = checkInResult.Output!;

            // Barreira condicional: se a baixa não mudou nenhuma linha, outra transação já marcou o ingresso.
            if (!await _ticketCheckInRepository.MarkAsUsedAsync(ticketModel.Id, cancellationToken))
            {
                var usedTicketResult = ValidateCheckIn(ticket with { Status = TicketStatus.USED }, eventId, eventEntity, now);

                return await RejectCheckInAsync(usedTicketResult, input, auditableInfo, context, ticketModel, now, cancellationToken);
            }

            await _ticketCheckInRepository.InsertAsync(
                BuildTicketCheckInModel(ticketModel, eventModel, context.ProducerUser, context.ProducerId, checkIn, input.Device, input.Location, auditableInfo.CorrelationId),
                cancellationToken);

            await _unitOfWork.CommitAsync(cancellationToken);

            RecordOutcome(CheckInTicketDiagnostics.OUTCOME_CHECKED_IN);

            CheckInTicketLog.CheckedIn(
                logger: _logger,
                checkInId: checkIn.Id.Value,
                ticketId: ticketModel.Id,
                eventId: eventModel.Id,
                producerId: context.ProducerId,
                producerUserId: context.ProducerUser.Id);

            return MethodResult<CheckInTicketOutput>.Success(BuildOutput(ticketModel, context.ProducerUser, checkIn));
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

    // Produtora da rota e usuário do token, com o evento quando existe. Nulo quando a produtora não existe ou o usuário não é dela (sem vazar).
    // Exige transação aberta, porque as consultas de produtora e usuário usam a conexão da transação.
    private async Task<CheckInContext?> ResolveContextAsync(CheckInTicketUseCaseInput input, Guid producerUserId, CancellationToken cancellationToken)
    {
        var producerId = await _producerRepository.GetIdBySlugAsync(input.ProducerSlug.Value, cancellationToken);

        if (producerId is null)
            return null;

        // Defesa em profundidade: o usuário do token precisa ser desta produtora. Outro caso responde como evento inexistente, sem vazar.
        var producerUser = await _producerUserRepository.GetByIdAsync(producerUserId, cancellationToken);

        if (producerUser is null || producerUser.ProducerId != producerId.Value)
        {
            CheckInTicketLog.ExecutorOutsideProducer(_logger, producerUserId, producerId.Value);

            return null;
        }

        var eventModel = input.EventId.IsValid
            ? await _eventRepository.GetByIdAsync(producerId.Value, input.EventId.Value, cancellationToken)
            : null;

        return new CheckInContext(producerId.Value, producerUser, eventModel);
    }

    private static TicketCheckInModel BuildTicketCheckInModel(
        TicketForCheckInModel ticketModel,
        EventModel eventModel,
        ProducerUserModel producerUser,
        Guid producerId,
        TicketCheckIn checkIn,
        CheckInDeviceValueObject device,
        OperatorLocationValueObject location,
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
            Latitude: location.Latitude.IsValid ? (decimal)location.Latitude.Value : null,
            Longitude: location.Longitude.IsValid ? (decimal)location.Longitude.Value : null,
            AccuracyMeters: location.AccuracyMeters.IsValid ? (decimal)location.AccuracyMeters.Value : null,
            CreatedCorrelationId: correlationId);

    // Recusa gravada com o que foi conferido. Código inválido vai com ticket_code nulo: só código validado chega a uma coluna.
    private static TicketCheckInRefusalModel? BuildRefusal(
        CheckInTicketUseCaseInput input,
        AuditableInfoValueObject auditableInfo,
        CheckInContext? context,
        INotification[] notifications,
        DateTime refusedAt,
        TicketForCheckInModel? ticket)
    {
        if (context is null)
            return null;

        var device = input.Device;
        var location = input.Location;

        return new TicketCheckInRefusalModel(
            Id: IdValueObject.Build().Value,
            RefusalCode: notifications[0].Code,
            RefusedAt: refusedAt,
            TicketId: ticket?.Id,
            TicketCode: input.TicketCode.IsValid ? input.TicketCode.Value : null,
            EventId: context.Event?.Id,
            ProducerId: context.ProducerId,
            EventTitle: context.Event?.Title,
            TicketEventTitle: ticket?.EventTitle,
            ProducerUserId: context.ProducerUser.Id,
            ProducerUserName: context.ProducerUser.Name,
            CustomerId: ticket?.CustomerId,
            CustomerName: ticket?.CustomerName,
            BatchName: ticket?.BatchName,
            IpAddress: device.IpAddress.IsValid ? device.IpAddress.Value : null,
            UserAgent: device.UserAgent.IsValid ? device.UserAgent.Value : null,
            BrowserName: device.BrowserName.IsValid ? device.BrowserName.Value : null,
            BrowserVersion: device.BrowserVersion.IsValid ? device.BrowserVersion.Value : null,
            OperatingSystem: device.OperatingSystem.IsValid ? device.OperatingSystem.Value : null,
            OperatingSystemVersion: device.OperatingSystemVersion.IsValid ? device.OperatingSystemVersion.Value : null,
            DeviceBrand: device.DeviceBrand.IsValid ? device.DeviceBrand.Value : null,
            DeviceModel: device.DeviceModel.IsValid ? device.DeviceModel.Value : null,
            Latitude: location.Latitude.IsValid ? (decimal)location.Latitude.Value : null,
            Longitude: location.Longitude.IsValid ? (decimal)location.Longitude.Value : null,
            AccuracyMeters: location.AccuracyMeters.IsValid ? (decimal)location.AccuracyMeters.Value : null,
            CreatedCorrelationId: auditableInfo.CorrelationId);
    }

    private static CheckInTicketOutput BuildOutput(TicketForCheckInModel ticketModel, ProducerUserModel producerUser, TicketCheckIn checkIn)
        => new(
            TicketCode: TicketCodeValueObject.Build(ticketModel.Code),
            CustomerName: FullNameValueObject.Build(ticketModel.CustomerName),
            BatchName: BatchNameValueObject.Build(ticketModel.BatchName),
            CheckedInAt: checkIn.CheckedInAt,
            ValidatedBy: FullNameValueObject.Build(producerUser.Name));

    private async Task<MethodResult<CheckInTicketOutput>> InvalidDataAsync(
        CheckInTicketUseCaseInput input,
        AuditableInfoValueObject auditableInfo,
        IdValueObject producerUserId,
        MethodResult validationResult,
        CancellationToken cancellationToken)
    {
        var notifications = validationResult.Notifications;

        // Só o código inválido com slug e usuário válidos é recusa gravada: sem eles não há produtora a quem atribuir.
        var recordsRefusal = auditableInfo.IsValid
            && input.ProducerSlug.IsValid
            && notifications.Any(notification => notification.Code == TicketCodeValueObject.TICKET_CODE_INVALID_NOTIFICATION_CODE);

        if (!recordsRefusal)
            return InvalidData(validationResult);

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        var context = await ResolveContextAsync(input, producerUserId.Value, cancellationToken);
        var refusal = BuildRefusal(input, auditableInfo, context, notifications, GetPersistedUtcNow(), ticket: null);

        if (refusal is null)
        {
            await RollbackAsync();

            return InvalidData(validationResult);
        }

        return await RejectAsync(input, CheckInTicketDiagnostics.OUTCOME_VALIDATION_FAILED, notifications, refusal);
    }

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

    private async Task<MethodResult<CheckInTicketOutput>> RejectCheckInAsync(
        MethodResult<TicketCheckIn> checkInResult,
        CheckInTicketUseCaseInput input,
        AuditableInfoValueObject auditableInfo,
        CheckInContext context,
        TicketForCheckInModel ticketModel,
        DateTime now,
        CancellationToken cancellationToken)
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

        return await RejectAsync(
            input,
            CheckInTicketDiagnostics.OUTCOME_REFUSED,
            checkInResult.Notifications,
            BuildRefusal(input, auditableInfo, context, checkInResult.Notifications, now, ticketModel),
            refusal);
    }

    private async Task<MethodResult<CheckInTicketOutput>> RejectAsync(
        CheckInTicketUseCaseInput input,
        string outcome,
        INotification[] notifications,
        TicketCheckInRefusalModel? refusal,
        CheckInRefusalOutput? refusalOutput = null)
    {
        await RollbackAsync();

        RecordOutcome(outcome);

        CheckInTicketLog.Refused(_logger, EventIdForLog(input), string.Join(", ", notifications.Select(notification => notification.Code)));

        // Gravação da recusa só depois do rollback, em transação própria (contrato v2).
        if (refusal is not null)
            await RecordRefusalAsync(refusal);

        return refusalOutput is null
            ? MethodResult<CheckInTicketOutput>.Error(notifications)
            : MethodResult<CheckInTicketOutput>.Error(notifications, new CheckInTicketOutput(Refusal: refusalOutput));
    }

    // Falha ao gravar a recusa não muda a resposta: loga só o tipo da exceção e devolve a recusa normalmente.
    private async Task RecordRefusalAsync(TicketCheckInRefusalModel refusal)
    {
        try
        {
            await _unitOfWork.BeginTransactionAsync(CancellationToken.None);
            await _ticketCheckInRepository.InsertRefusalAsync(refusal, CancellationToken.None);
            await _unitOfWork.CommitAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            CheckInTicketLog.RefusalNotRecorded(_logger, ex.GetType().Name);

            await RollbackAsync();
        }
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

    // Produtora, usuário conferido e evento (nulo quando a produtora não tem esse evento). Só existe quando a produtora e o usuário batem.
    private sealed record CheckInContext(Guid ProducerId, ProducerUserModel ProducerUser, EventModel? Event);
}
