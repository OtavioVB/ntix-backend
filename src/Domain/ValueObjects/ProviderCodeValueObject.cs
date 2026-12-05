using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Código do fornecedor de pagamento (RQ#0002, contrato v4), como no catálogo (ex.: ABACATEPAY): de 1 a 32 caracteres.</summary>
public readonly struct ProviderCodeValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get provider code because value object is invalid");

    public MethodResult MethodResult { get; }

    private ProviderCodeValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 32;

    private const string PROVIDER_CODE_INVALID_NOTIFICATION_CODE = "PROVIDER_CODE_INVALID";
    private const string PROVIDER_CODE_INVALID_NOTIFICATION_MESSAGE = "O código do fornecedor deve ter de 1 a 32 caracteres.";

    public static ProviderCodeValueObject Build(string? value)
    {
        var normalized = string.Join(' ', (value ?? string.Empty).Split(default(char[]), StringSplitOptions.RemoveEmptyEntries));

        if (normalized.Length == 0 || normalized.Length > MAX_LENGTH)
        {
            var notification = Notification.Error(
                code: PROVIDER_CODE_INVALID_NOTIFICATION_CODE,
                message: PROVIDER_CODE_INVALID_NOTIFICATION_MESSAGE);

            return new ProviderCodeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new ProviderCodeValueObject(isValid: true, value: normalized, methodResult: MethodResult.Success());
    }

    public static implicit operator ProviderCodeValueObject(string? obj)
        => Build(obj);
}
