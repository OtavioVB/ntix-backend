using Application.UseCases.CheckInTicket;
using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Events.Interfaces;
using Infra.PostgreSql.Repositories.Events.Models;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UnitTests.Support;

namespace UnitTests.UseCases.CheckInTicket;

/// <summary>
/// Caso de uso do check-in (REQ18): recusas RN2 a RN8 na ordem do domínio, snapshot e USED na mesma transação (RN10), corrida do
/// <c>MarkAsUsedAsync</c> falso tratada como TICKET_ALREADY_USED (RN12), dados do aparelho best-effort e log sem IP nem user-agent.
/// </summary>
public sealed class CheckInTicketUseCaseTests
{
    private const string EVENT_NOT_FOUND = "EVENT_NOT_FOUND";
    private const string TICKET_NOT_FOUND = "TICKET_NOT_FOUND";
    private const string FROM_OTHER_EVENT = "TICKET_FROM_OTHER_EVENT";
    private const string ALREADY_USED = "TICKET_ALREADY_USED";
    private const string NOT_PUBLISHED = "EVENT_NOT_PUBLISHED";
    private const string NOT_STARTED = "EVENT_NOT_STARTED";
    private const string ENDED = "EVENT_ENDED";
    private const string CANCELED = "CHECK_IN_TICKET_CANCELED";

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly IProducerUserRepository _producerUserRepository = Substitute.For<IProducerUserRepository>();
    private readonly IEventRepository _eventRepository = Substitute.For<IEventRepository>();
    private readonly ITicketCheckInRepository _repository = Substitute.For<ITicketCheckInRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CapturingLogger<CheckInTicketUseCase> _logger = new();
    private FakeTimeProvider _clock = new(new DateTimeOffset(CheckInTestData.STARTS_AT.AddHours(1)));

    private readonly AuditableInfoValueObject _auditableInfo = AuditableInfoValueObject.Build(
        ProducerSessionTestData.CORRELATION_ID, "ntix-web", CheckInTestData.PRODUCER_USER_ID.ToString(), ProducerSessionTestData.REQUESTED_AT);

