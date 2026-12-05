using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrder.Inputs;

/// <summary>
/// Detalhe de um pedido pago da produtora (RQ#0001). O slug vem da rota, já autorizado contra o do token; o id da produtora vem do claim <c>producer_id</c>.
/// O código do pedido é o completo (não é prefixo).
/// </summary>
public sealed record GetProducerSalesOrderUseCaseInput
{
    public const string SALES_ORDER_CODE_INVALID_NOTIFICATION_CODE = "SALES_ORDER_CODE_INVALID";
    private const string SALES_ORDER_CODE_INVALID_NOTIFICATION_MESSAGE = "O número do pedido não possui um formato válido.";

    public ProducerIdValueObject ProducerId { get; }

    public SlugValueObject ProducerSlug { get; }

    public OrderCodeValueObject OrderCode { get; }

    private GetProducerSalesOrderUseCaseInput(ProducerIdValueObject producerId, SlugValueObject producerSlug, OrderCodeValueObject orderCode)
    {
        ProducerId = producerId;
        ProducerSlug = producerSlug;
        OrderCode = orderCode;
    }

    public static GetProducerSalesOrderUseCaseInput Create(string? producerId, string? producerSlug, string? orderCode)
        => new(
            producerId: ProducerIdValueObject.Build(producerId),
            producerSlug: SlugValueObject.Parse(producerSlug),
            orderCode: OrderCodeValueObject.Build(orderCode));

    public MethodResult GetInputValidation()
        => MethodResult.Factory(
            ProducerId.MethodResult,
            ProducerSlug.MethodResult,
            OrderCode.IsValid
                ? MethodResult.Success()
                : MethodResult.Error([Notification.Error(SALES_ORDER_CODE_INVALID_NOTIFICATION_CODE, SALES_ORDER_CODE_INVALID_NOTIFICATION_MESSAGE)]));
}
