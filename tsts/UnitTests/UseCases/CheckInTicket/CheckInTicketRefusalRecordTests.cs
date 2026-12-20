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
/// Recusas do check-in gravadas em <c>orders.ticket_check_in_refusal</c> (REQ18 v2): gravadas depois do rollback e em transação própria;
/// nunca para EXECUTOR_OUTSIDE_PRODUCER, slug inexistente, cancelamento e erro 500; falha no insert não muda a resposta; o código bruto
/// recusado nunca é gravado.
/// TODO(confirmar com dotnet-developer): <c>ITicketCheckInRepository.InsertRefusalAsync(TicketCheckInRefusalModel, CancellationToken)</c> e as
/// propriedades <c>RefusalCode</c>, <c>TicketId</c>, <c>EventId</c>, <c>TicketCode</c>, <c>CustomerId</c> do modelo. Os nomes são os esperados
/// pelo contrato v2 e ainda não existem em <c>src/</c>.
/// </summary>
public sealed class CheckInTicketRefusalRecordTests
{
    private const string EVENT_NOT_FOUND = "EVENT_NOT_FOUND";
    private const string TICKET_NOT_FOUND = "TICKET_NOT_FOUND";
    private const string FROM_OTHER_EVENT = "TICKET_FROM_OTHER_EVENT";
    private const string ALREADY_USED = "TICKET_ALREADY_USED";
    private const string NOT_PUBLISHED = "EVENT_NOT_PUBLISHED";
    private const string NOT_STARTED = "EVENT_NOT_STARTED";
    private const string ENDED = "EVENT_ENDED";
    private const string TICKET_CODE_INVALID = "TICKET_CODE_INVALID";
    private const string CANCELED = "CHECK_IN_TICKET_CANCELED";
    private const string RAW_CODE = "<script>alert(1)</script>";

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly IProducerUserRepository _producerUserRepository = Substitute.For<IProducerUserRepository>();
    private readonly IEventRepository _eventRepository = Substitute.For<IEventRepository>();
    private readonly ITicketCheckInRepository _repository = Substitute.For<ITicketCheckInRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CapturingLogger<CheckInTicketUseCase> _logger = new();
    private FakeTimeProvider _clock = new(new DateTimeOffset(CheckInTestData.STARTS_AT.AddHours(1)));

    private readonly AuditableInfoValueObject _auditableInfo = AuditableInfoValueObject.Build(
        ProducerSessionTestData.CORRELATION_ID, "ntix-web", CheckInTestData.PRODUCER_USER_ID.ToString(), ProducerSessionTestData.REQUESTED_AT);

    public CheckInTicketRefusalRecordTests()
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

