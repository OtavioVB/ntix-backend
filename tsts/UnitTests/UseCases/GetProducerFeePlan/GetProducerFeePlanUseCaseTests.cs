using Application.UseCases.GetProducerFeePlan;
using Application.UseCases.GetProducerFeePlan.Inputs;
using Domain.ValueObjects;
using Infra.PostgreSql.Repositories.Producers.Interfaces;
using Infra.PostgreSql.Repositories.Producers.Models;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using UnitTests.Support;

namespace UnitTests.UseCases.GetProducerFeePlan;

public sealed class GetProducerFeePlanUseCaseTests
{
    private const string CORRELATION_ID = "b7e2f0d4-8c3a-4f5e-a1b2-c3d4e5f6a7b8";
    private const string ORIGIN_SERVICE = "ntix-web";
    private const string REQUESTED_AT = "2026-10-10T03:07:15.123Z";

    private const string NOT_FOUND_CODE = "FEE_PLAN_NOT_FOUND";
    private const string CANCELED_CODE = "GET_PRODUCER_FEE_PLAN_CANCELED";
    private const string PRODUCER_ID_INVALID_CODE = "PRODUCER_ID_INVALID";

    private static readonly DateTimeOffset NOW = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _producerId = Guid.NewGuid();
    private readonly IProducerRepository _producerRepository = Substitute.For<IProducerRepository>();
    private readonly CapturingLogger<GetProducerFeePlanUseCase> _logger = new();
    private readonly GetProducerFeePlanUseCase _useCase;

    public GetProducerFeePlanUseCaseTests()
    {
        _useCase = new GetProducerFeePlanUseCase(
            producerRepository: _producerRepository,
            timeProvider: new FakeTimeProvider(NOW),
            logger: _logger);
    }

    private static AuditableInfoValueObject BuildAuditableInfo()
        => AuditableInfoValueObject.Build(CORRELATION_ID, ORIGIN_SERVICE, null, REQUESTED_AT);

    private GetProducerFeePlanUseCaseInput BuildInput()
        => GetProducerFeePlanUseCaseInput.Create(_producerId.ToString());

    private FeePlanModel BuildCurrentPlan()
        => new(
            Id: Guid.NewGuid(),
            ProducerId: _producerId,
            StartsAt: NOW.AddDays(-10).UtcDateTime,
            EndsAt: NOW.AddDays(355).UtcDateTime,
            Percentage: 6m,
            CreatedAt: NOW.AddDays(-10).UtcDateTime,
            CreatedCorrelationId: Guid.Parse(CORRELATION_ID));

    private void GivenCurrentPlan(FeePlanModel plan)
        => _producerRepository
            .GetCurrentFeePlanAsync(_producerId, NOW.UtcDateTime, Arg.Any<CancellationToken>())
            .Returns(plan);

    [Fact]
    public async Task Given_CurrentPlan_When_Executing_Should_ReturnPlanWithStatusCurrent()
    {
        // Arrange
        var plan = BuildCurrentPlan();
        GivenCurrentPlan(plan);

        // Act
        var result = await _useCase.ExecuteAsync(BuildInput(), BuildAuditableInfo());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(plan.Id, result.Output!.Id.Value);
        Assert.Equal("CURRENT", result.Output.Status.Value);
        Assert.Equal(plan.StartsAt, result.Output.StartsAt.Value);
        Assert.Equal(plan.EndsAt, result.Output.EndsAt.Value);
    }

    [Fact]
    public async Task Given_CurrentPlan_When_Executing_Should_ReturnOneYearOfTotalDaysAndTheDaysLeft()
    {
        // Arrange
        GivenCurrentPlan(BuildCurrentPlan());

        // Act
        var result = await _useCase.ExecuteAsync(BuildInput(), BuildAuditableInfo());

        // Assert
        Assert.Equal(365, result.Output!.TotalDays.Value);
        Assert.Equal(355, result.Output.DaysLeft.Value);
    }

    [Fact]
    public async Task Given_CurrentPlan_When_Executing_Should_ReturnSingleUncappedPercentageTierOfSix()
    {
        // Arrange
        GivenCurrentPlan(BuildCurrentPlan());

        // Act
        var result = await _useCase.ExecuteAsync(BuildInput(), BuildAuditableInfo());

        // Assert
        var tier = Assert.Single(result.Output!.Tiers);
        Assert.Null(tier.UpToCents);
        Assert.Equal("PERCENTAGE", tier.Type.Value);
        Assert.Equal(6m, tier.Value.Value);
    }

    [Fact]
    public async Task Given_NoCurrentPlan_When_Executing_Should_ReturnFeePlanNotFoundNotification()
    {
        // Arrange
        _producerRepository
            .GetCurrentFeePlanAsync(_producerId, NOW.UtcDateTime, Arg.Any<CancellationToken>())
            .Returns((FeePlanModel?)null);

        // Act
        var result = await _useCase.ExecuteAsync(BuildInput(), BuildAuditableInfo());

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Contains(result.Notifications, notification => notification.Code == NOT_FOUND_CODE);
    }

    [Fact]
    public async Task Given_RequestCanceled_When_Executing_Should_ReturnCanceledNotification()
    {
        // Arrange
        _producerRepository
            .GetCurrentFeePlanAsync(_producerId, NOW.UtcDateTime, Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        // Act
        var result = await _useCase.ExecuteAsync(BuildInput(), BuildAuditableInfo());

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Contains(result.Notifications, notification => notification.Code == CANCELED_CODE);
    }

    [Fact]
    public async Task Given_InvalidProducerIdInToken_When_Executing_Should_ReturnProducerIdInvalidNotificationWithoutQuerying()
    {
        // Arrange
        var input = GetProducerFeePlanUseCaseInput.Create("nao-e-um-identificador");

        // Act
        var result = await _useCase.ExecuteAsync(input, BuildAuditableInfo());

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Contains(result.Notifications, notification => notification.Code == PRODUCER_ID_INVALID_CODE);
        await _producerRepository.DidNotReceive().GetCurrentFeePlanAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }
}
