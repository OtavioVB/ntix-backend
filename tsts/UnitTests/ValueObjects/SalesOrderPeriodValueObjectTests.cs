using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Período das vendas do produtor (REQ17, RN8): dias inclusivos em yyyy-MM-dd, convertidos do fuso de Brasília para UTC.</summary>
public sealed class SalesOrderPeriodValueObjectTests
{
    [Fact]
    public void Given_NoDates_When_Building_Should_NotFilter()
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build(null, null);

        // Assert
        Assert.True(period.IsValid);
        Assert.Null(period.StartsAtUtc);
        Assert.Null(period.EndsBeforeUtc);
    }

    [Fact]
    public void Given_InclusiveDays_When_Building_Should_ConvertFromBrasiliaToUtc()
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build("2026-11-01", "2026-11-03");

        // Assert: Brasília é UTC-3 sem horário de verão. O fim é o início do dia seguinte, em UTC (intervalo semiaberto).
        Assert.True(period.IsValid);
        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), period.StartsAtUtc);
        Assert.Equal(new DateTime(2026, 11, 4, 3, 0, 0, DateTimeKind.Utc), period.EndsBeforeUtc);
    }

    [Fact]
    public void Given_OnlyStart_When_Building_Should_NotLimitTheEnd()
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build("2026-11-01", null);

        // Assert
        Assert.True(period.IsValid);
        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), period.StartsAtUtc);
        Assert.Null(period.EndsBeforeUtc);
    }

    [Fact]
    public void Given_SameDayOnBothEnds_When_Building_Should_CoverOneFullDay()
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build("2026-11-01", "2026-11-01");

        // Assert
        Assert.True(period.IsValid);
        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), period.StartsAtUtc);
        Assert.Equal(new DateTime(2026, 11, 2, 3, 0, 0, DateTimeKind.Utc), period.EndsBeforeUtc);
    }

    [Fact]
    public void Given_StartAfterEnd_When_Building_Should_RefuseWithPeriodCode()
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build("2026-12-31", "2026-01-01");

        // Assert
        Assert.False(period.IsValid);
        Assert.Equal(SalesOrderPeriodValueObject.SALES_ORDER_PERIOD_INVALID_NOTIFICATION_CODE, Assert.Single(period.MethodResult.Notifications).Code);
    }

    [Theory]
    [InlineData("31/12/2026")]
    [InlineData("2026-02-30")]
    [InlineData("2026-13-01")]
    [InlineData("ontem")]
    public void Given_DateNotInTheFormat_When_Building_Should_Refuse(string date)
    {
        // Act
        var period = SalesOrderPeriodValueObject.Build(date, "2026-12-31");

        // Assert
        Assert.False(period.IsValid);
        Assert.Equal(SalesOrderPeriodValueObject.SALES_ORDER_PERIOD_INVALID_NOTIFICATION_CODE, Assert.Single(period.MethodResult.Notifications).Code);
    }

    [Fact]
    public void Given_InvalidPeriod_When_ReadingTheStart_Should_Throw()
    {
        // Arrange
        var period = SalesOrderPeriodValueObject.Build("31/12/2026", null);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => period.StartsAtUtc);
    }
}
