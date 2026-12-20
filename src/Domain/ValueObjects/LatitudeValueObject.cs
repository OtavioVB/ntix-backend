using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Latitude do operador no check-in (REQ18, localização best-effort). Finita, em [-90, 90] e arredondada para 5 casas.
/// Inválida não gera notificação: quem chama zera a localização inteira (<see cref="OperatorLocationValueObject"/>).
/// </summary>
public readonly struct LatitudeValueObject
{
    public bool IsValid { get; }

    private readonly double _value;
    public double Value => IsValid
        ? _value
        : throw new InvalidOperationException("It is not possible to get latitude because value object is invalid");

    public MethodResult MethodResult { get; }

    private LatitudeValueObject(bool isValid, MethodResult methodResult, double value = 0)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int DECIMAL_PLACES = 5;

    private const string LATITUDE_INVALID_NOTIFICATION_CODE = "LATITUDE_INVALID";
    private const string LATITUDE_INVALID_NOTIFICATION_MESSAGE = "A latitude da localização do operador é inválida.";

    public static LatitudeValueObject Build(double? value)
    {
        if (value is null || !double.IsFinite(value.Value) || value.Value < -90 || value.Value > 90)
        {
            var notification = Notification.Error(code: LATITUDE_INVALID_NOTIFICATION_CODE, message: LATITUDE_INVALID_NOTIFICATION_MESSAGE);

            return new LatitudeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new LatitudeValueObject(isValid: true, methodResult: MethodResult.Success(), value: Math.Round(value.Value, DECIMAL_PLACES));
    }
}
