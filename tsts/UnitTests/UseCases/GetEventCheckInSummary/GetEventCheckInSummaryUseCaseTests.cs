using Application.UseCases.GetEventCheckInSummary;
using Application.UseCases.GetEventCheckInSummary.Inputs;
using Domain.CrossCutting.MethodResultContext;
using Infra.PostgreSql.Repositories.Orders.Interfaces;
using Infra.PostgreSql.Repositories.Orders.Models;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UnitTests.Support;

namespace UnitTests.UseCases.GetEventCheckInSummary;

/// <summary>
/// Resumo da portaria (REQ18): emitidos e entradas do evento da produtora do token, 404 idêntico para evento inexistente e de outra
/// produtora, e 499 quando a consulta é cancelada. Só leitura.
/// </summary>
public sealed class GetEventCheckInSummaryUseCaseTests
{
    private const string NOT_FOUND = "EVENT_NOT_FOUND";
    private const string CANCELED = "GET_EVENT_CHECK_IN_SUMMARY_CANCELED";

    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly ITicketCheckInRepository _repository = Substitute.For<ITicketCheckInRepository>();
    private readonly CapturingLogger<GetEventCheckInSummaryUseCase> _logger = new();

    public GetEventCheckInSummaryUseCaseTests()
    {
        _producerRepository.GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(CheckInTestData.PRODUCER_ID);
        _repository.GetSummaryAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>())
            .Returns(new TicketCheckInSummaryModel(IssuedQuantity: 1200, AdmittedQuantity: 318));
    }

    private GetEventCheckInSummaryUseCase UseCase()
        => new(_producerRepository, _repository, _logger);

    private Task<MethodResult<Application.UseCases.GetEventCheckInSummary.Outputs.EventCheckInSummaryOutput>> ExecuteAsync(CancellationToken cancellationToken = default)
        => UseCase().ExecuteAsync(
            GetEventCheckInSummaryUseCaseInput.Create(ProducerSessionTestData.PRODUCER_SLUG, CheckInTestData.EVENT_ID.ToString()),
            ProducerSessionTestData.BuildAuditableInfo(),
            cancellationToken);

    [Fact]
    public async Task Given_EventOfTheProducer_When_GettingSummary_Should_ReturnIssuedAndAdmittedQuantities()
    {
        // Act
        var result = await ExecuteAsync();

        // Assert (issuedQuantity = vendidos; admittedQuantity = entradas registradas)
        Assert.True(result.IsSuccess);
        Assert.Equal(1200, result.Output!.IssuedQuantity.Value);
        Assert.Equal(318, result.Output.AdmittedQuantity.Value);
    }

    [Fact]
    public async Task Given_ProducerOfTokenUnknown_When_GettingSummary_Should_ReturnEventNotFound()
    {
        // Arrange
        _producerRepository.GetIdBySlugForReadAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Guid?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(NOT_FOUND, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_EventOfAnotherProducer_When_GettingSummary_Should_ReturnTheSameEventNotFound()
    {
        // Arrange (a consulta filtra por produtora: sem linha, como inexistente)
        _repository.GetSummaryAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).Returns((TicketCheckInSummaryModel?)null);

        // Act
        var result = await ExecuteAsync();

        // Assert
        Assert.Equal(NOT_FOUND, Assert.Single(result.Notifications).Code);
    }

    [Fact]
    public async Task Given_CancellationRequested_When_GettingSummary_Should_ReturnCanceledNotification()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        _repository.GetSummaryAsync(CheckInTestData.PRODUCER_ID, CheckInTestData.EVENT_ID, Arg.Any<CancellationToken>()).ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await ExecuteAsync(cancellation.Token);

        // Assert
        Assert.Equal(CANCELED, Assert.Single(result.Notifications).Code);
    }
}
