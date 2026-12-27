using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Percentual do plano de intermediação (REQ19, RN1): maior que zero e no máximo 100.</summary>
public readonly struct IntermediationFeeValueObject
{
    public bool IsValid { get; }

    private readonly decimal _percentage;
    public decimal Value => IsValid
        ? _percentage
        : throw new InvalidOperationException("It is not possible to get intermediation fee because value object is invalid");

    public MethodResult MethodResult { get; }

    private IntermediationFeeValueObject(bool isValid, MethodResult methodResult, decimal percentage = 0)
    {
        IsValid = isValid;
        _percentage = percentage;
        MethodResult = methodResult;
    }

    private const string INTERMEDIATION_FEE_INVALID_NOTIFICATION_CODE = "INTERMEDIATION_FEE_INVALID";
    private const string INTERMEDIATION_FEE_INVALID_NOTIFICATION_MESSAGE = "A taxa de intermediação deve ser maior que zero e no máximo 100%.";

    public static IntermediationFeeValueObject Build(decimal? percentage)
    {
        if (percentage is null or <= 0 or > 100)
        {
            var notification = Notification.Error(code: INTERMEDIATION_FEE_INVALID_NOTIFICATION_CODE, message: INTERMEDIATION_FEE_INVALID_NOTIFICATION_MESSAGE);

            return new IntermediationFeeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new IntermediationFeeValueObject(isValid: true, methodResult: MethodResult.Success(), percentage: percentage.Value);
    }
}
