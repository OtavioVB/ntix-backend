using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Longitude do operador no check-in (REQ18, localização best-effort). Finita, em [-180, 180] e arredondada para 5 casas.
/// Inválida não gera notificação: quem chama zera a localização inteira (<see cref="OperatorLocationValueObject"/>).
/// </summary>
public readonly struct LongitudeValueObject
{
    public bool IsValid { get; }

    private readonly double _value;
    public double Value => IsValid
        ? _value
        : throw new InvalidOperationException("It is not possible to get longitude because value object is invalid");

    public MethodResult MethodResult { get; }

    private LongitudeValueObject(bool isValid, MethodResult methodResult, double value = 0)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int DECIMAL_PLACES = 5;

    private const string LONGITUDE_INVALID_NOTIFICATION_CODE = "LONGITUDE_INVALID";
    private const string LONGITUDE_INVALID_NOTIFICATION_MESSAGE = "A longitude da localização do operador é inválida.";

    public static LongitudeValueObject Build(double? value)
    {
        if (value is null || !double.IsFinite(value.Value) || value.Value < -180 || value.Value > 180)
        {
            var notification = Notification.Error(code: LONGITUDE_INVALID_NOTIFICATION_CODE, message: LONGITUDE_INVALID_NOTIFICATION_MESSAGE);

            return new LongitudeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new LongitudeValueObject(isValid: true, methodResult: MethodResult.Success(), value: Math.Round(value.Value, DECIMAL_PLACES));
    }
}
