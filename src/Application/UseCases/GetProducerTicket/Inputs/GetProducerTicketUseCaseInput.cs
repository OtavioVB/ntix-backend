using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;

namespace Application.UseCases.GetProducerTicket.Inputs;

/// <summary>
/// Detalhe de um ingresso da produtora (RQ#0002, contrato v3). O slug vem da rota, já autorizado contra o do token; o id da produtora vem do claim <c>producer_id</c>.
/// O identificador do ingresso vem da rota e é validado antes de qualquer consulta.
/// </summary>
public sealed record GetProducerTicketUseCaseInput
{
    public ProducerIdValueObject ProducerId { get; }

    public SlugValueObject ProducerSlug { get; }

    public TicketIdValueObject TicketId { get; }

    private GetProducerTicketUseCaseInput(ProducerIdValueObject producerId, SlugValueObject producerSlug, TicketIdValueObject ticketId)
    {
        ProducerId = producerId;
        ProducerSlug = producerSlug;
        TicketId = ticketId;
    }

    public static GetProducerTicketUseCaseInput Create(string? producerId, string? producerSlug, string? ticketId)
        => new(
            producerId: ProducerIdValueObject.Build(producerId),
            producerSlug: SlugValueObject.Parse(producerSlug),
            ticketId: TicketIdValueObject.Build(ticketId));

    public MethodResult GetInputValidation()
        => MethodResult.Factory(
            ProducerId.MethodResult,
            ProducerSlug.MethodResult,
            TicketId.MethodResult);
}
