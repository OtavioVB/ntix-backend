namespace Application.UseCases.Base.Configuration;

/// <summary>Plano de intermediação padrão da produtora cadastrada (REQ19, RN1 e RN3).</summary>
public sealed record IntermediationConfiguration
{
    /// <summary>Taxa única, em percentual, sobre todas as compras (RN1).</summary>
    public decimal DefaultPercentage { get; init; } = 6;

    /// <summary>Dias de vigência do plano criado no cadastro, a partir do cadastro (RN3).</summary>
    public int DefaultValidityDays { get; init; } = 365;
}
