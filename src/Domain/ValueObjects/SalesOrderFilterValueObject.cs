using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.CrossCutting.NotificationContext.Interfaces;

namespace Domain.ValueObjects;

/// <summary>
/// Filtros da lista de vendas do produtor (REQ17, RN4): número do pedido (código exato ou prefixo, sem diferença de caixa),
/// evento e canal (<c>HUB</c>, <c>STORE</c> ou <c>AFFILIATE</c>, pelo nome exato). Valor inválido recusa a consulta.
/// </summary>
public readonly struct SalesOrderFilterValueObject
{
    public const string SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE = "SALES_ORDER_FILTER_INVALID";

    public static readonly string[] CHANNELS = ["HUB", "STORE", "AFFILIATE"];

    private static readonly int ORDER_CODE_MAX_LENGTH = OrderCodeValueObject.PREFIX.Length + OrderCodeValueObject.RANDOM_PART_LENGTH;

    public bool IsValid { get; }

    /// <summary>Prefixo do código do pedido em maiúsculas; nulo quando não filtra por pedido.</summary>
    public string? OrderCodePrefix { get; }

    public Guid? EventId { get; }

    /// <summary>Canal pedido, já validado; nulo quando a lista traz todos.</summary>
    public string? Channel { get; }

    public MethodResult MethodResult { get; }

    private SalesOrderFilterValueObject(bool isValid, string? orderCodePrefix, Guid? eventId, string? channel, MethodResult methodResult)
    {
        IsValid = isValid;
        OrderCodePrefix = orderCodePrefix;
        EventId = eventId;
        Channel = channel;
        MethodResult = methodResult;
    }

    public static SalesOrderFilterValueObject Build(string? orderCode, string? eventId, string? channel)
    {
        var notifications = new List<INotification>();

        string? orderCodePrefix = null;
        var normalizedCode = orderCode?.Trim().ToUpperInvariant();

        if (!string.IsNullOrEmpty(normalizedCode))
        {
            if (normalizedCode.Length > ORDER_CODE_MAX_LENGTH || normalizedCode.Any(character => !OrderCodeValueObject.ALPHABET.Contains(character)))
                notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O número do pedido do filtro deve ter até 10 caracteres válidos de código de pedido."));
            else
                orderCodePrefix = normalizedCode;
        }

        Guid? parsedEventId = null;

        if (!string.IsNullOrWhiteSpace(eventId))
        {
            if (Guid.TryParse(eventId, out var parsed))
                parsedEventId = parsed;
            else
                notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O evento do filtro deve ser um identificador válido."));
        }

        string? parsedChannel = null;

        if (!string.IsNullOrEmpty(channel))
        {
            if (CHANNELS.Contains(channel))
                parsedChannel = channel;
            else
                notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O canal do filtro deve ser HUB, STORE ou AFFILIATE."));
        }

        if (notifications.Count > 0)
            return new SalesOrderFilterValueObject(isValid: false, orderCodePrefix: null, eventId: null, channel: null, methodResult: MethodResult.Error(notifications.ToArray()));

        return new SalesOrderFilterValueObject(isValid: true, orderCodePrefix: orderCodePrefix, eventId: parsedEventId, channel: parsedChannel, methodResult: MethodResult.Success());
    }
}
