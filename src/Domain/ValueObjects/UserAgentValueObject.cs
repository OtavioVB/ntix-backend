using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// User-agent da requisição de check-in (REQ18, RN11). Dado best-effort: o valor longo é truncado no limite, e o vazio vira inválido,
/// sem notificação para quem chamou.
/// </summary>
public readonly struct UserAgentValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get user agent because value object is invalid");

    public MethodResult MethodResult { get; }

    private UserAgentValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 512;

    private const string USER_AGENT_INVALID_NOTIFICATION_CODE = "USER_AGENT_INVALID";
    private const string USER_AGENT_INVALID_NOTIFICATION_MESSAGE = "O user-agent da requisição está vazio.";

    public static UserAgentValueObject Build(string? value)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrEmpty(normalized) || !CheckInTextRules.HasOnlyUserAgentCharacters(normalized))
        {
            var notification = Notification.Error(code: USER_AGENT_INVALID_NOTIFICATION_CODE, message: USER_AGENT_INVALID_NOTIFICATION_MESSAGE);

            return new UserAgentValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        var truncated = normalized.Length > MAX_LENGTH ? normalized[..MAX_LENGTH] : normalized;

        return new UserAgentValueObject(isValid: true, methodResult: MethodResult.Success(), value: truncated);
    }

    public static implicit operator UserAgentValueObject(string? obj)
        => Build(obj);
}
