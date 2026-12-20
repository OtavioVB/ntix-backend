using Domain.ValueObjects;

namespace Application.UseCases.CheckInTicket.Outputs;

/// <summary>
/// Resultado do check-in (REQ18). No sucesso traz o dono do ingresso e quem validou. Na recusa, traz só o <see cref="Refusal"/>
/// que o controller devolve ao front (<c>TICKET_FROM_OTHER_EVENT</c> e <c>TICKET_ALREADY_USED</c>).
/// </summary>
public sealed record CheckInTicketOutput(
    TicketCodeValueObject? TicketCode = null,
    FullNameValueObject? CustomerName = null,
    BatchNameValueObject? BatchName = null,
    DateTimeValueObject? CheckedInAt = null,
    FullNameValueObject? ValidatedBy = null,
    CheckInRefusalOutput? Refusal = null);

/// <summary>Dados da recusa: <c>EventName</c> em outro evento; <c>CheckedInAt</c> e <c>ValidatedBy</c> em ingresso já utilizado.</summary>
public sealed record CheckInRefusalOutput(
    EventTitleValueObject? EventName = null,
    DateTimeValueObject? CheckedInAt = null,
    FullNameValueObject? ValidatedBy = null);
