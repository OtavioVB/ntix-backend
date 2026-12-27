using Domain.ValueObjects;

namespace Application.UseCases.GetProducerFeePlan.Outputs;

/// <summary>
/// Plano de intermediação vigente (REQ19). <c>TotalDays</c> e <c>DaysLeft</c> saem calculados pela API (RN8), para a tela não calcular regra de resumo.
/// O conversor JSON da WebApi serializa os objetos de valor pelo valor simples.
/// </summary>
public sealed record ProducerFeePlanOutput(
    IdValueObject Id,
    FeePlanStatusValueObject Status,
    DateTimeValueObject StartsAt,
    DateTimeValueObject EndsAt,
    FeePlanDaysValueObject TotalDays,
    FeePlanDaysValueObject DaysLeft,
    IReadOnlyList<ProducerFeePlanTierOutput> Tiers);

/// <summary>Faixa do plano. <c>UpToCents</c> nulo significa sem limite superior (RN1).</summary>
public sealed record ProducerFeePlanTierOutput(CentsValueObject? UpToCents, FeePlanTierTypeValueObject Type, IntermediationFeeValueObject Value);
