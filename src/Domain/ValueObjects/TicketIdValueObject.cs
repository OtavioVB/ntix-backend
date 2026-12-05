using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Identificador do ingresso (RQ#0002) vindo da rota ou gravado em <c>orders.ticket.id_ticket</c>: GUID em qualquer formato aceito por <see cref="Guid.TryParse(string?, out Guid)"/>.
/// Nunca gera um identificador quando o valor vem vazio, diferente de <see cref="IdValueObject"/>.
/// </summary>
public readonly struct TicketIdValueObject
{
    public bool IsValid { get; }

    private readonly Guid _id;
    public Guid Value => IsValid
        ? _id
        : throw new InvalidOperationException("It is not possible to get TicketId because value object is invalid");

    public MethodResult MethodResult { get; }

    private TicketIdValueObject(bool isValid, MethodResult methodResult, Guid id = default)
    {
        IsValid = isValid;
        _id = id;
        MethodResult = methodResult;
    }

    public const string TICKET_ID_INVALID_NOTIFICATION_CODE = "TICKET_ID_INVALID";
    private const string TICKET_ID_INVALID_NOTIFICATION_MESSAGE = "O identificador do ingresso deve ser um GUID válido.";

    public static TicketIdValueObject Build(string? value)
    {
        if (Guid.TryParse(value, out var parsed))
            return new TicketIdValueObject(isValid: true, id: parsed, methodResult: MethodResult.Success());

        var notification = Notification.Error(TICKET_ID_INVALID_NOTIFICATION_CODE, TICKET_ID_INVALID_NOTIFICATION_MESSAGE);

        return new TicketIdValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
    }
}
