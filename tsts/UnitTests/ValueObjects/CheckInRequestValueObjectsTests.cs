using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>
/// Dados da requisição e contagens da portaria (REQ18, RN11): user-agent e IP são best-effort (vazio ou inválido vira inválido, sem lançar),
/// o user-agent longo é cortado no limite, a contagem não é negativa, e o agregado <c>CheckInDeviceValueObject</c> é sempre válido.
/// </summary>
public sealed class CheckInRequestValueObjectsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyUserAgent_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(UserAgentValueObject.Build(value).IsValid);

    [Fact]
    public void Given_UserAgentLongerThanMaxLength_When_Building_Should_TruncateToMaxLength()
    {
        // Arrange
        var value = new string('U', UserAgentValueObject.MAX_LENGTH + 40);

        // Act
        var valueObject = UserAgentValueObject.Build(value);

        // Assert (trunca em vez de recusar: o aparelho nunca trava a entrada)
        Assert.True(valueObject.IsValid);
        Assert.Equal(UserAgentValueObject.MAX_LENGTH, valueObject.Value.Length);
    }

    [Fact]
    public void Given_UserAgentWithSurroundingSpaces_When_Building_Should_TrimValue()
        => Assert.Equal("Mozilla/5.0", UserAgentValueObject.Build("  Mozilla/5.0  ").Value);

    [Theory]
    [InlineData("203.0.113.10")]
    [InlineData("2001:db8::1")]
    public void Given_ValidIpAddress_When_Building_Should_BeValid(string value)
        => Assert.Equal(value, IpAddressValueObject.Build(value).Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é ip")]
    [InlineData("999.999.999.999")]
    public void Given_InvalidIpAddress_When_Building_Should_BeInvalidWithoutThrowing(string? value)
        => Assert.False(IpAddressValueObject.Build(value).IsValid);

    [Fact]
    public void Given_IpAddressLongerThanMaxLength_When_Building_Should_BeInvalid()
        => Assert.False(IpAddressValueObject.Build(new string('1', IpAddressValueObject.MAX_LENGTH + 1)).IsValid);

    [Theory]
    [InlineData(0)]
    [InlineData(318)]
    public void Given_NonNegativeCount_When_Building_Should_BeValid(int count)
        => Assert.Equal(count, CheckInCountValueObject.Build(count).Value);

    [Theory]
    [InlineData(-1)]
    public void Given_NegativeCount_When_Building_Should_BeInvalid(int count)
        => Assert.False(CheckInCountValueObject.Build(count).IsValid);

    [Fact]
    public void Given_NullCount_When_Building_Should_BeInvalid()
        => Assert.False(CheckInCountValueObject.Build(null).IsValid);

    [Fact]
    public void Given_DeviceWithEveryFieldInvalid_When_Building_Should_StillBeValidAndKeepFieldsNull()
    {
        // Arrange
        var longText = new string('x', 200);

        // Act
        var device = CheckInDeviceValueObject.Build(
            browserName: longText,
            browserVersion: null,
            operatingSystem: "",
            operatingSystemVersion: longText,
            deviceBrand: null,
            deviceModel: longText,
            ipAddress: "não é ip",
            userAgent: null);

        // Assert (RN11: best-effort, o agregado nunca recusa; cada campo inválido fica inválido e vira nulo no snapshot)
        Assert.True(device.IsValid);
        Assert.True(device.MethodResult.IsSuccess);
        Assert.False(device.BrowserName.IsValid);
        Assert.False(device.IpAddress.IsValid);
        Assert.False(device.UserAgent.IsValid);
    }

    [Fact]
    public void Given_DeviceWithAllFieldsValid_When_Building_Should_ExposeEachField()
    {
        // Act
        var device = CheckInDeviceValueObject.Build("Chrome", "131.0", "Android", "14", "Samsung", "SM-S918B", "203.0.113.10", "Mozilla/5.0");

        // Assert
        Assert.Equal("Chrome", device.BrowserName.Value);
        Assert.Equal("SM-S918B", device.DeviceModel.Value);
        Assert.Equal("203.0.113.10", device.IpAddress.Value);
        Assert.Equal("Mozilla/5.0", device.UserAgent.Value);
    }
}
