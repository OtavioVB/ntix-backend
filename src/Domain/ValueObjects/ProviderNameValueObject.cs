using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Nome do fornecedor de pagamento (RQ#0002), como no catálogo: de 1 a 64 caracteres.</summary>
public readonly struct ProviderNameValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get provider name because value object is invalid");

    public MethodResult MethodResult { get; }

    private ProviderNameValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 64;

    private const string PROVIDER_NAME_INVALID_NOTIFICATION_CODE = "PROVIDER_NAME_INVALID";
    private const string PROVIDER_NAME_INVALID_NOTIFICATION_MESSAGE = "O nome do fornecedor deve ter de 1 a 64 caracteres.";

    public static ProviderNameValueObject Build(string? value)
    {
        var normalized = string.Join(' ', (value ?? string.Empty).Split(default(char[]), StringSplitOptions.RemoveEmptyEntries));

        if (normalized.Length == 0 || normalized.Length > MAX_LENGTH)
        {
            var notification = Notification.Error(
                code: PROVIDER_NAME_INVALID_NOTIFICATION_CODE,
                message: PROVIDER_NAME_INVALID_NOTIFICATION_MESSAGE);

            return new ProviderNameValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new ProviderNameValueObject(isValid: true, value: normalized, methodResult: MethodResult.Success());
    }

    public static implicit operator ProviderNameValueObject(string? obj)
        => Build(obj);
}
