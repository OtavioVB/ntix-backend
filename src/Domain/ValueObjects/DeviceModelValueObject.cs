using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Modelo do aparelho do check-in (REQ18, RN11). Dado best-effort: vazio ou longo demais vira inválido, e o check-in segue sem ele
/// (<see cref="CheckInDeviceValueObject"/> transforma o inválido em nulo, sem notificação).
/// </summary>
public readonly struct DeviceModelValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get modelo do aparelho because value object is invalid");

    public MethodResult MethodResult { get; }

    private DeviceModelValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 64;

    private const string DEVICE_MODEL_INVALID_NOTIFICATION_CODE = "DEVICE_MODEL_INVALID";
    private const string DEVICE_MODEL_INVALID_NOTIFICATION_MESSAGE = "O campo modelo do aparelho é inválido ou longo demais.";

    public static DeviceModelValueObject Build(string? value)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrEmpty(normalized) || normalized.Length > MAX_LENGTH || !CheckInTextRules.HasOnlyDeviceCharacters(normalized))
        {
            var notification = Notification.Error(code: DEVICE_MODEL_INVALID_NOTIFICATION_CODE, message: DEVICE_MODEL_INVALID_NOTIFICATION_MESSAGE);

            return new DeviceModelValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new DeviceModelValueObject(isValid: true, methodResult: MethodResult.Success(), value: normalized);
    }

    public static implicit operator DeviceModelValueObject(string? obj)
        => Build(obj);
}
