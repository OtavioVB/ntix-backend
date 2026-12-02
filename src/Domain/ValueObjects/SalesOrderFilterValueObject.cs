using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.CrossCutting.NotificationContext.Interfaces;

namespace Domain.ValueObjects;

/// <summary>
/// Filtros da lista de vendas do produtor (REQ17): compõe o prefixo do pedido (RN4), o evento, o canal e o período (RN8).
/// Cada campo é opcional (nulo não filtra) e é validado pelo próprio value object; qualquer campo inválido recusa a consulta
/// com <see cref="SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE"/>, uma notificação por campo.
/// </summary>
public readonly struct SalesOrderFilterValueObject
{
    public const string SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE = "SALES_ORDER_FILTER_INVALID";

    public bool IsValid { get; }

    /// <summary>Prefixo do número do pedido; nulo quando a lista não filtra por pedido.</summary>
    public OrderCodeValueObject? OrderCode { get; }

    /// <summary>Evento do filtro; nulo quando a lista traz todos.</summary>
    public EventIdValueObject? EventId { get; }

    /// <summary>Canal do filtro; nulo quando a lista traz todos.</summary>
    public SalesChannelValueObject? Channel { get; }

    /// <summary>Período do filtro pela data de pagamento; sem datas, não filtra.</summary>
    public SalesOrderPeriodValueObject Period { get; }

    public MethodResult MethodResult { get; }

    private SalesOrderFilterValueObject(bool isValid, MethodResult methodResult, OrderCodeValueObject? orderCode = null, EventIdValueObject? eventId = null, SalesChannelValueObject? channel = null, SalesOrderPeriodValueObject period = default)
    {
        IsValid = isValid;
        MethodResult = methodResult;
        OrderCode = orderCode;
        EventId = eventId;
        Channel = channel;
        Period = period;
    }

    public static SalesOrderFilterValueObject Build(OrderCodeValueObject? orderCode, EventIdValueObject? eventId, SalesChannelValueObject? channel, SalesOrderPeriodValueObject period)
    {
        var notifications = new List<INotification>();

        if (orderCode is { IsValid: false })
            notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O número do pedido do filtro deve ter até 10 caracteres válidos de código de pedido."));

        if (eventId is { IsValid: false })
            notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O evento do filtro deve ser um identificador válido."));

        if (channel is { IsValid: false })
            notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O canal do filtro deve ser HUB ou STORE."));

        if (!period.IsValid)
            notifications.Add(Notification.Error(SALES_ORDER_FILTER_INVALID_NOTIFICATION_CODE, "O período do filtro deve ter datas válidas (AAAA-MM-DD), com o início até o fim."));

        if (notifications.Count > 0)
            return new SalesOrderFilterValueObject(isValid: false, methodResult: MethodResult.Error(notifications.ToArray()));

        return new SalesOrderFilterValueObject(isValid: true, methodResult: MethodResult.Success(), orderCode: orderCode, eventId: eventId, channel: channel, period: period);
    }
}
