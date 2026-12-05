using Domain.BoundedContexts.OrderContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Situação da intermediação do pedido (RQ#0001), aceita só pelo nome exato: NOT_AVAILABLE.</summary>
public readonly struct IntermediationStatusValueObject
{
    public bool IsValid { get; }

    private readonly IntermediationStatus _status;
    public IntermediationStatus Value => IsValid
        ? _status
        : throw new InvalidOperationException("It is not possible to get intermediation status because value object is invalid");

    public MethodResult MethodResult { get; }

    private IntermediationStatusValueObject(bool isValid, MethodResult methodResult, IntermediationStatus status = default)
    {
        IsValid = isValid;
        _status = status;
        MethodResult = methodResult;
    }

    private const string INTERMEDIATION_STATUS_INVALID_NOTIFICATION_CODE = "INTERMEDIATION_STATUS_INVALID";
    private const string INTERMEDIATION_STATUS_INVALID_NOTIFICATION_MESSAGE = "A situação da intermediação deve ser NOT_AVAILABLE.";

    public static IntermediationStatusValueObject Build(string? status)
    {
        if (status is null || !Enum.GetNames<IntermediationStatus>().Contains(status))
        {
            var notification = Notification.Error(INTERMEDIATION_STATUS_INVALID_NOTIFICATION_CODE, INTERMEDIATION_STATUS_INVALID_NOTIFICATION_MESSAGE);

            return new IntermediationStatusValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new IntermediationStatusValueObject(isValid: true, status: Enum.Parse<IntermediationStatus>(status), methodResult: MethodResult.Success());
    }
}
