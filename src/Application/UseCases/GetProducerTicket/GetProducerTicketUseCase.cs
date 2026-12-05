using Application.UseCases.Base;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerTicket.Inputs;
using Application.UseCases.GetProducerTicket.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerTicket;

/// <summary>
/// Detalhe de um ingresso da produtora (RQ#0002, contrato v3). Só leitura, sem <c>IUnitOfWork</c> e sem funil de métricas.
/// Ingresso de outra produtora ou inexistente responde o mesmo 404 (não vaza existência).
/// </summary>
public sealed class GetProducerTicketUseCase : IUseCase<GetProducerTicketUseCaseInput, ProducerTicketOutput>
{
    public const string TICKET_NOT_FOUND_NOTIFICATION_CODE = "TICKET_NOT_FOUND";
    private const string TICKET_NOT_FOUND_NOTIFICATION_MESSAGE = "O ingresso informado não foi encontrado.";

    public const string GET_PRODUCER_TICKET_CANCELED_NOTIFICATION_CODE = "GET_PRODUCER_TICKET_CANCELED";
    private const string GET_PRODUCER_TICKET_CANCELED_NOTIFICATION_MESSAGE = "A consulta do ingresso foi cancelada.";

    private const string INVALID_IDENTIFIER = "inválido";

    private readonly ISalesRepository _salesRepository;
    private readonly ILogger<GetProducerTicketUseCase> _logger;

    public GetProducerTicketUseCase(ISalesRepository salesRepository, ILogger<GetProducerTicketUseCase> logger)
    {
        _salesRepository = salesRepository;
        _logger = logger;
    }

    public async Task<MethodResult<ProducerTicketOutput>> ExecuteAsync(GetProducerTicketUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);

        try
        {
            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult);

            if (validationResult.IsError)
            {
                GetProducerTicketLog.InvalidData(_logger, string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

                return MethodResult<ProducerTicketOutput>.Error(validationResult.Notifications);
            }

            // O filtro usa o produtor do token (claim producer_id), nunca o slug da rota.
            var ticket = await _salesRepository.GetTicketByProducerAsync(input.ProducerId.Value, input.TicketId.Value, cancellationToken);

            if (ticket is null)
            {
                GetProducerTicketLog.NotFound(_logger, input.TicketId.Value, input.ProducerId.Value, auditableInfo.ExecutionUser);

                return MethodResult<ProducerTicketOutput>.Error([Notification.Error(TICKET_NOT_FOUND_NOTIFICATION_CODE, TICKET_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            var output = ToOutput(ticket);

            GetProducerTicketLog.Served(_logger, input.TicketId.Value, ticket.OrderCode, input.ProducerId.Value, auditableInfo.ExecutionUser);

            return MethodResult<ProducerTicketOutput>.Success(output);
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<ProducerTicketOutput>.Error([Notification.Error(GET_PRODUCER_TICKET_CANCELED_NOTIFICATION_CODE, GET_PRODUCER_TICKET_CANCELED_NOTIFICATION_MESSAGE)]);

            // Só o tipo da exceção: a mensagem crua pode trazer parâmetros. Entrada inválida não é ecoada no log.
            GetProducerTicketLog.Failed(
                _logger,
                ex.GetType().Name,
                input.TicketId.IsValid ? input.TicketId.Value.ToString() : INVALID_IDENTIFIER,
                input.ProducerId.IsValid ? input.ProducerId.Value.ToString() : INVALID_IDENTIFIER,
                auditableInfo.IsValid ? auditableInfo.ExecutionUser : null);

            throw;
        }
    }

    private static ProducerTicketOutput ToOutput(SalesTicketDetailModel ticket)
        => new(
            TicketId: TicketIdValueObject.Build(ticket.TicketId.ToString()),
            Code: TicketCodeValueObject.Build(ticket.Code),
            Status: ProducerSalesOrderLabelMapper.ToTicketStatus(TicketStatusValueObject.Build(ticket.Status).Value),
            OrderCode: OrderCodeValueObject.Build(ticket.OrderCode),
            Event: new ProducerTicketEventOutput(Id: EventIdValueObject.Build(ticket.EventId.ToString())),
            BatchName: BatchNameValueObject.Build(ticket.BatchName),
            Buyer: new ProducerTicketBuyerOutput(
                Name: FullNameValueObject.Build(ticket.BuyerName),
                Email: EmailValueObject.Build(ticket.BuyerEmail),
                Cpf: ticket.BuyerDocument),
            IssuedAt: DateTimeValueObject.Build(DateTime.SpecifyKind(ticket.IssuedAt, DateTimeKind.Utc)));
}
