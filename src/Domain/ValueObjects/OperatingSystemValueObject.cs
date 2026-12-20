using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Nome do sistema operacional do aparelho do check-in (REQ18, RN11). Dado best-effort: vazio ou longo demais vira inválido, e o check-in segue sem ele
/// (<see cref="CheckInDeviceValueObject"/> transforma o inválido em nulo, sem notificação).
/// </summary>
public readonly struct OperatingSystemValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get nome do sistema operacional because value object is invalid");

    public MethodResult MethodResult { get; }

    private OperatingSystemValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 64;

    private const string OPERATING_SYSTEM_INVALID_NOTIFICATION_CODE = "OPERATING_SYSTEM_INVALID";
    private const string OPERATING_SYSTEM_INVALID_NOTIFICATION_MESSAGE = "O campo nome do sistema operacional do aparelho é inválido ou longo demais.";

    public static OperatingSystemValueObject Build(string? value)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrEmpty(normalized) || normalized.Length > MAX_LENGTH || !CheckInTextRules.HasOnlyDeviceCharacters(normalized))
        {
            var notification = Notification.Error(code: OPERATING_SYSTEM_INVALID_NOTIFICATION_CODE, message: OPERATING_SYSTEM_INVALID_NOTIFICATION_MESSAGE);

            return new OperatingSystemValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new OperatingSystemValueObject(isValid: true, methodResult: MethodResult.Success(), value: normalized);
    }

    public static implicit operator OperatingSystemValueObject(string? obj)
        => Build(obj);
}
