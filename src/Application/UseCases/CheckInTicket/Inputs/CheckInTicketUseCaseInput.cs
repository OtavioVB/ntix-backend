using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;

namespace Application.UseCases.CheckInTicket.Inputs;

/// <summary>
/// Check-in de um ingresso na portaria (REQ18). O slug vem da rota, já autorizado contra o do token (403 em outra produtora).
/// Os dados do aparelho são best-effort e não entram na validação: nunca recusam a entrada.
/// </summary>
public sealed record CheckInTicketUseCaseInput
{
    public SlugValueObject ProducerSlug { get; }

    public EventIdValueObject EventId { get; }

    public TicketCodeValueObject TicketCode { get; }

    public CheckInDeviceValueObject Device { get; }

    private CheckInTicketUseCaseInput(SlugValueObject producerSlug, EventIdValueObject eventId, TicketCodeValueObject ticketCode, CheckInDeviceValueObject device)
    {
        ProducerSlug = producerSlug;
        EventId = eventId;
        TicketCode = ticketCode;
        Device = device;
    }

    public static CheckInTicketUseCaseInput Create(string? producerSlug, string? eventId, string? ticketCode, CheckInDeviceValueObject device)
        => new(
            producerSlug: SlugValueObject.Parse(producerSlug),
            eventId: EventIdValueObject.Build(eventId),
            ticketCode: TicketCodeValueObject.Build(ticketCode),
            device: device);

    public MethodResult GetInputValidation()
        => MethodResult.Factory(
            ProducerSlug.MethodResult,
            EventId.MethodResult,
            TicketCode.MethodResult);
}
