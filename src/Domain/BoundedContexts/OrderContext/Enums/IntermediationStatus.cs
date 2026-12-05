namespace Domain.BoundedContexts.OrderContext.Enums;

/// <summary>
/// Situação da intermediação do pedido (RQ#0001). <see cref="NOT_AVAILABLE"/>: o plano de intermediação da Ntix ainda não existe,
/// então afiliado e taxa saem zerados e indisponíveis.
/// </summary>
public enum IntermediationStatus
{
    NOT_AVAILABLE = 1,
}
