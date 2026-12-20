using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>
/// Segurança dos dados do aparelho (REQ18 v2): o valor vem de quem chama a API, então é tratado como não confiável. Caractere de controle e
/// de formato Unicode (inclui o bidi U+202E) é recusado; os campos de texto aceitam só letras, dígitos, espaço e <c>.,_()+/:-</c>.
/// O user-agent recusa <c>&lt;&gt;"'`</c> e o IP recusa <c>%</c>. Recusado vira inválido e nulo no snapshot, sem lançar e sem travar a entrada.
/// </summary>
public sealed class CheckInDeviceSafetyValueObjectsTests
{
    private const string BIDI_OVERRIDE = "\u202E";
    private const string BELL = "\u0007";
    private const string ZERO_WIDTH_SPACE = "\u200B";

    [Theory]
    [InlineData("Chrome" + BELL)]
    [InlineData("Chr" + BELL + "ome")]
    [InlineData("Chrome" + BIDI_OVERRIDE)]
    [InlineData("Chr" + ZERO_WIDTH_SPACE + "ome")]
    [InlineData("Chr\nome")]
    public void Given_ControlOrFormatCharacter_When_BuildingBrowserName_Should_BeInvalid(string value)
    {
        // Act
        var valueObject = BrowserNameValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
    }

    [Theory]
    [InlineData("<script>")]
    [InlineData("Chrome;drop")]
    [InlineData("Chrome\"")]
    [InlineData("Chrome'")]
    [InlineData("Chrome`")]
    [InlineData("Chrome%20")]
    [InlineData("Chrome#")]
    public void Given_CharacterOutsideAllowedSet_When_BuildingBrowserName_Should_BeInvalid(string value)
        => Assert.False(BrowserNameValueObject.Build(value).IsValid);

    [Theory]
    [InlineData("Chrome 131.0")]
    [InlineData("Água Viva")]
    [InlineData("Samsung Galaxy S24 (Ultra)")]
    [InlineData("SM-S918B/DS")]
    [InlineData("Android,14_1:x+y")]
    public void Given_AllowedCharacters_When_BuildingDeviceField_Should_BeValid(string value)
    {
        // Assert (aceitos: letras, dígitos, espaço e .,_()+/:- ; letras acentuadas são letras)
        Assert.True(DeviceModelValueObject.Build(value).IsValid);
        Assert.True(DeviceBrandValueObject.Build(value).IsValid);
    }

    [Theory]
    [InlineData("14" + BELL)]
    [InlineData("14" + BIDI_OVERRIDE)]
    [InlineData("14<")]
    public void Given_ControlOrFormatCharacter_When_BuildingOperatingSystemVersion_Should_BeInvalid(string value)
        => Assert.False(OperatingSystemVersionValueObject.Build(value).IsValid);

    [Theory]
    [InlineData("Andr" + BIDI_OVERRIDE + "oid")]
    [InlineData("Android" + BELL)]
    [InlineData("Android<img>")]
    public void Given_UnsafeText_When_BuildingOperatingSystem_Should_BeInvalid(string value)
        => Assert.False(OperatingSystemValueObject.Build(value).IsValid);

    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SM-S918B) Chrome/131.0.0.0 Mobile Safari/537.36")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15")]
    public void Given_RealUserAgent_When_Building_Should_BeValid(string value)
        => Assert.True(UserAgentValueObject.Build(value).IsValid);

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("Mozilla/5.0 \"quoted\"")]
    [InlineData("Mozilla/5.0 'single'")]
    [InlineData("Mozilla/5.0 `tick`")]
    [InlineData("Mozilla/5.0 >")]
    public void Given_UserAgentWithForbiddenQuoteOrBracket_When_Building_Should_BeInvalid(string value)
        => Assert.False(UserAgentValueObject.Build(value).IsValid);

    [Fact]
    public void Given_UserAgentWithControlOrBidiCharacter_When_Building_Should_BeInvalid()
    {
        // Assert
        Assert.False(UserAgentValueObject.Build("Mozilla/5.0" + BELL).IsValid);
        Assert.False(UserAgentValueObject.Build("Mozilla/5.0" + BIDI_OVERRIDE).IsValid);
    }

    [Theory]
    [InlineData("fe80::1%eth0")]
    [InlineData("203.0.113.10%1")]
    public void Given_IpWithZoneSuffix_When_Building_Should_BeInvalid(string value)
        => Assert.False(IpAddressValueObject.Build(value).IsValid);

    [Fact]
    public void Given_DeviceWithOneUnsafeField_When_Building_Should_NullOnlyThatFieldAndStayValid()
    {
        // Act
        var device = CheckInDeviceValueObject.Build(
            browserName: "Chrome" + BIDI_OVERRIDE,
            browserVersion: "131.0",
            operatingSystem: "Android",
            operatingSystemVersion: "14",
            deviceBrand: "Samsung",
            deviceModel: "SM-S918B",
            ipAddress: "203.0.113.10",
            userAgent: "Mozilla/5.0 <x>");

        // Assert (best-effort: o campo inseguro some, o restante segue, a entrada não trava)
        Assert.True(device.IsValid);
        Assert.False(device.BrowserName.IsValid);
        Assert.True(device.BrowserVersion.IsValid);
        Assert.False(device.UserAgent.IsValid);
        Assert.True(device.IpAddress.IsValid);
    }
}
