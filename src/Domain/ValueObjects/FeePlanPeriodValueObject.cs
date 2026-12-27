using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Vigência do plano de intermediação (REQ19, RN3): o fim vem depois do início.</summary>
public readonly struct FeePlanPeriodValueObject
{
    public bool IsValid { get; }

    private readonly DateTime _startsAt;
    public DateTime StartsAt => IsValid
        ? _startsAt
        : throw new InvalidOperationException("It is not possible to get fee plan start because value object is invalid");

    private readonly DateTime _endsAt;
    public DateTime EndsAt => IsValid
        ? _endsAt
        : throw new InvalidOperationException("It is not possible to get fee plan end because value object is invalid");

    public MethodResult MethodResult { get; }

    private FeePlanPeriodValueObject(bool isValid, MethodResult methodResult, DateTime startsAt = default, DateTime endsAt = default)
    {
        IsValid = isValid;
        _startsAt = startsAt;
        _endsAt = endsAt;
        MethodResult = methodResult;
    }

    private const string FEE_PLAN_PERIOD_INVALID_NOTIFICATION_CODE = "FEE_PLAN_PERIOD_INVALID";
    private const string FEE_PLAN_PERIOD_INVALID_NOTIFICATION_MESSAGE = "A vigência do plano de intermediação precisa de início e de um fim posterior ao início.";

    public static FeePlanPeriodValueObject Build(DateTime? startsAt, DateTime? endsAt)
    {
        if (startsAt is null || endsAt is null || endsAt.Value <= startsAt.Value)
        {
            var notification = Notification.Error(code: FEE_PLAN_PERIOD_INVALID_NOTIFICATION_CODE, message: FEE_PLAN_PERIOD_INVALID_NOTIFICATION_MESSAGE);

            return new FeePlanPeriodValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new FeePlanPeriodValueObject(isValid: true, methodResult: MethodResult.Success(), startsAt: startsAt.Value, endsAt: endsAt.Value);
    }
}
