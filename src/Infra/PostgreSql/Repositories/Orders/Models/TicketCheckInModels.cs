namespace Infra.PostgreSql.Repositories.Orders.Models;

/// <summary>Ingresso lido para o check-in, com o evento, o lote e o nome do cliente (REQ18). Tipos primitivos.</summary>
public sealed record TicketForCheckInModel(
    Guid Id,
    Guid OrderItemId,
    Guid OrderId,
    Guid CustomerId,
    Guid EventId,
    string Code,
    string HolderName,
    string Status,
    DateTime CreatedAt,
    Guid CreatedCorrelationId,
    string EventTitle,
    string BatchName,
    string CustomerName);

/// <summary>Linha de <c>orders.ticket_check_in</c>: o snapshot completo do check-in (REQ18, RN11), com tipos primitivos. Localização best-effort (contrato v2).</summary>
public sealed record TicketCheckInModel(
    Guid Id,
    Guid TicketId,
    string TicketCode,
    Guid EventId,
    Guid ProducerId,
    string EventTitle,
    Guid ProducerUserId,
    string ProducerUserName,
    Guid CustomerId,
    string CustomerName,
    string BatchName,
    DateTime CheckedInAt,
    string? IpAddress,
    string? UserAgent,
    string? BrowserName,
    string? BrowserVersion,
    string? OperatingSystem,
    string? OperatingSystemVersion,
    string? DeviceBrand,
    string? DeviceModel,
    Guid CreatedCorrelationId,
    decimal? Latitude,
    decimal? Longitude,
    decimal? AccuracyMeters);

/// <summary>Linha de <c>orders.ticket_check_in_refusal</c>: recusa do check-in com campos desnormalizados (contrato v2). Nulos quando o dado não existe ou não é válido.</summary>
public sealed record TicketCheckInRefusalModel(
    Guid Id,
    string RefusalCode,
    DateTime RefusedAt,
    Guid? TicketId,
    string? TicketCode,
    Guid? EventId,
    Guid ProducerId,
    string? EventTitle,
    string? TicketEventTitle,
    Guid ProducerUserId,
    string ProducerUserName,
    Guid? CustomerId,
    string? CustomerName,
    string? BatchName,
    string? IpAddress,
    string? UserAgent,
    string? BrowserName,
    string? BrowserVersion,
    string? OperatingSystem,
    string? OperatingSystemVersion,
    string? DeviceBrand,
    string? DeviceModel,
    decimal? Latitude,
    decimal? Longitude,
    decimal? AccuracyMeters,
    Guid CreatedCorrelationId);

/// <summary>Resumo da portaria: ingressos emitidos (venda do evento) e entradas já registradas (REQ18).</summary>
public sealed record TicketCheckInSummaryModel(int IssuedQuantity, int AdmittedQuantity);
