using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>
/// Contagem do resumo da portaria (REQ18): ingressos emitidos e entradas. Zero é válido (evento sem venda ou sem check-in);
/// negativo não.
/// </summary>
public readonly struct CheckInCountValueObject
{
    public bool IsValid { get; }

    private readonly int _value;
    public int Value => IsValid
        ? _value
        : throw new InvalidOperationException("It is not possible to get check-in count because value object is invalid");

    public MethodResult MethodResult { get; }

    private CheckInCountValueObject(bool isValid, MethodResult methodResult, int value = 0)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    private const string CHECK_IN_COUNT_INVALID_NOTIFICATION_CODE = "CHECK_IN_COUNT_INVALID";
    private const string CHECK_IN_COUNT_INVALID_NOTIFICATION_MESSAGE = "A contagem da portaria não pode ser negativa.";

    public static CheckInCountValueObject Build(int? count)
    {
        if (count is null or < 0)
        {
            var notification = Notification.Error(code: CHECK_IN_COUNT_INVALID_NOTIFICATION_CODE, message: CHECK_IN_COUNT_INVALID_NOTIFICATION_MESSAGE);

            return new CheckInCountValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new CheckInCountValueObject(isValid: true, methodResult: MethodResult.Success(), value: count.Value);
    }
}
