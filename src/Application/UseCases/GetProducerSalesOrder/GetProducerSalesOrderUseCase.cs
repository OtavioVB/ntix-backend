using Application.UseCases.Base;
using Application.UseCases.Base.Events;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.GetProducerSalesOrder;

/// <summary>
/// Detalhe de um pedido pago da produtora (RQ#0001). Só leitura, sem <c>IUnitOfWork</c> e sem funil de métricas.
/// Pedido de outra produtora ou inexistente responde o mesmo 404 (não vaza existência).
/// </summary>
public sealed class GetProducerSalesOrderUseCase : IUseCase<GetProducerSalesOrderUseCaseInput, ProducerSalesOrderOutput>
{
    public const string SALES_ORDER_NOT_FOUND_NOTIFICATION_CODE = "SALES_ORDER_NOT_FOUND";
    private const string SALES_ORDER_NOT_FOUND_NOTIFICATION_MESSAGE = "O pedido informado não foi encontrado.";

    public const string GET_PRODUCER_SALES_ORDER_CANCELED_NOTIFICATION_CODE = "GET_PRODUCER_SALES_ORDER_CANCELED";
    private const string GET_PRODUCER_SALES_ORDER_CANCELED_NOTIFICATION_MESSAGE = "A consulta do pedido foi cancelada.";

    private const string INVALID_IDENTIFIER = "inválido";

    private readonly ISalesRepository _salesRepository;
    private readonly ILogger<GetProducerSalesOrderUseCase> _logger;

    public GetProducerSalesOrderUseCase(ISalesRepository salesRepository, ILogger<GetProducerSalesOrderUseCase> logger)
    {
        _salesRepository = salesRepository;
        _logger = logger;
    }

