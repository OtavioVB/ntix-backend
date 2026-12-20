using Domain.BoundedContexts.EventContext.Enums;
using Domain.BoundedContexts.OrderContext.Entities;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.ValueObjects;
using UnitTests.Support;

namespace UnitTests.Events;

/// <summary>
/// Check-in do ingresso (REQ18, RN4 a RN9): cada recusa do domínio, a ordem em que são avaliadas e a janela do evento
/// (início inclusivo, fim exclusivo). Recusas de existência (RN2 e RN3) ficam no caso de uso.
/// </summary>
public sealed class TicketCheckInTests
{
    private const string NOT_PUBLISHED = "EVENT_NOT_PUBLISHED";
    private const string NOT_STARTED = "EVENT_NOT_STARTED";
    private const string ENDED = "EVENT_ENDED";
    private const string FROM_OTHER_EVENT = "TICKET_FROM_OTHER_EVENT";
    private const string ALREADY_USED = "TICKET_ALREADY_USED";

    private static readonly DateTime STARTS_AT = new(2026, 12, 20, 21, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ENDS_AT = STARTS_AT.AddHours(9);
    private static readonly IdValueObject EVENT_ID = IdValueObject.Build();
    private static readonly IdValueObject OTHER_EVENT_ID = IdValueObject.Build();

    private static readonly DateTime DURING = STARTS_AT.AddHours(1);

    private static Ticket Ticket(TicketStatus status = TicketStatus.VALID)
        => new(
            Id: IdValueObject.Build(),
            OrderItemId: IdValueObject.Build(),
            OrderId: IdValueObject.Build(),
            CustomerId: IdValueObject.Build(),
            EventId: EVENT_ID,
            Code: "AAAAAAAAAAAA",
            HolderName: "Marina Souza",
            Status: status,
            CreatedAt: OrderTestData.NOW,
            CreatedCorrelationId: OrderTestData.CORRELATION_ID);

    private static string SingleCode(Domain.CrossCutting.MethodResultContext.MethodResult result)
        => Assert.Single(result.Notifications).Code;

    [Fact]
    public void Given_ValidTicketInProgressEvent_When_CheckingIn_Should_Succeed()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, DURING);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Output);
    }

    [Fact]
    public void Given_TicketOfAnotherEvent_When_CheckingIn_Should_ReturnTicketFromOtherEvent()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(OTHER_EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, DURING);

        // Assert (RN4)
        Assert.False(result.IsSuccess);
        Assert.Equal(FROM_OTHER_EVENT, SingleCode(result));
    }

    [Fact]
    public void Given_UsedTicket_When_CheckingInAgain_Should_ReturnAlreadyUsed()
    {
        // Arrange
        var ticket = Ticket(TicketStatus.USED);

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, DURING);

        // Assert (RN5)
        Assert.False(result.IsSuccess);
        Assert.Equal(ALREADY_USED, SingleCode(result));
    }

    [Fact]
    public void Given_UsedTicketOfAnotherEvent_When_CheckingIn_Should_ReturnTicketFromOtherEventFirst()
    {
        // Arrange (RN4 antes de RN5)
        var ticket = Ticket(TicketStatus.USED);

        // Act
        var result = ticket.CheckIn(OTHER_EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, DURING);

        // Assert
        Assert.Equal(FROM_OTHER_EVENT, SingleCode(result));
    }

    [Fact]
    public void Given_UsedTicketOfEndedEvent_When_CheckingIn_Should_ReturnAlreadyUsedNotEnded()
    {
        // Arrange (RN9: já usado prevalece sobre encerrado)
        var ticket = Ticket(TicketStatus.USED);

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, ENDS_AT.AddHours(2));

        // Assert
        Assert.Equal(ALREADY_USED, SingleCode(result));
    }

    [Fact]
    public void Given_UsedTicketOfNotStartedEvent_When_CheckingIn_Should_ReturnAlreadyUsedNotStarted()
    {
        // Arrange (RN9: já usado prevalece sobre não começado)
        var ticket = Ticket(TicketStatus.USED);

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, STARTS_AT.AddHours(-2));

        // Assert
        Assert.Equal(ALREADY_USED, SingleCode(result));
    }

    [Fact]
    public void Given_UsedTicketOfDraftEvent_When_CheckingIn_Should_ReturnAlreadyUsedNotPublished()
    {
        // Arrange (RN9: já usado prevalece sobre rascunho)
        var ticket = Ticket(TicketStatus.USED);

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.DRAFT, STARTS_AT, ENDS_AT, DURING);

        // Assert
        Assert.Equal(ALREADY_USED, SingleCode(result));
    }

    [Fact]
    public void Given_DraftEvent_When_CheckingIn_Should_ReturnEventNotPublished()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.DRAFT, STARTS_AT, ENDS_AT, DURING);

        // Assert (RN6)
        Assert.Equal(NOT_PUBLISHED, SingleCode(result));
    }

    [Fact]
    public void Given_DraftEventBeforeStart_When_CheckingIn_Should_ReturnEventNotPublishedFirst()
    {
        // Arrange (RN6 antes de RN7)
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.DRAFT, STARTS_AT, ENDS_AT, STARTS_AT.AddHours(-1));

        // Assert
        Assert.Equal(NOT_PUBLISHED, SingleCode(result));
    }

    [Fact]
    public void Given_DraftEventAfterEnd_When_CheckingIn_Should_ReturnEventNotPublishedFirst()
    {
        // Arrange (RN6 antes de RN8)
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.DRAFT, STARTS_AT, ENDS_AT, ENDS_AT.AddHours(1));

        // Assert
        Assert.Equal(NOT_PUBLISHED, SingleCode(result));
    }

    [Fact]
    public void Given_NowOneTickBeforeStart_When_CheckingIn_Should_ReturnEventNotStarted()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, STARTS_AT.AddTicks(-1));

        // Assert (RN7: antes de starts_at, em microssegundos)
        Assert.Equal(NOT_STARTED, SingleCode(result));
    }

    [Fact]
    public void Given_NowExactlyAtStart_When_CheckingIn_Should_Succeed()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, STARTS_AT);

        // Assert (RN7: início inclusivo)
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Given_NowOneTickBeforeEnd_When_CheckingIn_Should_Succeed()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, ENDS_AT.AddTicks(-1));

        // Assert (RN8: antes de ends_at ainda entra)
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Given_NowExactlyAtEnd_When_CheckingIn_Should_ReturnEventEnded()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, ENDS_AT);

        // Assert (RN8: fim exclusivo)
        Assert.Equal(ENDED, SingleCode(result));
    }

    [Fact]
    public void Given_NowAfterEnd_When_CheckingIn_Should_ReturnEventEnded()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, ENDS_AT.AddDays(1));

        // Assert
        Assert.Equal(ENDED, SingleCode(result));
    }

    [Fact]
    public void Given_ValidCheckIn_When_Checking_Should_ReturnTheEntryWithTicketAndEvent()
    {
        // Arrange
        var ticket = Ticket();

        // Act
        var result = ticket.CheckIn(EVENT_ID, EventStatus.PUBLISHED, STARTS_AT, ENDS_AT, DURING);

        // Assert (RN10: a baixa e o snapshot ficam com o caso de uso; o domínio devolve a entrada)
        Assert.Equal(ticket.Id.Value, result.Output!.TicketId.Value);
        Assert.Equal(EVENT_ID.Value, result.Output.EventId.Value);
        Assert.Equal(DURING, result.Output.CheckedInAt.Value);
    }
}
