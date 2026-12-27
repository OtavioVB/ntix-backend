using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Situação do plano devolvida na consulta (REQ19, RN7). Hoje só existe o plano vigente.</summary>
public readonly struct FeePlanStatusValueObject
{
    public const string CURRENT = "CURRENT";

    public bool IsValid { get; }

    private readonly string _status;
    public string Value => IsValid
        ? _status
        : throw new InvalidOperationException("It is not possible to get fee plan status because value object is invalid");

    public MethodResult MethodResult { get; }

    private FeePlanStatusValueObject(bool isValid, MethodResult methodResult, string status = "")
    {
        IsValid = isValid;
        _status = status;
        MethodResult = methodResult;
    }

    private const string FEE_PLAN_STATUS_INVALID_NOTIFICATION_CODE = "FEE_PLAN_STATUS_INVALID";
    private const string FEE_PLAN_STATUS_INVALID_NOTIFICATION_MESSAGE = "A situação do plano de intermediação não é válida.";

    public static FeePlanStatusValueObject Build(string? status)
    {
        if (status != CURRENT)
        {
            var notification = Notification.Error(code: FEE_PLAN_STATUS_INVALID_NOTIFICATION_CODE, message: FEE_PLAN_STATUS_INVALID_NOTIFICATION_MESSAGE);

            return new FeePlanStatusValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new FeePlanStatusValueObject(isValid: true, methodResult: MethodResult.Success(), status: status);
    }
}
