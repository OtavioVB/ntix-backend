using Domain.BoundedContexts.OrderContext.Enums;
using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Situação gravada do ingresso (RQ#0002), aceita só pelo nome exato: VALID ou USED. O rótulo de tela fica na Application.</summary>
public readonly struct TicketStatusValueObject
{
    public bool IsValid { get; }

    private readonly TicketStatus _status;
    public TicketStatus Value => IsValid
        ? _status
        : throw new InvalidOperationException("It is not possible to get ticket status because value object is invalid");

    public MethodResult MethodResult { get; }

    private TicketStatusValueObject(bool isValid, MethodResult methodResult, TicketStatus status = default)
    {
        IsValid = isValid;
        _status = status;
        MethodResult = methodResult;
    }

    private const string TICKET_STATUS_INVALID_NOTIFICATION_CODE = "TICKET_STATUS_INVALID";
    private const string TICKET_STATUS_INVALID_NOTIFICATION_MESSAGE = "A situação do ingresso deve ser VALID ou USED.";

    public static TicketStatusValueObject Build(string? status)
    {
        if (status is null || !Enum.GetNames<TicketStatus>().Contains(status))
        {
            var notification = Notification.Error(TICKET_STATUS_INVALID_NOTIFICATION_CODE, TICKET_STATUS_INVALID_NOTIFICATION_MESSAGE);

            return new TicketStatusValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new TicketStatusValueObject(isValid: true, status: Enum.Parse<TicketStatus>(status), methodResult: MethodResult.Success());
    }
}
