using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Tipo da faixa do plano de intermediação (REQ19, RN1). Hoje só existe a taxa percentual.</summary>
public readonly struct FeePlanTierTypeValueObject
{
    public const string PERCENTAGE = "PERCENTAGE";

    public bool IsValid { get; }

    private readonly string _type;
    public string Value => IsValid
        ? _type
        : throw new InvalidOperationException("It is not possible to get fee plan tier type because value object is invalid");

    public MethodResult MethodResult { get; }

    private FeePlanTierTypeValueObject(bool isValid, MethodResult methodResult, string type = "")
    {
        IsValid = isValid;
        _type = type;
        MethodResult = methodResult;
    }

    private const string FEE_PLAN_TIER_TYPE_INVALID_NOTIFICATION_CODE = "FEE_PLAN_TIER_TYPE_INVALID";
    private const string FEE_PLAN_TIER_TYPE_INVALID_NOTIFICATION_MESSAGE = "O tipo da faixa do plano de intermediação não é válido.";

    public static FeePlanTierTypeValueObject Build(string? type)
    {
        if (type != PERCENTAGE)
        {
            var notification = Notification.Error(code: FEE_PLAN_TIER_TYPE_INVALID_NOTIFICATION_CODE, message: FEE_PLAN_TIER_TYPE_INVALID_NOTIFICATION_MESSAGE);

            return new FeePlanTierTypeValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new FeePlanTierTypeValueObject(isValid: true, methodResult: MethodResult.Success(), type: type);
    }
}
