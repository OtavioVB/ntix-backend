using Domain.BoundedContexts.ProducerContext.Entities;
using Domain.ValueObjects;

namespace UnitTests.Producers;

public sealed class FeePlanTests
{
    private const string CORRELATION_ID = "b7e2f0d4-8c3a-4f5e-a1b2-c3d4e5f6a7b8";
    private const decimal DEFAULT_PERCENTAGE = 6m;
    private const int DEFAULT_VALIDITY_DAYS = 365;

    private static readonly DateTime NOW = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Given_NewProducer_When_CreatingDefaultPlan_Should_ApplySixPercentOnAllPurchases()
    {
        // Arrange
        var producerId = IdValueObject.Build(Guid.NewGuid().ToString());

        // Act
        var plan = FeePlan.CreateDefault(producerId, DateTimeValueObject.Build(NOW), IdValueObject.Build(CORRELATION_ID), DEFAULT_PERCENTAGE, DEFAULT_VALIDITY_DAYS);

        // Assert
        Assert.Equal(producerId.Value, plan.ProducerId.Value);
        Assert.Equal(6m, plan.Fee.Value);
    }

    [Fact]
    public void Given_NewProducer_When_CreatingDefaultPlan_Should_StartAtTheRegistrationInstant()
    {
        // Arrange & Act
        var plan = FeePlan.CreateDefault(IdValueObject.Build(Guid.NewGuid().ToString()), DateTimeValueObject.Build(NOW), IdValueObject.Build(CORRELATION_ID), DEFAULT_PERCENTAGE, DEFAULT_VALIDITY_DAYS);

        // Assert
        Assert.Equal(NOW, plan.Period.StartsAt);
    }

    [Fact]
    public void Given_NewProducer_When_CreatingDefaultPlan_Should_EndOneYearLater()
    {
        // Arrange & Act
        var plan = FeePlan.CreateDefault(IdValueObject.Build(Guid.NewGuid().ToString()), DateTimeValueObject.Build(NOW), IdValueObject.Build(CORRELATION_ID), DEFAULT_PERCENTAGE, DEFAULT_VALIDITY_DAYS);

        // Assert
        Assert.Equal(NOW.AddDays(365), plan.Period.EndsAt);
    }

    [Fact]
    public void Given_NewProducer_When_CreatingDefaultPlan_Should_KeepCreationAuditInfo()
    {
        // Arrange
        var correlationId = Guid.Parse(CORRELATION_ID);

        // Act
        var plan = FeePlan.CreateDefault(IdValueObject.Build(Guid.NewGuid().ToString()), DateTimeValueObject.Build(NOW), IdValueObject.Build(CORRELATION_ID), DEFAULT_PERCENTAGE, DEFAULT_VALIDITY_DAYS);

        // Assert
        Assert.Equal(NOW, plan.CreatedAt.Value);
        Assert.Equal(correlationId, plan.CreatedCorrelationId.Value);
    }

    [Fact]
    public void Given_PercentageOutOfRangeInConfiguration_When_CreatingDefaultPlan_Should_ThrowInvalidOperation()
    {
        // Act & Assert
        Assert.Throws<InvalidOperationException>(() =>
            FeePlan.CreateDefault(IdValueObject.Build(Guid.NewGuid().ToString()), DateTimeValueObject.Build(NOW), IdValueObject.Build(CORRELATION_ID), 0m, DEFAULT_VALIDITY_DAYS));
    }

    [Fact]
    public void Given_EndBeforeStart_When_BuildingPeriod_Should_ReturnInvalidPeriod()
    {
        // Act
        var period = FeePlanPeriodValueObject.Build(NOW, NOW.AddDays(-1));

        // Assert
        Assert.False(period.IsValid);
        Assert.Contains(period.MethodResult.Notifications, notification => notification.Code == "FEE_PLAN_PERIOD_INVALID");
    }
}
