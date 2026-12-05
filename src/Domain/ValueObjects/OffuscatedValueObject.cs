using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Dado pessoal já ofuscado para saída (RQ#0001). Guarda só a forma mascarada: o dado completo não entra no objeto nem fica nele.
/// Regra CPF: três primeiros e dois últimos dígitos (<c>123.***.***-45</c>). Entrada inválida recusa sem ecoar o valor recebido.
/// Novo tipo: valor no enum e regra na factory.
/// </summary>
public readonly struct OffuscatedValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get offuscated value because value object is invalid");

    public MethodResult MethodResult { get; }

    private OffuscatedValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    private const int CPF_LENGTH = 11;
    private const int CPF_VISIBLE_PREFIX_LENGTH = 3;
    private const int CPF_VISIBLE_SUFFIX_LENGTH = 2;
    private const int CPF_MASK_GROUP_LENGTH = 3;
    private const char MASK_CHARACTER = '*';
    private const char CPF_GROUP_SEPARATOR = '.';
    private const char CPF_CHECK_DIGIT_SEPARATOR = '-';

    private static readonly string CPF_MASK_GROUP = new(MASK_CHARACTER, CPF_MASK_GROUP_LENGTH);

    private const string OFFUSCATED_VALUE_INVALID_NOTIFICATION_CODE = "OFFUSCATED_VALUE_INVALID";
    private const string OFFUSCATED_VALUE_INVALID_NOTIFICATION_MESSAGE = "O dado informado não pode ser ofuscado.";

    public static OffuscatedValueObject Build(OffuscatedDataType type, string? value)
    {
        return type switch
        {
            OffuscatedDataType.CPF => BuildCpf(value),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Tipo de dado ofuscado sem regra."),
        };
    }

    private static OffuscatedValueObject BuildCpf(string? value)
    {
        var digits = value?.Trim();

        if (digits is null || digits.Length != CPF_LENGTH || !digits.All(char.IsAsciiDigit))
        {
            var notification = Notification.Error(OFFUSCATED_VALUE_INVALID_NOTIFICATION_CODE, OFFUSCATED_VALUE_INVALID_NOTIFICATION_MESSAGE);

            return new OffuscatedValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        var prefix = digits[..CPF_VISIBLE_PREFIX_LENGTH];
        var suffix = digits[^CPF_VISIBLE_SUFFIX_LENGTH..];
        var masked = $"{prefix}{CPF_GROUP_SEPARATOR}{CPF_MASK_GROUP}{CPF_GROUP_SEPARATOR}{CPF_MASK_GROUP}{CPF_CHECK_DIGIT_SEPARATOR}{suffix}";

        return new OffuscatedValueObject(isValid: true, methodResult: MethodResult.Success(), value: masked);
    }
}
