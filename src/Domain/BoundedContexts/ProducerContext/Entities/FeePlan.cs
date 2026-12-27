using Domain.ValueObjects;

namespace Domain.BoundedContexts.ProducerContext.Entities;

/// <summary>Plano de intermediação da produtora (REQ19): taxa sobre as compras e a vigência em que ela vale.</summary>
public sealed record FeePlan
{
    public FeePlan(IdValueObject id, IdValueObject producerId, FeePlanPeriodValueObject period, IntermediationFeeValueObject fee, DateTimeValueObject createdAt, IdValueObject createdCorrelationId)
    {
        Id = id;
        ProducerId = producerId;
        Period = period;
        Fee = fee;
        CreatedAt = createdAt;
        CreatedCorrelationId = createdCorrelationId;
    }

    public IdValueObject Id { get; set; }
    public IdValueObject ProducerId { get; set; }
    public FeePlanPeriodValueObject Period { get; set; }
    public IntermediationFeeValueObject Fee { get; set; }
    public DateTimeValueObject CreatedAt { get; set; }
    public IdValueObject CreatedCorrelationId { get; set; }

    /// <summary>
    /// Plano padrão do cadastro (RN1 e RN3): taxa única sem faixa, vigente do cadastro até <paramref name="validityDays"/> dias depois.
    /// O instante do cadastro vem do chamador, que lê o relógio pelo TimeProvider.
    /// </summary>
    public static FeePlan CreateDefault(IdValueObject producerId, DateTimeValueObject createdAt, IdValueObject createdCorrelationId, decimal percentage, int validityDays)
    {
        var fee = IntermediationFeeValueObject.Build(percentage);
        var period = FeePlanPeriodValueObject.Build(startsAt: createdAt.Value, endsAt: createdAt.Value.AddDays(validityDays));

        // Configuração inválida é erro de implantação, não recusa do usuário: quem chama trata como falha.
        if (!fee.IsValid || !period.IsValid)
            throw new InvalidOperationException("Plano de intermediação padrão inválido na configuração.");

        return new FeePlan(
            id: IdValueObject.Build(),
            producerId: producerId,
            period: period,
            fee: fee,
            createdAt: createdAt,
            createdCorrelationId: createdCorrelationId);
    }
}
