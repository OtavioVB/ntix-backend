using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Valor monetário em centavos de saída (REQ17, RN10): zero ou positivo. Taxa e comissão zeradas são valores válidos.</summary>
public readonly struct CentsValueObject
{
    public bool IsValid { get; }

    private readonly long _cents;
    public long Value => IsValid
        ? _cents
        : throw new InvalidOperationException("It is not possible to get Cents because value object is invalid");

    public MethodResult MethodResult { get; }

    private CentsValueObject(bool isValid, MethodResult methodResult, long cents = 0)
    {
        IsValid = isValid;
        _cents = cents;
        MethodResult = methodResult;
    }

    public const string CENTS_INVALID_NOTIFICATION_CODE = "CENTS_INVALID";
    private const string CENTS_INVALID_NOTIFICATION_MESSAGE = "O valor em centavos não pode ser negativo.";

    public static CentsValueObject Build(long? cents)
    {
        if (cents is null or < 0)
        {
            var notification = Notification.Error(CENTS_INVALID_NOTIFICATION_CODE, CENTS_INVALID_NOTIFICATION_MESSAGE);

            return new CentsValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new CentsValueObject(isValid: true, cents: cents.Value, methodResult: MethodResult.Success());
    }
}