    public async Task<MethodResult<ProducerSalesOrderOutput>> ExecuteAsync(GetProducerSalesOrderUseCaseInput input, AuditableInfoValueObject auditableInfo, CancellationToken cancellationToken = default)
    {
        using var auditableScope = _logger.BeginAuditableScope(auditableInfo);

        try
        {
            var validationResult = MethodResult.Factory(input.GetInputValidation(), auditableInfo.MethodResult);

            if (validationResult.IsError)
            {
                GetProducerSalesOrderLog.InvalidData(_logger, string.Join(", ", validationResult.Notifications.Select(notification => notification.Code)));

                return MethodResult<ProducerSalesOrderOutput>.Error(validationResult.Notifications);
            }

            // O filtro usa o produtor do token (claim producer_id), nunca o slug da rota.
            var order = await _salesRepository.GetOrderByProducerAsync(input.ProducerId.Value, input.OrderCode.Value, cancellationToken);

            if (order is null)
            {
                GetProducerSalesOrderLog.NotFound(_logger, input.OrderCode.Value, input.ProducerId.Value, auditableInfo.ExecutionUser);

                return MethodResult<ProducerSalesOrderOutput>.Error([Notification.Error(SALES_ORDER_NOT_FOUND_NOTIFICATION_CODE, SALES_ORDER_NOT_FOUND_NOTIFICATION_MESSAGE)]);
            }

            var output = ToOutput(order);

            GetProducerSalesOrderLog.Served(_logger, input.OrderCode.Value, input.ProducerId.Value, auditableInfo.ExecutionUser, output.Items.Count);

            return MethodResult<ProducerSalesOrderOutput>.Success(output);
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException || cancellationToken.IsCancellationRequested)
                return MethodResult<ProducerSalesOrderOutput>.Error([Notification.Error(GET_PRODUCER_SALES_ORDER_CANCELED_NOTIFICATION_CODE, GET_PRODUCER_SALES_ORDER_CANCELED_NOTIFICATION_MESSAGE)]);

            // Só o tipo da exceção: a mensagem crua pode trazer parâmetros. Entrada inválida não é ecoada no log.
            GetProducerSalesOrderLog.Failed(
                _logger,
                ex.GetType().Name,
                input.OrderCode.IsValid ? input.OrderCode.Value : INVALID_IDENTIFIER,
                input.ProducerId.IsValid ? input.ProducerId.Value.ToString() : INVALID_IDENTIFIER,
                auditableInfo.IsValid ? auditableInfo.ExecutionUser : null);

            throw;
        }
    }

    // RN6 do REQ17: o valor unitário é o congelado no pedido, não o preço atual do lote.
    private static ProducerSalesOrderOutput ToOutput(SalesOrderDetailModel order)
        => new(
            OrderCode: OrderCodeValueObject.Build(order.OrderCode),
            PaidAt: DateTimeValueObject.Build(DateTime.SpecifyKind(order.PaidAt, DateTimeKind.Utc)),
            Status: ProducerSalesOrderLabelMapper.ToOrderStatus(OrderStatusValueObject.Build(order.Status).Value),
            Channel: ProducerSalesOrderLabelMapper.ToChannel(SalesChannelValueObject.Build(order.SalesChannel)),
            Event: ToEvent(order.Event),
            Financial: ToFinancial(order.TotalAmount),
            Quantity: OrderItemQuantityValueObject.Build(order.Items.Sum(item => item.Quantity)),
            Buyer: new GetProducerSalesOrderBuyerOutput(
                Name: FullNameValueObject.Build(order.BuyerName),
                Email: EmailValueObject.Build(order.BuyerEmail),
                Cpf: order.BuyerDocument),
            Items: order.Items.Select(ToItem).ToArray(),
            Tickets: order.Tickets.Select(ToTicket).ToArray(),
            Payment: order.Payment is null ? null : ToPayment(order.Payment),
            Integration: order.Integration is null ? null : ToIntegration(order.Integration));

    // RQ#0002 (contrato v4): o detalhe devolve só o identificador do evento; o cartão do evento é uma consulta apartada.
    private static GetProducerSalesOrderEventOutput ToEvent(SalesOrderDetailEventModel eventDetail)
        => new(Id: EventIdValueObject.Build(eventDetail.Id.ToString()));

    // RQ#0002 (contrato v3): sem regra de taxa, plataforma e afiliado valem zero, e o líquido é o subtotal menos as taxas.
    private static ProducerSalesOrderFinancialOutput ToFinancial(decimal totalAmount)
    {
        var subtotalCents = EventConversions.ToCents(totalAmount);
        const long platformFeeCents = 0;
        const long affiliateFeeCents = 0;

        return new(
            SubtotalCents: CentsValueObject.Build(subtotalCents),
            PlatformFeeCents: CentsValueObject.Build(platformFeeCents),
            AffiliateFeeCents: CentsValueObject.Build(affiliateFeeCents),
            NetCents: CentsValueObject.Build(subtotalCents - platformFeeCents - affiliateFeeCents),
            Status: ProducerSalesOrderLabelMapper.ToFinancialStatus());
    }

    private static GetProducerSalesOrderItemOutput ToItem(SalesOrderDetailItemModel item)
        => new(
            BatchName: BatchNameValueObject.Build(item.BatchName),
            Quantity: OrderItemQuantityValueObject.Build(item.Quantity),
            UnitPriceCents: CentsValueObject.Build(EventConversions.ToCents(item.UnitPrice)),
            TotalCents: CentsValueObject.Build(EventConversions.ToCents(item.UnitPrice * item.Quantity)));

    private static GetProducerSalesOrderPaymentOutput ToPayment(SalesOrderPaymentModel payment)
        => new(
            Method: ProducerSalesOrderLabelMapper.ToPaymentMethod(PaymentMethodValueObject.Build(payment.PaymentMethod).Value),
            Status: ProducerSalesOrderLabelMapper.ToPaymentStatus(PaymentStatusValueObject.Build(payment.Status).Value));

    // RQ#0002 (contrato v4): o código do fornecedor escolhe o logo no front; a observação da integração saiu do contrato.
    private static ProducerSalesOrderIntegrationOutput ToIntegration(SalesOrderIntegrationModel integration)
        => new(
            ProviderCode: ProviderCodeValueObject.Build(integration.ProviderCode),
            ProviderName: ProviderNameValueObject.Build(integration.ProviderName),
            IntegrationName: IntegrationNameValueObject.Build(integration.IntegrationName));

    private static ProducerSalesOrderTicketOutput ToTicket(SalesOrderTicketModel ticket)
        => new(
            Code: TicketCodeValueObject.Build(ticket.Code),
            Id: TicketIdValueObject.Build(ticket.Id.ToString()));
}
