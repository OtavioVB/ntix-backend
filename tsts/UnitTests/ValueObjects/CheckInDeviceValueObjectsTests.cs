using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>
/// Dados do aparelho do check-in (REQ18, RN11): cada VO é best-effort. Vazio, só espaços ou longo demais vira inválido sem lançar exceção;
/// valor válido é aparado. O check-in segue sem o dado (o nulo é decidido no <c>CheckInDeviceValueObject</c>, fora deste teste).
/// </summary>
public sealed class CheckInDeviceValueObjectsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyBrowserName_When_Building_Should_BeInvalidWithoutThrowing(string? value)
    {
        // Act
        var valueObject = BrowserNameValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.False(valueObject.MethodResult.IsSuccess);
    }

    [Fact]
    public void Given_BrowserNameAtMaxLength_When_Building_Should_BeValid()
    {
        // Arrange
        var value = new string('C', BrowserNameValueObject.MAX_LENGTH);

        // Act
        var valueObject = BrowserNameValueObject.Build(value);

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal(value, valueObject.Value);
    }

    [Fact]
    public void Given_BrowserNameOneAboveMaxLength_When_Building_Should_BeInvalid()
    {
        // Arrange
        var value = new string('C', BrowserNameValueObject.MAX_LENGTH + 1);

        // Act
        var valueObject = BrowserNameValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
    }

    [Fact]
    public void Given_BrowserNameWithSurroundingSpaces_When_Building_Should_TrimValue()
    {
        // Act
        var valueObject = BrowserNameValueObject.Build("  Chrome  ");

        // Assert
        Assert.Equal("Chrome", valueObject.Value);
    }

    [Fact]
    public void Given_InvalidBrowserName_When_ReadingValue_Should_Throw()
    {
        // Arrange
        var valueObject = BrowserNameValueObject.Build(null);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => valueObject.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyBrowserVersion_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(BrowserVersionValueObject.Build(value).IsValid);

    [Fact]
    public void Given_BrowserVersionAtMaxLength_When_Building_Should_BeValid()
        => Assert.True(BrowserVersionValueObject.Build(new string('1', BrowserVersionValueObject.MAX_LENGTH)).IsValid);

    [Fact]
    public void Given_BrowserVersionOneAboveMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(BrowserVersionValueObject.Build(new string('1', BrowserVersionValueObject.MAX_LENGTH + 1)).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyOperatingSystem_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(OperatingSystemValueObject.Build(value).IsValid);

    [Fact]
    public void Given_OperatingSystemAtMaxLength_When_Building_Should_BeValid()
        => Assert.True(OperatingSystemValueObject.Build(new string('A', OperatingSystemValueObject.MAX_LENGTH)).IsValid);

    [Fact]
    public void Given_OperatingSystemOneAboveMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(OperatingSystemValueObject.Build(new string('A', OperatingSystemValueObject.MAX_LENGTH + 1)).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyOperatingSystemVersion_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(OperatingSystemVersionValueObject.Build(value).IsValid);

    [Fact]
    public void Given_OperatingSystemVersionOneAboveMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(OperatingSystemVersionValueObject.Build(new string('1', OperatingSystemVersionValueObject.MAX_LENGTH + 1)).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyDeviceBrand_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(DeviceBrandValueObject.Build(value).IsValid);

    [Fact]
    public void Given_DeviceBrandAtMaxLength_When_Building_Should_BeValid()
        => Assert.True(DeviceBrandValueObject.Build(new string('S', DeviceBrandValueObject.MAX_LENGTH)).IsValid);

    [Fact]
    public void Given_DeviceBrandOneAboveMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(DeviceBrandValueObject.Build(new string('S', DeviceBrandValueObject.MAX_LENGTH + 1)).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyDeviceModel_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(DeviceModelValueObject.Build(value).IsValid);

    [Fact]
    public void Given_DeviceModelOneAboveMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(DeviceModelValueObject.Build(new string('M', DeviceModelValueObject.MAX_LENGTH + 1)).IsValid);

    [Fact]
    public void Given_DeviceModelWithSurroundingSpaces_When_Building_Should_TrimValue()
        => Assert.Equal("SM-S918B", DeviceModelValueObject.Build(" SM-S918B ").Value);
}
