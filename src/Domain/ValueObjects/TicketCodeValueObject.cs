using System.Security.Cryptography;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Código público do ingresso (REQ8, RN7): 12 caracteres do alfabeto sem os ambíguos, sorteados com <see cref="RandomNumberGenerator"/>.
/// É o conteúdo do QR e é único no sistema inteiro (<c>ux_ticket_code</c>), então é gerado pelo domínio, nunca pela entrada.
/// <see cref="Build"/> lê o código já gravado (RQ#0002) e recusa o que não segue esse formato.
/// </summary>
public readonly struct TicketCodeValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get ticket code because value object is invalid");

    public MethodResult MethodResult { get; }

    private TicketCodeValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int LENGTH = 12;
    public const string ALPHABET = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public const string TICKET_CODE_INVALID_NOTIFICATION_CODE = "TICKET_CODE_INVALID";
    private const string TICKET_CODE_INVALID_NOTIFICATION_MESSAGE = "O código do ingresso não segue o formato gravado.";

    public static TicketCodeValueObject Generate()
        => new(isValid: true, methodResult: MethodResult.Success(), value: new string(RandomNumberGenerator.GetItems<char>(ALPHABET, LENGTH)));

    // Teto antes de varrer: o texto do QR vem de fora e não pode custar leitura longa nem chegar a uma coluna.
    private const int INPUT_MAX_LENGTH = 64;

    /// <summary>
    /// Lê o código lido do QR. Recusa texto longo demais antes de qualquer varredura, faz trim e maiúsculas e só aceita o alfabeto e
    /// o tamanho do código. O valor bruto nunca sai daqui: erro e log trazem só o código de notificação.
    /// </summary>
    public static TicketCodeValueObject Build(string? value)
    {
        if (value is null || value.Length > INPUT_MAX_LENGTH)
            return Invalid();

        var trimmed = value.Trim();

        // ASCII antes de maiusculizar: caracteres como 'ſ' viram letras do alfabeto no ToUpperInvariant.
        if (trimmed.Length != LENGTH || !trimmed.All(character => character is < '\u0080' and (>= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z')))
            return Invalid();

        var normalized = trimmed.ToUpperInvariant();

        if (!normalized.All(character => ALPHABET.Contains(character)))
            return Invalid();

        return new TicketCodeValueObject(isValid: true, methodResult: MethodResult.Success(), value: normalized);
    }

    private static TicketCodeValueObject Invalid()
    {
        var notification = Notification.Error(TICKET_CODE_INVALID_NOTIFICATION_CODE, TICKET_CODE_INVALID_NOTIFICATION_MESSAGE);

        return new TicketCodeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
    }
}
