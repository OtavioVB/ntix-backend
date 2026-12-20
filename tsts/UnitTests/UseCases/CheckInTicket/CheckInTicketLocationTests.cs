using Application.UseCases.CheckInTicket;
using Application.UseCases.CheckInTicket.Inputs;
using Application.UseCases.CheckInTicket.Outputs;
using Domain.CrossCutting.MethodResultContext;
using Domain.ValueObjects;
using Infra.PostgreSql.Base.UnitOfWork.Interfaces;
using Infra.PostgreSql.Repositories.Events.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using NSubstitute;
using UnitTests.Support;

namespace UnitTests.UseCases.CheckInTicket;

/// <summary>
/// Localização de quem faz o check-in (REQ18 v2, RN13): é capturada e gravada no snapshot, mas nunca trava a entrada. Ausente ou inválida
/// não gera notificação nem recusa; as coordenadas não vão para o log (dado pessoal).
/// TODO(confirmar com dotnet-developer): nomes das colunas do snapshot <c>Latitude</c>, <c>Longitude</c>, <c>AccuracyMeters</c> em
/// <c>TicketCheckInModel</c>, esperados pelo contrato v2.
/// </summary>
public sealed class CheckInTicketLocationTests
{
    private const string COORDINATE_LOG_FRAGMENT = "-8.05428";
    private const string LONGITUDE_LOG_FRAGMENT = "-34.8813";

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly IProducerUserRepository _producerUserRepository = Substitute.For<IProducerUserRepository>();
    private readonly IEventRepository _eventRepository = Substitute.For<IEventRepository>();
    private readonly ITicketCheckInRepository _repository = Substitute.For<ITicketCheckInRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly CapturingLogger<CheckInTicketUseCase> _logger = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(CheckInTestData.STARTS_AT.AddHours(1)));

    private readonly AuditableInfoValueObject _auditableInfo = AuditableInfoValueObject.Build(
        ProducerSessionTestData.CORRELATION_ID, "ntix-web", CheckInTestData.PRODUCER_USER_ID.ToString(), ProducerSessionTestData.REQUESTED_AT);

    public CheckInTicketLocationTests()
    {
        _producerRepository.GetIdBySlugAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(CheckInTestData.PRODUCER_ID);
        _eventRepository.GetByIdAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Event());
        _producerUserRepository.GetByIdAsync(CheckInTestData.PRODUCER_USER_ID, Arg.Any<CancellationToken>()).Returns(CheckInTestData.ProducerUser());
        _repository.GetTicketForCheckInAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.TICKET_CODE, Arg.Any<CancellationToken>()).Returns(CheckInTestData.Ticket());
        _repository.MarkAsUsedAsync(CheckInTestData.TICKET_ID, Arg.Any<CancellationToken>()).Returns(true);
    }

    private Task<MethodResult<CheckInTicketOutput>> ExecuteAsync(CheckInTicketUseCaseInput input)
        => new CheckInTicketUseCase(_producerRepository, _producerUserRepository, _eventRepository, _repository, _unitOfWork, _clock, _logger)
            .ExecuteAsync(input, _auditableInfo);

    [Fact]
    public async Task Given_ValidLocation_When_CheckingIn_Should_SnapshotCoordinatesRoundedToFiveDecimals()
    {
        // Arrange
        var input = CheckInTestData.Input(location: OperatorLocationValueObject.Build(-8.0542812345, -34.8813, 12.5));

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot =>
                snapshot.Latitude == -8.05428m
                && snapshot.Longitude == -34.8813m
                && snapshot.AccuracyMeters == 12.5m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_NoLocation_When_CheckingIn_Should_SucceedWithNullLocationAndNoNotification()
    {
        // Arrange (RN13: a localização é opcional e não trava a entrada)
        var input = CheckInTestData.Input(location: null);

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Notifications);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().RollbackAsync(Arg.Any<CancellationToken>());
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot => snapshot.Latitude == null && snapshot.Longitude == null && snapshot.AccuracyMeters == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_InvalidLatitude_When_CheckingIn_Should_SucceedWithWholeLocationNull()
    {
        // Arrange (coordenada inválida zera a localização inteira, a entrada segue)
        var input = CheckInTestData.Input(location: OperatorLocationValueObject.Build(91, -34.8813, 12.5));

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Notifications);
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot => snapshot.Latitude == null && snapshot.Longitude == null && snapshot.AccuracyMeters == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_InvalidAccuracy_When_CheckingIn_Should_KeepCoordinatesAndNullAccuracy()
    {
        // Arrange
        var input = CheckInTestData.Input(location: OperatorLocationValueObject.Build(-8.0542, -34.8813, 100000.5));

        // Act
        var result = await ExecuteAsync(input);

        // Assert
        Assert.True(result.IsSuccess);
        await _repository.Received(1).InsertAsync(
            Arg.Is<TicketCheckInModel>(snapshot => snapshot.Latitude == -8.0542m && snapshot.Longitude == -34.8813m && snapshot.AccuracyMeters == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Given_ValidLocation_When_Logging_Should_NotWriteCoordinates()
    {
        // Arrange (coordenada é dado pessoal: o log registra o evento, não o ponto)
        var input = CheckInTestData.Input(location: OperatorLocationValueObject.Build(-8.0542812345, -34.8813, 12.5));

        // Act
        await ExecuteAsync(input);

        // Assert
        var messages = _logger.Logs.Select(log => log.Message).ToList();

        Assert.DoesNotContain(messages, message => message.Contains(COORDINATE_LOG_FRAGMENT));
        Assert.DoesNotContain(messages, message => message.Contains(LONGITUDE_LOG_FRAGMENT));
    }
}
