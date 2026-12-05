using Domain.ValueObjects;

namespace Infra.PostgreSql.Repositories.Orders.Models;

/// <summary>Item de pedido pago, como vai para <c>orders.sale_entry</c> (REQ14). Preço em reais (<c>NUMERIC(18,2)</c>).</summary>
public sealed record SaleEntryModel(
    Guid OrderItemId,
    Guid OrderId,
    Guid ProducerId,
    Guid EventId,
    Guid TicketBatchId,
    int Quantity,
    decimal UnitPrice,
    DateTime PaidAt,
    Guid CorrelationId);

/// <summary>Resumo de vendas de um evento: capacidade dos lotes e vendas efetivadas. Valor em reais.</summary>
public sealed record EventSalesSummaryModel(int Capacity, int SoldQuantity, decimal GrossAmount, int PaidOrders);

/// <summary>Vendas efetivadas de um lote. Valor em reais.</summary>
public sealed record TicketBatchSalesTotalsModel(decimal GrossAmount, int PaidOrders);

/// <summary>Vendas efetivadas de um dia, no fuso do relatório. Valor em reais.</summary>
public sealed record DailySalesModel(DateOnly Date, int SoldQuantity, decimal GrossAmount, int PaidOrders);

/// <summary>Filtros da lista de vendas do produtor (REQ17). Já validados na Domain; datas em UTC, intervalo semiaberto em <c>paid_at</c>.</summary>
public sealed record SalesOrderFilterModel(Guid? EventId, string? SalesChannel, string? OrderCodePrefix, DateTime? PaidFromUtc, DateTime? PaidBeforeUtc);

/// <summary>Item vendido na lista do produtor (REQ17): uma linha por item do pedido pago, com comprador, evento e lote. Valor em reais.</summary>
public sealed record SalesOrderRowModel(
    string OrderCode,
    DateTime PaidAt,
    string SalesChannel,
    string BuyerName,
    string BuyerEmail,
    Guid EventId,
    string EventTitle,
    string BatchName,
    int Quantity,
    decimal UnitPrice);

/// <summary>
/// Pedido pago da produtora para o detalhe (RQ#0001, RQ#0002). O CPF já chega ofuscado (<see cref="OffuscatedValueObject"/>): o documento completo não sai da Infra.
/// Valor em reais. Pagamento e integração nulos quando o pedido não tem cobrança paga (pedido antigo).
/// </summary>
public sealed record SalesOrderDetailModel(
    string OrderCode,
    DateTime PaidAt,
    string Status,
    string SalesChannel,
    decimal TotalAmount,
    SalesOrderDetailEventModel Event,
    string BuyerName,
    string BuyerEmail,
    OffuscatedValueObject BuyerDocument,
    SalesOrderPaymentModel? Payment,
    SalesOrderIntegrationModel? Integration,
    IReadOnlyList<SalesOrderDetailItemModel> Items,
    IReadOnlyList<SalesOrderTicketModel> Tickets);

/// <summary>Evento do pedido no detalhe (RQ#0002, contrato v4): só o identificador. Os dados do evento vêm da consulta do evento.</summary>
public sealed record SalesOrderDetailEventModel(Guid Id);

/// <summary>Cobrança paga do pedido: método e situação gravada.</summary>
public sealed record SalesOrderPaymentModel(string PaymentMethod, string Status);

/// <summary>Integração que processou a cobrança paga: código e nome do fornecedor no catálogo e nome dado pelo produtor (RQ#0002, contrato v4).</summary>
public sealed record SalesOrderIntegrationModel(string ProviderCode, string ProviderName, string IntegrationName);

/// <summary>Item do pedido no detalhe: lote, quantidade e preço unitário congelado no pedido. Valor em reais.</summary>
public sealed record SalesOrderDetailItemModel(string BatchName, int Quantity, decimal UnitPrice);

/// <summary>Ingresso emitido do pedido, com o identificador e o código (RQ#0002).</summary>
public sealed record SalesOrderTicketModel(Guid Id, string Code);

/// <summary>
/// Ingresso da produtora para o detalhe (RQ#0002). Comprador com e-mail e CPF já ofuscado. Situação gravada (<c>VALID</c> ou <c>USED</c>)
/// e data de emissão (<c>orders.ticket.created_at</c>). O evento sai só pelo identificador (contrato v4).
/// </summary>
public sealed record SalesTicketDetailModel(
    Guid TicketId,
    string Code,
    string Status,
    DateTime IssuedAt,
    string OrderCode,
    Guid EventId,
    string BatchName,
    string BuyerName,
    string BuyerEmail,
    OffuscatedValueObject BuyerDocument);
