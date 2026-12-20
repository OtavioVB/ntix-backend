using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;

namespace Application.UseCases.CheckInTicket.Inputs;

/// <summary>
/// Check-in de um ingresso na portaria (REQ18). O slug vem da rota, já autorizado contra o do token (403 em outra produtora).
/// Os dados do aparelho e a localização são best-effort e não entram na validação: nunca recusam a entrada.
/// </summary>
public sealed record CheckInTicketUseCaseInput
{
    public SlugValueObject ProducerSlug { get; }

    public EventIdValueObject EventId { get; }

    public TicketCodeValueObject TicketCode { get; }

    public CheckInDeviceValueObject Device { get; }

    public OperatorLocationValueObject Location { get; }

    private CheckInTicketUseCaseInput(SlugValueObject producerSlug, EventIdValueObject eventId, TicketCodeValueObject ticketCode, CheckInDeviceValueObject device, OperatorLocationValueObject location)
    {
        ProducerSlug = producerSlug;
        EventId = eventId;
        TicketCode = ticketCode;
        Device = device;
        Location = location;
    }

    public static CheckInTicketUseCaseInput Create(string? producerSlug, string? eventId, string? ticketCode, CheckInDeviceValueObject device, OperatorLocationValueObject location)
        => new(
            producerSlug: SlugValueObject.Parse(producerSlug),
            eventId: EventIdValueObject.Build(eventId),
            ticketCode: TicketCodeValueObject.Build(ticketCode),
            device: device,
            location: location);

    public MethodResult GetInputValidation()
        => MethodResult.Factory(
            ProducerSlug.MethodResult,
            EventId.MethodResult,
            TicketCode.MethodResult);
}
