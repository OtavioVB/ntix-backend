using Application.UseCases.Base;
using Application.UseCases.Base.Events;
using Application.UseCases.Base.Interfaces;
using Application.UseCases.GetProducerSalesOrder.Inputs;
using Application.UseCases.GetProducerSalesOrder.Outputs;
using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.BoundedContexts.OrderContext.Enums;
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
            Channel: SalesChannelValueObject.Build(order.SalesChannel),
            Event: new ProducerSalesOrderEventOutput(
                Id: EventIdValueObject.Build(order.EventId.ToString()),
                Name: EventTitleValueObject.Build(order.EventTitle)),
            TotalCents: CentsValueObject.Build(EventConversions.ToCents(order.TotalAmount)),
            Quantity: OrderItemQuantityValueObject.Build(order.Items.Sum(item => item.Quantity)),
            Buyer: new GetProducerSalesOrderBuyerOutput(
                Name: FullNameValueObject.Build(order.BuyerName),
                Email: EmailValueObject.Build(order.BuyerEmail),
                Cpf: order.BuyerDocument),
            Items: order.Items.Select(ToItem).ToArray(),
            Tickets: order.Tickets.Select(ticket => TicketCodeValueObject.Build(ticket)).ToArray(),
            Payment: order.Payment is null ? null : ToPayment(order.Payment),
            Intermediation: ToNotAvailableIntermediation());

    private static GetProducerSalesOrderItemOutput ToItem(SalesOrderDetailItemModel item)
        => new(
            BatchName: BatchNameValueObject.Build(item.BatchName),
            Quantity: OrderItemQuantityValueObject.Build(item.Quantity),
            UnitPriceCents: CentsValueObject.Build(EventConversions.ToCents(item.UnitPrice)),
            TotalCents: CentsValueObject.Build(EventConversions.ToCents(item.UnitPrice * item.Quantity)));

    private static GetProducerSalesOrderPaymentOutput ToPayment(SalesOrderPaymentModel payment)
        => new(
            Method: ProducerSalesOrderLabelMapper.ToPaymentMethod(PaymentMethodValueObject.Build(payment.PaymentMethod).Value),
            IntegrationName: IntegrationNameValueObject.Build(payment.IntegrationName),
            Status: ProducerSalesOrderLabelMapper.ToPaymentStatus(PaymentStatusValueObject.Build(payment.Status).Value));

    // RQ#0001: o plano de intermediação e o afiliado ainda não têm domínio. Saem indisponíveis, com valor zero.
    private static GetProducerSalesOrderIntermediationOutput ToNotAvailableIntermediation()
        => new(
            Status: ProducerSalesOrderLabelMapper.ToIntermediationStatus(IntermediationStatus.NOT_AVAILABLE),
            Affiliate: ToNotAvailableFee(),
            NtixFee: ToNotAvailableFee());

    private static GetProducerSalesOrderFeeOutput ToNotAvailableFee()
        => new(
            Available: IntermediationAvailabilityValueObject.Build(false),
            AmountCents: CentsValueObject.Build(0));

}
