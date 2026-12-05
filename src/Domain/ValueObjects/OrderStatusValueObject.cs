using Domain.BoundedContexts.OrderContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Situação gravada do pedido (RQ#0002), aceita só pelo nome exato: PENDING_PAYMENT, PAID ou EXPIRED. O rótulo de tela fica na Application.</summary>
public readonly struct OrderStatusValueObject
{
    public bool IsValid { get; }

    private readonly OrderStatus _status;
    public OrderStatus Value => IsValid
        ? _status
        : throw new InvalidOperationException("It is not possible to get order status because value object is invalid");

    public MethodResult MethodResult { get; }

    private OrderStatusValueObject(bool isValid, MethodResult methodResult, OrderStatus status = default)
    {
        IsValid = isValid;
        _status = status;
        MethodResult = methodResult;
    }

    private const string ORDER_STATUS_INVALID_NOTIFICATION_CODE = "ORDER_STATUS_INVALID";
    private const string ORDER_STATUS_INVALID_NOTIFICATION_MESSAGE = "A situação do pedido deve ser PENDING_PAYMENT, PAID ou EXPIRED.";

    public static OrderStatusValueObject Build(string? status)
    {
        if (status is null || !Enum.GetNames<OrderStatus>().Contains(status))
        {
            var notification = Notification.Error(ORDER_STATUS_INVALID_NOTIFICATION_CODE, ORDER_STATUS_INVALID_NOTIFICATION_MESSAGE);

            return new OrderStatusValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new OrderStatusValueObject(isValid: true, status: Enum.Parse<OrderStatus>(status), methodResult: MethodResult.Success());
    }
}
