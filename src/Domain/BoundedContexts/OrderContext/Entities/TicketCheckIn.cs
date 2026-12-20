using Domain.ValueObjects;

namespace Domain.BoundedContexts.OrderContext.Entities;

/// <summary>Entrada de um ingresso na portaria (REQ18, RN10): o fato do check-in, gerado pelo ingresso. O snapshot completo (cliente, produtora, aparelho) é montado pela Application.</summary>
public sealed record TicketCheckIn(
    IdValueObject Id,
    IdValueObject TicketId,
    TicketCodeValueObject TicketCode,
    IdValueObject EventId,
    DateTimeValueObject CheckedInAt);
