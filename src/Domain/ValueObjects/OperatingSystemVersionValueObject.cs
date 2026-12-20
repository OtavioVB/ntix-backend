using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Versão do sistema operacional do aparelho do check-in (REQ18, RN11). Dado best-effort: vazio ou longo demais vira inválido, e o check-in segue sem ele
/// (<see cref="CheckInDeviceValueObject"/> transforma o inválido em nulo, sem notificação).
/// </summary>
public readonly struct OperatingSystemVersionValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get versão do sistema operacional because value object is invalid");

    public MethodResult MethodResult { get; }

    private OperatingSystemVersionValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 32;

    private const string OPERATING_SYSTEM_VERSION_INVALID_NOTIFICATION_CODE = "OPERATING_SYSTEM_VERSION_INVALID";
    private const string OPERATING_SYSTEM_VERSION_INVALID_NOTIFICATION_MESSAGE = "O campo versão do sistema operacional do aparelho é inválido ou longo demais.";

    public static OperatingSystemVersionValueObject Build(string? value)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrEmpty(normalized) || normalized.Length > MAX_LENGTH || !CheckInTextRules.HasOnlyDeviceCharacters(normalized))
        {
            var notification = Notification.Error(code: OPERATING_SYSTEM_VERSION_INVALID_NOTIFICATION_CODE, message: OPERATING_SYSTEM_VERSION_INVALID_NOTIFICATION_MESSAGE);

            return new OperatingSystemVersionValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new OperatingSystemVersionValueObject(isValid: true, methodResult: MethodResult.Success(), value: normalized);
    }

    public static implicit operator OperatingSystemVersionValueObject(string? obj)
        => Build(obj);
}
