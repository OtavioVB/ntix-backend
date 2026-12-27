using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerFeePlan.Inputs;

public sealed record GetProducerFeePlanUseCaseInput
{
    /// <summary>Produtora do claim <c>producer_id</c> do token: a consulta nunca usa a produtora da rota (RN7).</summary>
    public ProducerIdValueObject ProducerId { get; set; }

    private GetProducerFeePlanUseCaseInput(ProducerIdValueObject producerId)
    {
        ProducerId = producerId;
    }

    public static GetProducerFeePlanUseCaseInput Create(string? producerId)
        => new(ProducerIdValueObject.Build(producerId));

    public MethodResult GetInputValidation()
        => MethodResult.Factory(ProducerId.MethodResult);
}
