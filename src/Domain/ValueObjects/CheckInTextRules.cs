using System.Globalization;

namespace Domain.ValueObjects;

/// <summary>
/// Regras de texto dos dados do aparelho do check-in (REQ18, RN11). O texto vem do cliente, então é tratado como entrada hostil:
/// caractere de controle e de formato é recusado. Best-effort: quem chama transforma o recusado em nulo, sem notificação.
/// </summary>
internal static class CheckInTextRules
{
    private const string DEVICE_SYMBOLS = ".,_()+/:-";

    private const string USER_AGENT_FORBIDDEN_SYMBOLS = "<>\"'`";

    /// <summary>Nome, versão, marca e modelo: só letras, dígitos, espaço e símbolos de <see cref="DEVICE_SYMBOLS"/>.</summary>
    public static bool HasOnlyDeviceCharacters(string value)
        => value.All(character => char.IsLetterOrDigit(character) || character == ' ' || DEVICE_SYMBOLS.Contains(character));

    /// <summary>User-agent: sem controle, sem formato e sem os símbolos que servem para injetar marcação ou SQL.</summary>
    public static bool HasOnlyUserAgentCharacters(string value)
        => !HasControlOrFormatCharacter(value) && value.IndexOfAny(USER_AGENT_FORBIDDEN_SYMBOLS.ToCharArray()) < 0;

    private static bool HasControlOrFormatCharacter(string value)
        => value.Any(character => char.IsControl(character) || CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.Format);
}
