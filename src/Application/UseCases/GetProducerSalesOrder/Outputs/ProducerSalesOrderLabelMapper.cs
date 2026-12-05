using Domain.BoundedContexts.OrderContext.Enums;
using Domain.BoundedContexts.PaymentContext.Enums;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrder.Outputs;

/// <summary>
/// Rótulos em português e tom dos enums do detalhe do pedido (RQ#0002). O domínio não tem texto de tela: o mapa mora aqui.
/// Enum novo sem rótulo estoura na hora, para não sair texto vazio ou em inglês.
/// </summary>
internal static class ProducerSalesOrderLabelMapper
{
    private const string PAID_LABEL = "Pago";
    private const string AWAITING_PAYMENT_LABEL = "Aguardando pagamento";
    private const string EXPIRED_LABEL = "Expirado";
    private const string NOT_AVAILABLE_LABEL = "Não disponível";

    private const string VALID_TICKET_LABEL = "Válido";
    private const string USED_TICKET_LABEL = "Utilizado";

    private const string HUB_CHANNEL_LABEL = "Hub da Plataforma";
    private const string STORE_CHANNEL_LABEL = "Ticketeria própria";

    private const string PIX_LABEL = "Pix";
    private const string BOLETO_LABEL = "Boleto";
    private const string CREDIT_CARD_LABEL = "Cartão de crédito";

    public static ProducerSalesOrderStatusOutput ToOrderStatus(OrderStatus status)
        => status switch
        {
            OrderStatus.PAID => ToStatus(PAID_LABEL, StatusTone.SUCCESS),
            OrderStatus.PENDING_PAYMENT => ToStatus(AWAITING_PAYMENT_LABEL, StatusTone.WARNING),
            OrderStatus.EXPIRED => ToStatus(EXPIRED_LABEL, StatusTone.NEUTRAL),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Situação de pedido sem rótulo."),
        };

    public static ProducerSalesOrderStatusOutput ToPaymentStatus(PaymentStatus status)
        => status switch
        {
            PaymentStatus.PAID => ToStatus(PAID_LABEL, StatusTone.SUCCESS),
            PaymentStatus.PENDING => ToStatus(AWAITING_PAYMENT_LABEL, StatusTone.WARNING),
            PaymentStatus.EXPIRED => ToStatus(EXPIRED_LABEL, StatusTone.NEUTRAL),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Situação de pagamento sem rótulo."),
        };

    public static ProducerSalesOrderStatusOutput ToTicketStatus(TicketStatus status)
        => status switch
        {
            TicketStatus.VALID => ToStatus(VALID_TICKET_LABEL, StatusTone.SUCCESS),
            TicketStatus.USED => ToStatus(USED_TICKET_LABEL, StatusTone.NEUTRAL),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Situação de ingresso sem rótulo."),
        };

    // RQ#0002 (contrato v3): o bloco financeiro fica "Não disponível" enquanto não houver regra de taxa.
    public static ProducerSalesOrderStatusOutput ToFinancialStatus()
        => ToStatus(NOT_AVAILABLE_LABEL, StatusTone.DANGER);

    public static ProducerSalesOrderChannelOutput ToChannel(SalesChannelValueObject channel)
        => new(
            Code: channel,
            Label: StatusLabelValueObject.Build(channel.Value switch
            {
                SalesChannel.HUB => HUB_CHANNEL_LABEL,
                SalesChannel.STORE => STORE_CHANNEL_LABEL,
                _ => throw new ArgumentOutOfRangeException(nameof(channel), channel.Value, "Canal de venda sem rótulo."),
            }));

    public static ProducerSalesOrderPaymentMethodOutput ToPaymentMethod(PaymentMethod method)
        => new(
            Code: PaymentMethodValueObject.Build(method.ToString()),
            Label: StatusLabelValueObject.Build(method switch
            {
                PaymentMethod.PIX => PIX_LABEL,
                PaymentMethod.BOLETO => BOLETO_LABEL,
                PaymentMethod.CREDIT_CARD => CREDIT_CARD_LABEL,
                _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Método de pagamento sem rótulo."),
            }));

    private static ProducerSalesOrderStatusOutput ToStatus(string label, StatusTone tone)
        => new(Label: StatusLabelValueObject.Build(label), Tone: StatusToneValueObject.Build(tone));
}
