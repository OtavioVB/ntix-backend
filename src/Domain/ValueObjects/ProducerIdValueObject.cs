using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Identificador da produtora vindo do claim <c>producer_id</c> do token (RQ#0001). Nunca gera um identificador novo quando vem vazio.
/// </summary>
public readonly struct ProducerIdValueObject
{
    public bool IsValid { get; }

    private readonly Guid _id;
    public Guid Value => IsValid
        ? _id
        : throw new InvalidOperationException("It is not possible to get ProducerId because value object is invalid");

    public MethodResult MethodResult { get; }

    private ProducerIdValueObject(bool isValid, MethodResult methodResult, Guid id = default)
    {
        IsValid = isValid;
        _id = id;
        MethodResult = methodResult;
    }

    public const string PRODUCER_ID_INVALID_NOTIFICATION_CODE = "PRODUCER_ID_INVALID";
    private const string PRODUCER_ID_INVALID_NOTIFICATION_MESSAGE = "O identificador da produtora do token não é válido.";

    public static ProducerIdValueObject Build(string? value)
    {
        if (Guid.TryParse(value, out var parsed))
            return new ProducerIdValueObject(isValid: true, id: parsed, methodResult: MethodResult.Success());

        var notification = Notification.Error(PRODUCER_ID_INVALID_NOTIFICATION_CODE, PRODUCER_ID_INVALID_NOTIFICATION_MESSAGE);

        return new ProducerIdValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
    }
}
