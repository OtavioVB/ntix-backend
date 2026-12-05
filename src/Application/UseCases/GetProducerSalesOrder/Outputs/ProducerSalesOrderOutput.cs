using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrder.Outputs;

/// <summary>
/// Detalhe do pedido pago (RQ#0001, refinado no RQ#0002 e no contrato v3). Valores são objetos de valor; o conversor JSON da WebApi os serializa pelo valor simples.
/// O CPF sai só ofuscado (<see cref="OffuscatedValueObject"/>). Situações saem com rótulo e tom (<see cref="ProducerSalesOrderStatusOutput"/>).
/// Integração e pagamento são nulos sem cobrança paga.
/// </summary>
public sealed record ProducerSalesOrderOutput(
    OrderCodeValueObject OrderCode,
    DateTimeValueObject PaidAt,
    ProducerSalesOrderStatusOutput Status,
    ProducerSalesOrderChannelOutput Channel,
    GetProducerSalesOrderEventOutput Event,
    ProducerSalesOrderFinancialOutput Financial,
    OrderItemQuantityValueObject Quantity,
    GetProducerSalesOrderBuyerOutput Buyer,
    IReadOnlyList<GetProducerSalesOrderItemOutput> Items,
    IReadOnlyList<ProducerSalesOrderTicketOutput> Tickets,
    GetProducerSalesOrderPaymentOutput? Payment,
    ProducerSalesOrderIntegrationOutput? Integration);

/// <summary>Situação com o rótulo em português e o tom visual (RQ#0002). Os rótulos vêm do mapper da Application.</summary>
public sealed record ProducerSalesOrderStatusOutput(StatusLabelValueObject Label, StatusToneValueObject Tone);

/// <summary>Canal da venda com o código (HUB ou STORE) e o rótulo em português (contrato v3).</summary>
public sealed record ProducerSalesOrderChannelOutput(SalesChannelValueObject Code, StatusLabelValueObject Label);

/// <summary>Evento do pedido (contrato v4): só o identificador. Os dados do evento vêm da consulta do evento, num componente próprio do front.</summary>
public sealed record GetProducerSalesOrderEventOutput(EventIdValueObject Id);

/// <summary>
/// Bloco financeiro do pedido (contrato v3). Sem regra de taxa, plataforma e afiliado valem zero, o líquido é o subtotal,
/// e a situação sai como "Não disponível" até existir a regra.
/// </summary>
public sealed record ProducerSalesOrderFinancialOutput(
    CentsValueObject SubtotalCents,
    CentsValueObject PlatformFeeCents,
    CentsValueObject AffiliateFeeCents,
    CentsValueObject NetCents,
    ProducerSalesOrderStatusOutput Status);

public sealed record GetProducerSalesOrderBuyerOutput(FullNameValueObject Name, EmailValueObject Email, OffuscatedValueObject Cpf);

public sealed record GetProducerSalesOrderItemOutput(
    BatchNameValueObject BatchName,
    OrderItemQuantityValueObject Quantity,
    CentsValueObject UnitPriceCents,
    CentsValueObject TotalCents);

/// <summary>Ingresso emitido do pedido: código e identificador (contrato v3).</summary>
public sealed record ProducerSalesOrderTicketOutput(TicketCodeValueObject Code, TicketIdValueObject Id);

/// <summary>Método de pagamento com o código (PIX, BOLETO ou CREDIT_CARD, que escolhe o ícone no front) e o rótulo em português.</summary>
public sealed record ProducerSalesOrderPaymentMethodOutput(PaymentMethodValueObject Code, StatusLabelValueObject Label);

/// <summary>Cobrança paga do pedido: método e situação (contrato v3). O nome da integração sai no bloco integration.</summary>
public sealed record GetProducerSalesOrderPaymentOutput(
    ProducerSalesOrderPaymentMethodOutput Method,
    ProducerSalesOrderStatusOutput Status);

/// <summary>Integração que processou a cobrança paga (contrato v4): código e nome do fornecedor (o código escolhe o logo no front) e o nome dado pelo produtor.</summary>
public sealed record ProducerSalesOrderIntegrationOutput(
    ProviderCodeValueObject ProviderCode,
    ProviderNameValueObject ProviderName,
    IntegrationNameValueObject IntegrationName);
