using Domain.BoundedContexts.PaymentContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Situação gravada da cobrança do pedido (RQ#0001), aceita só pelo nome exato: PENDING, PAID ou EXPIRED.</summary>
public readonly struct PaymentStatusValueObject
{
    public bool IsValid { get; }

    private readonly PaymentStatus _status;
    public PaymentStatus Value => IsValid
        ? _status
        : throw new InvalidOperationException("It is not possible to get payment status because value object is invalid");

    public MethodResult MethodResult { get; }

    private PaymentStatusValueObject(bool isValid, MethodResult methodResult, PaymentStatus status = default)
    {
        IsValid = isValid;
        _status = status;
        MethodResult = methodResult;
    }

    private const string PAYMENT_STATUS_INVALID_NOTIFICATION_CODE = "PAYMENT_STATUS_INVALID";
    private const string PAYMENT_STATUS_INVALID_NOTIFICATION_MESSAGE = "A situação do pagamento deve ser PENDING, PAID ou EXPIRED.";

    public static PaymentStatusValueObject Build(string? status)
    {
        if (status is null || !Enum.GetNames<PaymentStatus>().Contains(status))
        {
            var notification = Notification.Error(PAYMENT_STATUS_INVALID_NOTIFICATION_CODE, PAYMENT_STATUS_INVALID_NOTIFICATION_MESSAGE);

            return new PaymentStatusValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new PaymentStatusValueObject(isValid: true, status: Enum.Parse<PaymentStatus>(status), methodResult: MethodResult.Success());
    }
}
