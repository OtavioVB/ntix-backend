using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Events.Models;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Models;

namespace UnitTests.Support;

/// <summary>Dados do check-in do ingresso (REQ18) compartilhados pelos testes unitários, com as formas reais de Application e Infra.</summary>
public static class CheckInTestData
{
    public const string TICKET_CODE = "A2B3C4D5E6F7";
    public const string CUSTOMER_NAME = "Maria Souza";
    public const string PRODUCER_USER_NAME = "João da Portaria";
    public const string BATCH_NAME = "Pista - 1º lote";
    public const string EVENT_TITLE = "Festival Horizonte";
    public const string OTHER_EVENT_TITLE = "Festival Antigo";
    public const string USER_AGENT = "Mozilla/5.0 (Linux; Android 14; SM-S918B) Chrome/131.0.0.0 Mobile Safari/537.36";
    public const string IP = "203.0.113.10";

    public static readonly Guid PRODUCER_ID = Guid.Parse("8e7f6a5b-4c3d-4e2f-9a1b-0c9d8e7f6a5b");
    public static readonly Guid PRODUCER_USER_ID = Guid.Parse("2b3c4d5e-6f7a-4b8c-9d0e-1f2a3b4c5d6e");
    public static readonly Guid EVENT_ID = Guid.Parse("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f");
    public static readonly Guid TICKET_ID = Guid.Parse("c1d2e3f4-0a1b-4c2d-8e3f-4a5b6c7d8e9f");
    public static readonly Guid CUSTOMER_ID = Guid.Parse("1d2c3b4a-5e6f-4a7b-8c9d-0e1f2a3b4c5d");
    public static readonly Guid ORDER_ID = Guid.Parse("6a7b8c9d-0e1f-4a2b-8c3d-4e5f6a7b8c9d");
    public static readonly Guid ORDER_ITEM_ID = Guid.Parse("7b8c9d0e-1f2a-4b3c-9d4e-5f6a7b8c9d0e");
    public static readonly Guid BATCH_ID = Guid.Parse("8c9d0e1f-2a3b-4c4d-8e5f-6a7b8c9d0e1f");

    public static readonly DateTime STARTS_AT = new(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime ENDS_AT = STARTS_AT.AddHours(9);

    /// <summary>Entrada com aparelho completo, como o controller monta a partir do corpo e dos cabeçalhos.</summary>
    /// <summary>Localização de quem lê (REQ18 v2): ausente por padrão, como quando o aparelho não dá a posição.</summary>
    /// <remarks>TODO(confirmar com dotnet-developer): <c>CheckInTicketUseCaseInput.Create</c> recebe <c>location</c> do tipo <c>OperatorLocationValueObject</c> (nulável).</remarks>
    public static CheckInTicketUseCaseInput Input(string ticketCode = TICKET_CODE, string? userAgent = USER_AGENT, string? ip = IP, OperatorLocationValueObject? location = null)
        => CheckInTicketUseCaseInput.Create(
            producerSlug: ProducerSessionTestData.PRODUCER_SLUG,
            eventId: EVENT_ID.ToString(),
            ticketCode: ticketCode,
            device: CheckInDeviceValueObject.Build(
                browserName: "Chrome",
                browserVersion: "131.0",
                operatingSystem: "Android",
                operatingSystemVersion: "14",
                deviceBrand: "Samsung",
                deviceModel: "SM-S918B",
                ipAddress: ip,
                userAgent: userAgent),
            location: location ?? OperatorLocationValueObject.Build(null, null, null));

    public static EventModel Event(string status = "PUBLISHED", string title = EVENT_TITLE)
        => new(
            Id: EVENT_ID, ProducerId: PRODUCER_ID, Title: title, Slug: "festival-horizonte", Description: null, Category: "FESTIVALS",
            StartsAt: STARTS_AT, EndsAt: ENDS_AT, DoorsOpenAt: null, VenueName: "Parque das Dunas", Address: "Av. Beira-Mar, 1200",
            City: "Recife", State: "PE", AgeRating: "AGE_16", ImageUrl: null, Status: status,
            CreatedAt: STARTS_AT.AddDays(-30), CreatedCorrelationId: Guid.NewGuid(), UpdatedAt: STARTS_AT.AddDays(-1), UpdatedCorrelationId: Guid.NewGuid());

    public static ProducerUserModel ProducerUser()
        => new(
            Id: PRODUCER_USER_ID, ProducerId: PRODUCER_ID, Name: PRODUCER_USER_NAME, Email: "joao@produtora.com",
            PasswordHash: [1], PasswordSalt: [2], UserType: "ADMINISTRATOR", Status: "ACTIVE",
            CreatedAt: STARTS_AT.AddDays(-30), CreatedCorrelationId: Guid.NewGuid());

    public static TicketForCheckInModel Ticket(Guid? eventId = null, string status = "VALID", string eventTitle = EVENT_TITLE)
        => new(
            Id: TICKET_ID, OrderItemId: ORDER_ITEM_ID, OrderId: ORDER_ID, CustomerId: CUSTOMER_ID, EventId: eventId ?? EVENT_ID,
            Code: TICKET_CODE, HolderName: CUSTOMER_NAME, Status: status, CreatedAt: STARTS_AT.AddDays(-2), CreatedCorrelationId: Guid.NewGuid(),
            EventTitle: eventTitle, BatchName: BATCH_NAME, CustomerName: CUSTOMER_NAME);

    /// <summary>Snapshot gravado numa primeira entrada: é ele que responde quem validou e quando na recusa de ingresso já utilizado.</summary>
    public static TicketCheckInModel PreviousCheckIn()
        => new(
            Id: Guid.Parse("7a8b9c0d-1e2f-4a3b-8c4d-5e6f7a8b9c0d"), TicketId: TICKET_ID, TicketCode: TICKET_CODE, EventId: EVENT_ID, ProducerId: PRODUCER_ID,
            EventTitle: EVENT_TITLE, ProducerUserId: PRODUCER_USER_ID, ProducerUserName: PRODUCER_USER_NAME, CustomerId: CUSTOMER_ID,
            CustomerName: CUSTOMER_NAME, BatchName: BATCH_NAME, CheckedInAt: STARTS_AT.AddMinutes(5), IpAddress: IP, UserAgent: USER_AGENT,
            BrowserName: "Chrome", BrowserVersion: "131.0", OperatingSystem: "Android", OperatingSystemVersion: "14", DeviceBrand: "Samsung",
            DeviceModel: "SM-S918B", CreatedCorrelationId: Guid.NewGuid(),
            Latitude: null, Longitude: null, AccuracyMeters: null);

    /// <summary>Saída do caso de uso numa entrada liberada: dono do ingresso e quem validou.</summary>
    public static CheckInTicketOutput Output()
        => new(
            TicketCode: TicketCodeValueObject.Build(TICKET_CODE),
            CustomerName: FullNameValueObject.Build(CUSTOMER_NAME),
            BatchName: BatchNameValueObject.Build(BATCH_NAME),
            CheckedInAt: DateTimeValueObject.Build(STARTS_AT.AddMinutes(5)),
            ValidatedBy: FullNameValueObject.Build(PRODUCER_USER_NAME));
}
