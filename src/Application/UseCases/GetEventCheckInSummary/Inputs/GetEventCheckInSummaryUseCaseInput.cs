using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;

namespace Application.UseCases.GetEventCheckInSummary.Inputs;

/// <summary>Resumo da portaria de um evento (REQ18). O slug vem da rota, já autorizado contra o do token.</summary>
public sealed record GetEventCheckInSummaryUseCaseInput
{
    public SlugValueObject ProducerSlug { get; }

    public EventIdValueObject EventId { get; }

    private GetEventCheckInSummaryUseCaseInput(SlugValueObject producerSlug, EventIdValueObject eventId)
    {
        ProducerSlug = producerSlug;
        EventId = eventId;
    }

    public static GetEventCheckInSummaryUseCaseInput Create(string? producerSlug, string? eventId)
        => new(
            producerSlug: SlugValueObject.Parse(producerSlug),
            eventId: EventIdValueObject.Build(eventId));

    public MethodResult GetInputValidation()
        => MethodResult.Factory(
            ProducerSlug.MethodResult,
            EventId.MethodResult);
}
