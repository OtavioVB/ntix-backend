using System.Net;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// IP de quem fez o check-in (REQ18, RN11), vindo do <c>X-Real-IP</c> do gateway. Dado pessoal: só é gravado no snapshot, nunca em log.
/// Best-effort: endereço ausente ou que não é IP válido vira inválido, sem notificação para quem chamou.
/// </summary>
public readonly struct IpAddressValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get IP address because value object is invalid");

    public MethodResult MethodResult { get; }

    private IpAddressValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    /// <summary>Tamanho máximo de um IPv6 com o sufixo de zona.</summary>
    public const int MAX_LENGTH = 45;

    private const string IP_ADDRESS_INVALID_NOTIFICATION_CODE = "IP_ADDRESS_INVALID";
    private const string IP_ADDRESS_INVALID_NOTIFICATION_MESSAGE = "O endereço IP da requisição não é válido.";

    public static IpAddressValueObject Build(string? value)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrEmpty(normalized) || normalized.Length > MAX_LENGTH || normalized.Contains('%') || !IPAddress.TryParse(normalized, out _))
        {
            var notification = Notification.Error(code: IP_ADDRESS_INVALID_NOTIFICATION_CODE, message: IP_ADDRESS_INVALID_NOTIFICATION_MESSAGE);

            return new IpAddressValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new IpAddressValueObject(isValid: true, methodResult: MethodResult.Success(), value: normalized);
    }

    public static implicit operator IpAddressValueObject(string? obj)
        => Build(obj);
}
