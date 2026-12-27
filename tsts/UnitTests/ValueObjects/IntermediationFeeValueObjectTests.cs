using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

public sealed class IntermediationFeeValueObjectTests
{
    private const string INVALID_FEE_CODE = "INTERMEDIATION_FEE_INVALID";

    [Fact]
    public void Given_DefaultPercentage_When_Building_Should_AcceptSix()
    {
        // Arrange
        decimal percentage = 6m;

        // Act
        var valueObject = IntermediationFeeValueObject.Build(percentage);

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal(6m, valueObject.Value);
    }

    [Fact]
    public void Given_OneHundredPercent_When_Building_Should_AcceptTheUpperLimit()
    {
        // Act
        var valueObject = IntermediationFeeValueObject.Build(100m);

        // Assert
        Assert.True(valueObject.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-6)]
    [InlineData(101)]
    public void Given_PercentageOutOfRange_When_Building_Should_ReturnInvalidFeeNotification(double percentage)
    {
        // Arrange
        var value = (decimal)percentage;

        // Act
        var valueObject = IntermediationFeeValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == INVALID_FEE_CODE);
    }

    [Fact]
    public void Given_MissingPercentage_When_Building_Should_ReturnInvalidFeeNotification()
    {
        // Act
        var valueObject = IntermediationFeeValueObject.Build(null);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == INVALID_FEE_CODE);
    }
}
