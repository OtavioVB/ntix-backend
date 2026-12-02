using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using System.Globalization;

namespace Domain.ValueObjects;

/// <summary>
/// Período da lista de vendas do produtor (REQ17, RN8): <c>dataInicio</c> e <c>dataFim</c> em <c>yyyy-MM-dd</c>, dias inclusivos no fuso de Brasília,
/// pela data de pagamento. Ausente, a ponta não filtra. Início depois do fim recusa a consulta.
/// </summary>
public readonly struct SalesOrderPeriodValueObject
{
    public const string DATE_FORMAT = "yyyy-MM-dd";

    /// <summary>Fuso das datas do filtro: o dia do produtor, não o UTC.</summary>
    public static readonly TimeZoneInfo TIME_ZONE = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public bool IsValid { get; }

    private readonly DateOnly? _from;
    private readonly DateOnly? _to;

    /// <summary>Início do primeiro dia, em UTC; nulo quando o período não tem início.</summary>
    public DateTime? StartsAtUtc
    {
        get
        {
            if (!IsValid)
                throw InvalidValueObject();

            return _from is { } from ? ToUtc(from) : null;
        }
    }

    /// <summary>Início do dia seguinte ao último, em UTC (intervalo semiaberto); nulo quando o período não tem fim.</summary>
    public DateTime? EndsBeforeUtc
    {
        get
        {
            if (!IsValid)
                throw InvalidValueObject();

            return _to is { } to ? ToUtc(to.AddDays(1)) : null;
        }
    }

    public MethodResult MethodResult { get; }

    public const string SALES_ORDER_PERIOD_INVALID_NOTIFICATION_CODE = "SALES_ORDER_PERIOD_INVALID";
    private const string SALES_ORDER_PERIOD_INVALID_NOTIFICATION_MESSAGE = "Informe as datas do período no formato AAAA-MM-DD, com o início até o fim.";

    private SalesOrderPeriodValueObject(bool isValid, MethodResult methodResult, DateOnly? from = null, DateOnly? to = null)
    {
        IsValid = isValid;
        MethodResult = methodResult;
        _from = from;
        _to = to;
    }

    public static SalesOrderPeriodValueObject Build(string? from, string? to)
    {
        DateOnly? parsedFrom = null;
        DateOnly? parsedTo = null;

        if (!string.IsNullOrWhiteSpace(from))
        {
            if (!TryParse(from, out var date))
                return Invalid();

            parsedFrom = date;
        }

        if (!string.IsNullOrWhiteSpace(to))
        {
            if (!TryParse(to, out var date))
                return Invalid();

            parsedTo = date;
        }

        if (parsedFrom is { } start && parsedTo is { } end && start > end)
            return Invalid();

        return new SalesOrderPeriodValueObject(isValid: true, methodResult: MethodResult.Success(), from: parsedFrom, to: parsedTo);
    }

    private static DateTime ToUtc(DateOnly day)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), TIME_ZONE);

    private static bool TryParse(string value, out DateOnly date)
        => DateOnly.TryParseExact(value, DATE_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static SalesOrderPeriodValueObject Invalid()
        => new(
            isValid: false,
            methodResult: MethodResult.Error([Notification.Error(SALES_ORDER_PERIOD_INVALID_NOTIFICATION_CODE, SALES_ORDER_PERIOD_INVALID_NOTIFICATION_MESSAGE)]));

    private static InvalidOperationException InvalidValueObject()
        => new("It is not possible to get sales order period because value object is invalid");
}
