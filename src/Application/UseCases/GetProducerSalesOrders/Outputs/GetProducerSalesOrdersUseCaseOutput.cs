namespace Application.UseCases.GetProducerSalesOrders.Outputs;

/// <summary>Venda de um item do pedido pago (REQ17). Valores em centavos.</summary>
public sealed record ProducerSalesOrderItemOutput(
    string OrderCode,
    DateTime PaidAt,
    string Channel,
    string? AffiliateName,
    ProducerSalesOrderBuyerOutput Buyer,
    ProducerSalesOrderEventOutput Event,
    string BatchName,
    int Quantity,
    long UnitPriceCents,
    long TotalCents,
    long FeeCents,
    long CommissionCents);

public sealed record ProducerSalesOrderBuyerOutput(string Name, string Email);

public sealed record ProducerSalesOrderEventOutput(Guid Id, string Name);

/// <summary>Uma página da lista de vendas do produtor, do mais recente ao mais antigo.</summary>
public sealed record ProducerSalesOrdersPageOutput(IReadOnlyList<ProducerSalesOrderItemOutput> Items, int Page, int PageSize, int TotalItems)
{
    public int TotalPages => (TotalItems + PageSize - 1) / PageSize;
}
