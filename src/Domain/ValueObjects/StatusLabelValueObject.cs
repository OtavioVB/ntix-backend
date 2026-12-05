using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Rótulo de tela de uma situação ou de um método de pagamento (RQ#0002): texto não vazio em português.</summary>
public readonly struct StatusLabelValueObject
{
    public bool IsValid { get; }

    private readonly string? _label;
    public string Value => IsValid
        ? _label!
        : throw new InvalidOperationException("It is not possible to get status label because value object is invalid");

    public MethodResult MethodResult { get; }

    private StatusLabelValueObject(bool isValid, MethodResult methodResult, string? label = null)
    {
        IsValid = isValid;
        _label = label;
        MethodResult = methodResult;
    }

    private const string STATUS_LABEL_INVALID_NOTIFICATION_CODE = "STATUS_LABEL_INVALID";
    private const string STATUS_LABEL_INVALID_NOTIFICATION_MESSAGE = "O rótulo da situação não pode ficar vazio.";

    public static StatusLabelValueObject Build(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            var notification = Notification.Error(STATUS_LABEL_INVALID_NOTIFICATION_CODE, STATUS_LABEL_INVALID_NOTIFICATION_MESSAGE);

            return new StatusLabelValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new StatusLabelValueObject(isValid: true, label: label, methodResult: MethodResult.Success());
    }
}
