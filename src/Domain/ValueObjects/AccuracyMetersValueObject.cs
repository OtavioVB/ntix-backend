using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Precisão da localização do operador em metros (REQ18, localização best-effort). Finita, em [0, 100000] e arredondada para 1 casa,
/// como a coluna <c>NUMERIC(8,1)</c>. Inválida só zera a precisão, nunca recusa o check-in.
/// </summary>
public readonly struct AccuracyMetersValueObject
{
    public bool IsValid { get; }

    private readonly double _value;
    public double Value => IsValid
        ? _value
        : throw new InvalidOperationException("It is not possible to get accuracy meters because value object is invalid");

    public MethodResult MethodResult { get; }

    private AccuracyMetersValueObject(bool isValid, MethodResult methodResult, double value = 0)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int DECIMAL_PLACES = 1;
    public const double MAX_VALUE = 100000;

    private const string ACCURACY_METERS_INVALID_NOTIFICATION_CODE = "ACCURACY_METERS_INVALID";
    private const string ACCURACY_METERS_INVALID_NOTIFICATION_MESSAGE = "A precisão da localização do operador é inválida.";

    public static AccuracyMetersValueObject Build(double? value)
    {
        if (value is null || !double.IsFinite(value.Value) || value.Value < 0 || value.Value > MAX_VALUE)
        {
            var notification = Notification.Error(code: ACCURACY_METERS_INVALID_NOTIFICATION_CODE, message: ACCURACY_METERS_INVALID_NOTIFICATION_MESSAGE);

            return new AccuracyMetersValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new AccuracyMetersValueObject(isValid: true, methodResult: MethodResult.Success(), value: Math.Round(value.Value, DECIMAL_PLACES));
    }
}
