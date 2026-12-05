using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrder.Outputs;

/// <summary>
/// Detalhe do pedido pago (RQ#0001). Valores são objetos de valor; o conversor JSON da WebApi os serializa pelo valor simples.
/// O CPF sai só ofuscado (<see cref="OffuscatedValueObject"/>).
/// </summary>
public sealed record ProducerSalesOrderOutput(
    OrderCodeValueObject OrderCode,
    DateTimeValueObject PaidAt,
    SalesChannelValueObject Channel,
    ProducerSalesOrderEventOutput Event,
    CentsValueObject TotalCents,
    OrderItemQuantityValueObject Quantity,
    GetProducerSalesOrderBuyerOutput Buyer,
    IReadOnlyList<GetProducerSalesOrderItemOutput> Items,
    GetProducerSalesOrderPaymentOutput? Payment,
    GetProducerSalesOrderIntermediationOutput Intermediation);

public sealed record GetProducerSalesOrderBuyerOutput(FullNameValueObject Name, EmailValueObject Email, OffuscatedValueObject Cpf);

public sealed record GetProducerSalesOrderItemOutput(
    BatchNameValueObject BatchName,
    OrderItemQuantityValueObject Quantity,
    CentsValueObject UnitPriceCents,
    CentsValueObject TotalCents);

public sealed record GetProducerSalesOrderPaymentOutput(
    PaymentMethodValueObject Method,
    IntegrationNameValueObject IntegrationName,
    PaymentStatusValueObject Status);

/// <summary>Intermediação do pedido (RQ#0001): afiliado e taxa Ntix, ainda indisponíveis, com valor zero.</summary>
public sealed record GetProducerSalesOrderIntermediationOutput(
    IntermediationStatusValueObject Status,
    GetProducerSalesOrderFeeOutput Affiliate,
    GetProducerSalesOrderFeeOutput NtixFee);

public sealed record GetProducerSalesOrderFeeOutput(IntermediationAvailabilityValueObject Available, CentsValueObject AmountCents);