    public CheckInTicketUseCaseTests()
    {
        _producerRepository.GetIdBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(CheckInTestData.PRODUCER_ID);
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Event());
        _producerUserRepository.GetByIdAsync(CheckInTestData.PRODUCER_USER_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.ProducerUser());
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Ticket());
        _repository.MarkAsUsedAsync(CheckInTestData.TICKET_ID, Arg.Any<CancellationToken>()).Returns(true);
        _repository.GetByTicketAsync(CheckInTestData.TICKET_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.PreviousCheckIn());
    }


    private CheckInTicketUseCase UseCase()
        => new(_producerRepository, _producerUserRepository, _eventRepository, _repository, _unitOfWork, _clock, _logger);

    private Task<MethodResult<CheckInTicketOutput>> ExecuteAsync(CheckInTicketUseCaseInput? input = null, CancellationToken cancellationToken = default)
        => UseCase().ExecuteAsync(input ?? CheckInTestData.Input(), _auditableInfo, cancellationToken);

    private static string Code(MethodResult result)
        => Assert.Single(result.Notifications).Code;

    [Fact]
    public async Task Given_ValidTicketAndEventInProgress_When_CheckingIn_Should_ReturnOwnerNameAndValidatorName()
    {
        // Act
        var result = await ExecuteAsync();

        // Assert (RN10: nome do cliente vem do perfil; validatedBy é o usuário da produtora)
        Assert.True(result.IsSuccess);
        Assert.Equal(CheckInTestData.CUSTOMER_NAME, result.Output!.CustomerName!.Value.Value);
        Assert.Equal(CheckInTestData.PRODUCER_USER_NAME, result.Output.ValidatedBy!.Value.Value);
    }

    [Fact]
    public async Task Given_ValidTicketAndEventInProgress_When_CheckingIn_Should_MarkUsedInsertSnapshotAndCommit()
    {
        // Act
        await ExecuteAsync();

        // Assert (RN10: mesma transação)
        await _repository.Received(1).MarkAsUsedAsync(CheckInTestData.TICKET_ID, Arg.Any<CancellationToken>());
        await _repository.Received(1).InsertAsync(Arg.Any<TicketCheckInModel>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ValidCheckIn_When_Inserting_Should_SnapshotProducerUserCustomerAndDevice()
    {
        // Act
        await ExecuteAsync();

        // Assert (RN11)
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot =>
                snapshot.ProducerUserId == CheckInTestData.PRODUCER_USER_ID
                && snapshot.ProducerUserName == CheckInTestData.PRODUCER_USER_NAME
                && snapshot.CustomerId == CheckInTestData.CUSTOMER_ID
                && snapshot.CustomerName == CheckInTestData.CUSTOMER_NAME
                && snapshot.TicketCode == CheckInTestData.TICKET_CODE
                && snapshot.EventId == CheckInTestData.EVENT_ID
                && snapshot.EventTitle == CheckInTestData.EVENT_TITLE
                && snapshot.IpAddress == CheckInTestData.IP
                && snapshot.UserAgent == CheckInTestData.USER_AGENT
                && snapshot.BrowserName == "Chrome"
                && snapshot.DeviceModel == "SM-S918B"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_NoUserAgentNorIp_When_CheckingIn_Should_SucceedWithNullDeviceFields()
    {
        // Arrange (RN11: o aparelho é best-effort e nunca trava a entrada)
        var input = CheckInTestData.Input(userAgent: null, ip: "não é ip");

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot => snapshot.IpAddress == null && snapshot.UserAgent == null && snapshot.BrowserName == "Chrome"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_UnknownProducerSlug_When_CheckingIn_Should_ReturnEventNotFoundAndRollback()
    {
        // Arrange (RN2)
        _producerRepository.GetIdBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, Code(result));
        await _repository.DidNotReceiveWithAnyArgs().GetTicketForCheckInAsync(default, default!, default);
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_EventOfAnotherProducerOrMissing_When_CheckingIn_Should_ReturnEventNotFoundAndRollback()
    {
        // Arrange (RN2)
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns((EventModel?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, Code(result));
        await _repository.DidNotReceiveWithAnyArgs().MarkAsUsedAsync(default);
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ExecutorOfAnotherProducer_When_CheckingIn_Should_ReturnEventNotFoundAndRollback()
    {
        // Arrange (defesa em profundidade: o usuário do token precisa ser desta produtora)
        _producerUserRepository.GetByIdAsync(CheckInTestData.PRODUCER_USER_ID, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.ProducerUser() with { ProducerId = Guid.NewGuid() });

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, Code(result));
        await _repository.DidNotReceiveWithAnyArgs().GetTicketForCheckInAsync(default, default!, default);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ExecutorNotFound_When_CheckingIn_Should_ReturnEventNotFoundAndRollback()
    {
        // Arrange
        _producerUserRepository.GetByIdAsync(CheckInTestData.PRODUCER_USER_ID, Arg.Any<CancellationToken>()).Returns((ProducerUserModel?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, Code(result));
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_TicketNotOfProducer_When_CheckingIn_Should_ReturnTicketNotFoundWithoutRevealingMore()
    {
        // Arrange (RN3)
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns((TicketForCheckInModel?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(TICKET_NOT_FOUND, Code(result));
        Assert.Null(result.Output?.Refusal);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
    }

    [Fact]
    public async Task Given_TicketOfAnotherEventOfTheProducer_When_CheckingIn_Should_ReturnTicketFromOtherEventWithEventName()
    {
        // Arrange (RN4)
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.Ticket(eventId: Guid.NewGuid(), eventTitle: CheckInTestData.OTHER_EVENT_TITLE));

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(FROM_OTHER_EVENT, Code(result));
        Assert.Equal(CheckInTestData.OTHER_EVENT_TITLE, result.Output!.Refusal!.EventName!.Value.Value);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_UsedTicket_When_CheckingIn_Should_ReturnAlreadyUsedWithWhenAndWhoFromSnapshot()
    {
        // Arrange (RN5): horário e quem validou vêm do snapshot gravado na primeira leitura
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.Ticket(status: "USED"));

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(ALREADY_USED, Code(result));
        Assert.Equal(CheckInTestData.PRODUCER_USER_NAME, result.Output!.Refusal!.ValidatedBy!.Value.Value);
        Assert.NotNull(result.Output.Refusal.CheckedInAt);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
    }

    [Fact]
    public async Task Given_ConditionalUpdateAffectsNoRows_When_CheckingIn_Should_ReturnAlreadyUsedAndRollback()
    {
        // Arrange (RN12: a outra leitura ganhou a baixa condicional)
        _repository.MarkAsUsedAsync(CheckInTestData.TICKET_ID, Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(ALREADY_USED, Code(result));
        Assert.Equal(CheckInTestData.PRODUCER_USER_NAME, result.Output!.Refusal!.ValidatedBy!.Value.Value);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());

        // A única confirmação é a da recusa, em transação própria (REQ18 v2); a entrada nunca é confirmada.
        await _repository.Received(1).InsertRefusalAsync(Arg.Any<TicketCheckInRefusalModel>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("DRAFT", "2026-12-20T20:59:59.999999Z", NOT_PUBLISHED)]
    [InlineData("PUBLISHED", "2026-12-20T20:59:59.999999Z", NOT_STARTED)]
    [InlineData("PUBLISHED", "2026-12-21T06:00:00.000000Z", ENDED)]
    public async Task Given_EventOutOfCheckInRules_When_CheckingIn_Should_ReturnTheDomainRefusalAndRollback(string status, string now, string expected)
    {
        // Arrange
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Event(status: status));
        _clock = new FakeTimeProvider(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(expected, Code(result));
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_CancellationRequested_When_CheckingIn_Should_ReturnCanceledNotification()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await ExecuteAsync(cancellationToken: cancellation.Token);

        // Assert
        Assert.Equal(CANCELED, Code(result));
    }

    [Fact]
    public async Task Given_RepositoryFailureOnInsert_When_CheckingIn_Should_RollbackAndRethrow()
    {
        // Arrange (a baixa USED não pode sobreviver sem o snapshot)
        _repository.InsertAsync(Arg.Any<TicketCheckInModel>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("banco fora"));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsync());
        await _unitOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ValidCheckIn_When_Logging_Should_NotWriteIpOrUserAgent()
    {
        // Act
        await ExecuteAsync();

        // Assert (LGPD: IP e user-agent do operador não vão para o log)
        var messages = _logger.Logs.Select(log => log.Message).ToList();

        Assert.DoesNotContain(messages, message => message.Contains(CheckInTestData.IP));
        Assert.DoesNotContain(messages, message => message.Contains("SM-S918B"));
    }
}
