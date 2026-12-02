using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Identificador de evento informado num filtro (REQ17): GUID em qualquer formato aceito por <see cref="Guid.TryParse(string?, out Guid)"/>.
/// Diferente de <see cref="IdValueObject"/>, nunca gera um identificador quando o valor vem vazio.
/// </summary>
public readonly struct EventIdValueObject
{
    public bool IsValid { get; }

    private readonly Guid _id;
    public Guid Value => IsValid
        ? _id
        : throw new InvalidOperationException("It is not possible to get EventId because value object is invalid");

    public MethodResult MethodResult { get; }

    private EventIdValueObject(bool isValid, MethodResult methodResult, Guid id = default)
    {
        IsValid = isValid;
        _id = id;
        MethodResult = methodResult;
    }

    public const string EVENT_ID_INVALID_NOTIFICATION_CODE = "EVENT_ID_INVALID";
    private const string EVENT_ID_INVALID_NOTIFICATION_MESSAGE = "O identificador do evento deve ser um GUID válido.";

    public static EventIdValueObject Build(string? value)
    {
        if (Guid.TryParse(value, out var parsed))
            return new EventIdValueObject(isValid: true, id: parsed, methodResult: MethodResult.Success());

        var notification = Notification.Error(EVENT_ID_INVALID_NOTIFICATION_CODE, EVENT_ID_INVALID_NOTIFICATION_MESSAGE);

        return new EventIdValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
    }
}
