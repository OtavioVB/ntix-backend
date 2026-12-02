using Domain.ValueObjects;

namespace Application.UseCases.GetProducerSalesOrders.Outputs;

/// <summary>
/// Venda de um item do pedido pago (REQ17, RN10). Valores são objetos de valor; o conversor JSON da WebApi os serializa pelo valor simples.
/// </summary>
public sealed record ProducerSalesOrderItemOutput(
    OrderCodeValueObject OrderCode,
    DateTimeValueObject PaidAt,
    SalesChannelValueObject Channel,
    ProducerSalesOrderBuyerOutput Buyer,
    ProducerSalesOrderEventOutput Event,
    BatchNameValueObject BatchName,
    OrderItemQuantityValueObject Quantity,
    CentsValueObject UnitPriceCents,
    CentsValueObject TotalCents,
    CentsValueObject FeeCents,
    CentsValueObject CommissionCents);

public sealed record ProducerSalesOrderBuyerOutput(FullNameValueObject Name, EmailValueObject Email);

public sealed record ProducerSalesOrderEventOutput(EventIdValueObject Id, EventTitleValueObject Name);

/// <summary>Uma página da lista de vendas do produtor, do mais recente ao mais antigo. Sem total de itens (REQ17, RN9).</summary>
public sealed record ProducerSalesOrdersPageOutput(IReadOnlyList<ProducerSalesOrderItemOutput> Items, PageValueObject Page);