    [Fact]
    public async Task Given_TicketNotOfProducer_When_CheckingIn_Should_RecordRefusalAfterRollbackInItsOwnTransaction()
    {
        // Arrange
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns((TicketForCheckInModel?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert (a recusa é desfeita a transação e gravada depois, em transação própria)
        Assert.Equal(TICKET_NOT_FOUND, result.Notifications.Single().Code);
        await _repository.Received(1).InsertRefusalAsync(
            Arg.Is<TicketCheckInRefusalModel>(refusal =>
                refusal.RefusalCode == TICKET_NOT_FOUND
                && refusal.TicketId == null
                && refusal.EventId == CheckInTestData.EVENT_ID),
            Arg.Any<CancellationToken>());

        // A sequência é inteira: abre a transação do check-in, desfaz, e abre a transação da recusa, grava e confirma.
        Received.InOrder(() =>
        {
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _unitOfWork.RollbackAsync(Arg.Any<CancellationToken>());
            _unitOfWork.BeginTransactionAsync(Arg.Any<CancellationToken>());
            _repository.InsertRefusalAsync(Arg.Any<TicketCheckInRefusalModel>(), Arg.Any<CancellationToken>());
            _unitOfWork.CommitAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Given_TicketNotOfProducer_When_CheckingIn_Should_NotMarkUsedNorInsertCheckIn()
    {
        // Arrange
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns((TicketForCheckInModel?)null);

        // Act
        await ExecuteAsync();

        // Assert (a recusa grava só a refusal, em transação própria; nunca baixa nem snapshot de entrada)
        await _repository.DidNotReceiveWithAnyArgs().MarkAsUsedAsync(default);
        await _repository.DidNotReceiveWithAnyArgs().InsertAsync(default!);
        await _repository.Received(1).InsertRefusalAsync(Arg.Any<TicketCheckInRefusalModel>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("DRAFT", "2026-12-20T20:59:59.999999Z", NOT_PUBLISHED)]
    [InlineData("PUBLISHED", "2026-12-20T20:59:59.999999Z", NOT_STARTED)]
    [InlineData("PUBLISHED", "2026-12-21T06:00:00.000000Z", ENDED)]
    public async Task Given_EventOutOfCheckInRules_When_CheckingIn_Should_RecordRefusalWithTicketAndCustomer(string status, string now, string expected)
    {
        // Arrange
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Event(status: status));
        _clock = new FakeTimeProvider(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));

        // Act
        await ExecuteAsync();

        // Assert
        await _repository.Received(1).InsertRefusalAsync(
            Arg.Is<TicketCheckInRefusalModel>(refusal =>
                refusal.RefusalCode == expected
                && refusal.TicketId == CheckInTestData.TICKET_ID
                && refusal.EventId == CheckInTestData.EVENT_ID
                && refusal.CustomerId == CheckInTestData.CUSTOMER_ID
                && refusal.TicketCode == CheckInTestData.TICKET_CODE),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_TicketFromOtherEvent_When_CheckingIn_Should_RecordRefusalWithTicketAndEvent()
    {
        // Arrange
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.Ticket(eventId: Guid.NewGuid(), eventTitle: CheckInTestData.OTHER_EVENT_TITLE));

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(FROM_OTHER_EVENT, result.Notifications.Single().Code);
        await _repository.Received(1).InsertRefusalAsync(
            Arg.Is<TicketCheckInRefusalModel>(refusal => refusal.RefusalCode == FROM_OTHER_EVENT && refusal.TicketId == CheckInTestData.TICKET_ID),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_UsedTicket_When_CheckingIn_Should_RecordAlreadyUsedRefusalAfterRollback()
    {
        // Arrange
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.Ticket(status: "USED"));

        // Act
        await ExecuteAsync();

        // Assert
        Received.InOrder(() =>
        {
            _unitOfWork.RollbackAsync(Arg.Any<CancellationToken>());
            _repository.InsertRefusalAsync(
                Arg.Is<TicketCheckInRefusalModel>(refusal => refusal.RefusalCode == ALREADY_USED && refusal.TicketId == CheckInTestData.TICKET_ID),
                Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Given_InvalidTicketCode_When_CheckingIn_Should_RecordRefusalWithNullTicketCodeAndNotStoreRawValue()
    {
        // Arrange (o código bruto é texto de quem chama: nunca vai para o banco)
        var input = CheckInTestData.Input(ticketCode: RAW_CODE);

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.Equal(TICKET_CODE_INVALID, result.Notifications.Single().Code);
        await _repository.Received(1).InsertRefusalAsync(
            Arg.Is<TicketCheckInRefusalModel>(refusal => refusal.RefusalCode == TICKET_CODE_INVALID && refusal.TicketCode == null && refusal.TicketId == null),
            Arg.Any<CancellationToken>());
        await _repository.DidNotReceiveWithAnyArgs().GetTicketForCheckInAsync(default, default!, default);
    }

    [Fact]
    public async Task Given_InvalidTicketCode_When_CheckingIn_Should_NotLogTheRawValue()
    {
        // Act
        await ExecuteAsync(CheckInTestData.Input(ticketCode: RAW_CODE));

        // Assert
        Assert.DoesNotContain(_logger.Logs, log => log.Message.Contains("<script>"));
    }

    [Fact]
    public async Task Given_ExecutorOfAnotherProducer_When_CheckingIn_Should_NotRecordRefusal()
    {
        // Arrange (EXECUTOR_OUTSIDE_PRODUCER responde como evento inexistente, mas não é gravado)
        _producerUserRepository.GetByIdAsync(CheckInTestData.PRODUCER_USER_ID, Arg.Any<CancellationToken>())
            .Returns(CheckInTestData.ProducerUser() with { ProducerId = Guid.NewGuid() });

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, result.Notifications.Single().Code);
        await _repository.DidNotReceiveWithAnyArgs().InsertRefusalAsync(default!);
    }

    [Fact]
    public async Task Given_UnknownProducerSlug_When_CheckingIn_Should_NotRecordRefusal()
    {
        // Arrange
        _producerRepository.GetIdBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(EVENT_NOT_FOUND, result.Notifications.Single().Code);
        await _repository.DidNotReceiveWithAnyArgs().InsertRefusalAsync(default!);
    }

    [Fact]
    public async Task Given_EventMissingForResolvedProducerAndOwner_When_CheckingIn_Should_RecordRefusalWithoutEventId()
    {
        // Arrange (EVENT_NOT_FOUND é gravado só com produtora resolvida e dono confirmado; sem evento, id_event fica nulo)
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns((EventModel?)null);

        // Act
        await ExecuteAsync();

        // Assert
        await _repository.Received(1).InsertRefusalAsync(
            Arg.Is<TicketCheckInRefusalModel>(refusal =>
                refusal.RefusalCode == EVENT_NOT_FOUND
                && refusal.EventId == null
                && refusal.TicketId == null
                && refusal.ProducerId == CheckInTestData.PRODUCER_ID),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_CancellationRequested_When_CheckingIn_Should_NotRecordRefusal()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await ExecuteAsync(cancellationToken: cancellation.Token);

        // Assert (cancelamento não é recusa de regra)
        Assert.Equal(CANCELED, result.Notifications.Single().Code);
        await _repository.DidNotReceiveWithAnyArgs().InsertRefusalAsync(default!);
    }

    [Fact]
    public async Task Given_RepositoryFailure_When_CheckingIn_Should_NotRecordRefusalAndRethrow()
    {
        // Arrange (erro 500 não é recusa)
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("banco fora"));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteAsync());
        await _repository.DidNotReceiveWithAnyArgs().InsertRefusalAsync(default!);
    }

    [Fact]
    public async Task Given_RefusalInsertFails_When_CheckingIn_Should_StillReturnTheRefusal()
    {
        // Arrange (a recusa é devolvida mesmo se a gravação dela falhar)
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns((TicketForCheckInModel?)null);
        _repository.InsertRefusalAsync(Arg.Any<TicketCheckInRefusalModel>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("banco fora"));

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(TICKET_NOT_FOUND, result.Notifications.Single().Code);
    }
}
