using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Disponibilidade de afiliado ou taxa Ntix no pedido (RQ#0001). Falso enquanto o cálculo não existir.</summary>
public readonly struct IntermediationAvailabilityValueObject
{
    public bool IsValid { get; }

    private readonly bool _available;
    public bool Value => IsValid
        ? _available
        : throw new InvalidOperationException("It is not possible to get intermediation availability because value object is invalid");

    public MethodResult MethodResult { get; }

    private IntermediationAvailabilityValueObject(bool isValid, MethodResult methodResult, bool available = false)
    {
        IsValid = isValid;
        _available = available;
        MethodResult = methodResult;
    }

    private const string INTERMEDIATION_AVAILABILITY_INVALID_NOTIFICATION_CODE = "INTERMEDIATION_AVAILABILITY_INVALID";
    private const string INTERMEDIATION_AVAILABILITY_INVALID_NOTIFICATION_MESSAGE = "A disponibilidade da intermediação deve ser informada.";

    public static IntermediationAvailabilityValueObject Build(bool? available)
    {
        if (available is null)
        {
            var notification = Notification.Error(INTERMEDIATION_AVAILABILITY_INVALID_NOTIFICATION_CODE, INTERMEDIATION_AVAILABILITY_INVALID_NOTIFICATION_MESSAGE);

            return new IntermediationAvailabilityValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new IntermediationAvailabilityValueObject(isValid: true, available: available.Value, methodResult: MethodResult.Success());
    }
}
