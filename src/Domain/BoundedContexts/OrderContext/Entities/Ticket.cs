using Domain.BoundedContexts.EventContext.Enums;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;
using Domain.ValueObjects;

namespace Domain.BoundedContexts.OrderContext.Entities;

/// <summary>Ingresso de uma unidade comprada, emitido na confirmação do pagamento (REQ8, RN7). O titular é o nome do comprador.</summary>
public sealed record Ticket(
    IdValueObject Id,
    IdValueObject OrderItemId,
    IdValueObject OrderId,
    IdValueObject CustomerId,
    IdValueObject EventId,
    string Code,
    string HolderName,
    TicketStatus Status,
    DateTime CreatedAt,
    IdValueObject CreatedCorrelationId)
{
    /// <summary>Mesmo ingresso com outro código, usado quando o código sorteado colide no banco (RN7).</summary>
    public Ticket WithNewCode()
        => this with { Code = TicketCodeValueObject.Generate().Value };

    public const string TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE = "TICKET_FROM_OTHER_EVENT";
    private const string TICKET_FROM_OTHER_EVENT_NOTIFICATION_MESSAGE = "O ingresso é de outro evento.";

    public const string TICKET_ALREADY_USED_NOTIFICATION_CODE = "TICKET_ALREADY_USED";
    private const string TICKET_ALREADY_USED_NOTIFICATION_MESSAGE = "O ingresso já foi utilizado na portaria.";

    public const string EVENT_NOT_PUBLISHED_NOTIFICATION_CODE = "EVENT_NOT_PUBLISHED";
    private const string EVENT_NOT_PUBLISHED_NOTIFICATION_MESSAGE = "O evento ainda está em rascunho e não recebe check-in.";

    public const string EVENT_NOT_STARTED_NOTIFICATION_CODE = "EVENT_NOT_STARTED";
    private const string EVENT_NOT_STARTED_NOTIFICATION_MESSAGE = "O evento ainda não começou. O check-in começa no início do evento.";

    public const string EVENT_ENDED_NOTIFICATION_CODE = "EVENT_ENDED";
    private const string EVENT_ENDED_NOTIFICATION_MESSAGE = "O evento já terminou e não recebe mais check-in.";

    /// <summary>
    /// Confere o ingresso contra o evento informado (REQ18, RN4 a RN8), nessa ordem. Ingresso já usado vem antes da situação e da janela,
    /// para nunca virar "evento encerrado" (RN9). <paramref name="eventStatus"/> é a situação gravada, sem a derivada de término,
    /// para o rascunho ser recusado antes da janela.
    /// </summary>
    public MethodResult<TicketCheckIn> CheckIn(IdValueObject eventId, EventStatus eventStatus, DateTime startsAt, DateTime endsAt, DateTime now)
    {
        if (EventId.Value != eventId.Value)
            return Refuse(TICKET_FROM_OTHER_EVENT_NOTIFICATION_CODE, TICKET_FROM_OTHER_EVENT_NOTIFICATION_MESSAGE);

        if (Status == TicketStatus.USED)
            return Refuse(TICKET_ALREADY_USED_NOTIFICATION_CODE, TICKET_ALREADY_USED_NOTIFICATION_MESSAGE);

        if (eventStatus != EventStatus.PUBLISHED)
            return Refuse(EVENT_NOT_PUBLISHED_NOTIFICATION_CODE, EVENT_NOT_PUBLISHED_NOTIFICATION_MESSAGE);

        if (now < startsAt)
            return Refuse(EVENT_NOT_STARTED_NOTIFICATION_CODE, EVENT_NOT_STARTED_NOTIFICATION_MESSAGE);

        if (now >= endsAt)
            return Refuse(EVENT_ENDED_NOTIFICATION_CODE, EVENT_ENDED_NOTIFICATION_MESSAGE);

        return MethodResult<TicketCheckIn>.Success(new TicketCheckIn(
            Id: IdValueObject.Build(),
            TicketId: Id,
            TicketCode: TicketCodeValueObject.Build(Code),
            EventId: EventId,
            CheckedInAt: DateTimeValueObject.Build(now)));
    }

    private static MethodResult<TicketCheckIn> Refuse(string code, string message)
        => MethodResult<TicketCheckIn>.Error([Notification.Error(code: code, message: message)]);
}
