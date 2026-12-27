using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Quantidade de dias do plano de intermediação (REQ19, RN8): total e restantes. Zero é válido; negativo não.</summary>
public readonly struct FeePlanDaysValueObject
{
    public bool IsValid { get; }

    private readonly int _days;
    public int Value => IsValid
        ? _days
        : throw new InvalidOperationException("It is not possible to get fee plan days because value object is invalid");

    public MethodResult MethodResult { get; }

    private FeePlanDaysValueObject(bool isValid, MethodResult methodResult, int days = 0)
    {
        IsValid = isValid;
        _days = days;
        MethodResult = methodResult;
    }

    private const string FEE_PLAN_DAYS_INVALID_NOTIFICATION_CODE = "FEE_PLAN_DAYS_INVALID";
    private const string FEE_PLAN_DAYS_INVALID_NOTIFICATION_MESSAGE = "A quantidade de dias do plano de intermediação não pode ser negativa.";

    public static FeePlanDaysValueObject Build(int? days)
    {
        if (days is null or < 0)
        {
            var notification = Notification.Error(code: FEE_PLAN_DAYS_INVALID_NOTIFICATION_CODE, message: FEE_PLAN_DAYS_INVALID_NOTIFICATION_MESSAGE);

            return new FeePlanDaysValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new FeePlanDaysValueObject(isValid: true, methodResult: MethodResult.Success(), days: days.Value);
    }
}
