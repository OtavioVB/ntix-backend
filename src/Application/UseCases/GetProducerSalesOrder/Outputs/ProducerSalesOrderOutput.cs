using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrder.Outputs;

/// <summary>
/// Detalhe do pedido pago (RQ#0001, refinado no RQ#0002). Valores são objetos de valor; o conversor JSON da WebApi os serializa pelo valor simples.
/// O CPF sai só ofuscado (<see cref="OffuscatedValueObject"/>). Situações saem com rótulo e tom (<see cref="ProducerSalesOrderStatusOutput"/>).
/// </summary>
public sealed record ProducerSalesOrderOutput(
    OrderCodeValueObject OrderCode,
    DateTimeValueObject PaidAt,
    ProducerSalesOrderStatusOutput Status,
    SalesChannelValueObject Channel,
    ProducerSalesOrderEventOutput Event,
    CentsValueObject TotalCents,
    OrderItemQuantityValueObject Quantity,
    GetProducerSalesOrderBuyerOutput Buyer,
    IReadOnlyList<GetProducerSalesOrderItemOutput> Items,
    IReadOnlyList<TicketCodeValueObject> Tickets,
    GetProducerSalesOrderPaymentOutput? Payment,
    GetProducerSalesOrderIntermediationOutput Intermediation);

/// <summary>Situação com o rótulo em português e o tom visual (RQ#0002). Os rótulos vêm do mapper da Application.</summary>
public sealed record ProducerSalesOrderStatusOutput(StatusLabelValueObject Label, StatusToneValueObject Tone);

public sealed record GetProducerSalesOrderBuyerOutput(FullNameValueObject Name, EmailValueObject Email, OffuscatedValueObject Cpf);

public sealed record GetProducerSalesOrderItemOutput(
    BatchNameValueObject BatchName,
    OrderItemQuantityValueObject Quantity,
    CentsValueObject UnitPriceCents,
    CentsValueObject TotalCents);

/// <summary>Método de pagamento com o código (PIX, BOLETO ou CREDIT_CARD, que escolhe o ícone no front) e o rótulo em português.</summary>
public sealed record ProducerSalesOrderPaymentMethodOutput(PaymentMethodValueObject Code, StatusLabelValueObject Label);

public sealed record GetProducerSalesOrderPaymentOutput(
    ProducerSalesOrderPaymentMethodOutput Method,
    IntegrationNameValueObject IntegrationName,
    ProducerSalesOrderStatusOutput Status);

/// <summary>Intermediação do pedido (RQ#0001): afiliado e taxa Ntix, ainda indisponíveis, com valor zero.</summary>
public sealed record GetProducerSalesOrderIntermediationOutput(
    ProducerSalesOrderStatusOutput Status,
    GetProducerSalesOrderFeeOutput Affiliate,
    GetProducerSalesOrderFeeOutput NtixFee);

public sealed record GetProducerSalesOrderFeeOutput(IntermediationAvailabilityValueObject Available, CentsValueObject AmountCents);
