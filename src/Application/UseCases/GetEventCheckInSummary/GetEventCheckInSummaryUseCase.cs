using Application.UseCases.Base;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetEventCheckInSummary.Inputs;
using Application.UseCases.GetEventCheckInSummary.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetEventCheckInSummary;

/// <summary>
/// Resumo da portaria de um evento (REQ18): ingressos emitidos e entradas. Só leitura, sem <c>IUnitOfWork</c> e sem funil de métricas.
/// Evento inexistente ou de outra produtora responde o mesmo 404.
/// </summary>
public sealed class GetEventCheckInSummaryUseCase : IUseCase<GetEventCheckInSummaryUseCaseInput, EventCheckInSummaryOutput>
{
    public const string EVENT_NOT_FOUND_NOTIFICATION_CODE = "EVENT_NOT_FOUND";
    private const string EVENT_NOT_FOUND_NOTIFICATION_MESSAGE = "O evento informado não existe.";

    public const string GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_CODE = "GET_EVENT_CHECK_IN_SUMMARY_CANCELED";
    private const string GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_MESSAGE = "A consulta do resumo da portaria foi cancelada.";

    private readonly IProducerRepository _producerRepository;
    private readonly ITicketCheckInRepository _ticketCheckInRepository;
    private readonly ILogger<GetEventCheckInSummaryUseCase> _logger;

    public GetEventCheckInSummaryUseCase(
        IProducerRepository producerRepository,
        ITicketCheckInRepository ticketCheckInRepository,
        ILogger<GetEventCheckInSummaryUseCase> logger)
    {
        _producerRepository = producerRepository;
        _ticketCheckInRepository = ticketCheckInRepository;
        _logger = logger;
    }

    public async Task<MethodResult<EventCheckInSummaryOutput>> ExecuteAsync(GetEventCheckInSummaryUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);

        try
        {
            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult);

            if (validationResult.IsError)
            {
                GetEventCheckInSummaryLog.InvalidData(_logger, string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

                return MethodResult<EventCheckInSummaryOutput>.Error(validationResult.Notifications);
            }

            var producerId = await _producerRepository.GetIdBySlugForReadAsync(input.ProducerSlug.Value, cancellationToken);

            // O resumo filtra por produtora na própria consulta: evento de outra produtora volta sem linha, como inexistente.
            var summary = producerId is null
                ? null
                : await _ticketCheckInRepository.GetSummaryAsync(producerId.Value, input.EventId.Value, cancellationToken);

            if (summary is null)
            {
                GetEventCheckInSummaryLog.NotFound(_logger, input.EventId.Value, producerId ?? Guid.Empty);

                return MethodResult<EventCheckInSummaryOutput>.Error([Notification.Error(EVENT_NOT_FOUND_NOTIFICATION_CODE, EVENT_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            GetEventCheckInSummaryLog.Served(_logger, input.EventId.Value, producerId!.Value, auditableInfo.ExecutionUser);

            return MethodResult<EventCheckInSummaryOutput>.Success(new EventCheckInSummaryOutput(
                IssuedQuantity: CheckInCountValueObject.Build(summary.IssuedQuantity),
                AdmittedQuantity: CheckInCountValueObject.Build(summary.AdmittedQuantity)));
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<EventCheckInSummaryOutput>.Error([Notification.Error(GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_CODE, GET_EVENT_CHECK_IN_SUMMARY_CANCELED_NOTIFICATION_MESSAGE)]);

            GetEventCheckInSummaryLog.Failed(_logger, ex.GetType().Name);

            throw;
        }
    }
}
