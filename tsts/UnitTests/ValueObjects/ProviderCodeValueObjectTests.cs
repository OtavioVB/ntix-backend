using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Código do fornecedor de pagamento (contrato v4): de 1 a 32 caracteres, como no catálogo, espaços normalizados.</summary>
public sealed class ProviderCodeValueObjectTests
{
    private const string INVALID_CODE = "PROVIDER_CODE_INVALID";

    [Fact]
    public void Given_ValidCode_When_Building_Should_KeepTheCode()
    {
        // Arrange & Act
        var valueObject = ProviderCodeValueObject.Build("ABACATEPAY");

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal("ABACATEPAY", valueObject.Value);
    }

    [Fact]
    public void Given_CodeWithExtraSpaces_When_Building_Should_NormalizeSpaces()
    {
        // Arrange & Act
        var valueObject = ProviderCodeValueObject.Build("  ABACATE   PAY  ");

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal("ABACATE PAY", valueObject.Value);
    }

    [Fact]
    public void Given_CodeOf32Characters_When_Building_Should_AcceptTheCode()
    {
        // Arrange
        var code = new string('A', 32);

        // Act
        var valueObject = ProviderCodeValueObject.Build(code);

        // Assert (limite: 32 cabe)
        Assert.True(valueObject.IsValid);
        Assert.Equal(code, valueObject.Value);
    }

    [Fact]
    public void Given_CodeOf33Characters_When_Building_Should_ReturnInvalidCodeNotification()
    {
        // Arrange
        var code = new string('A', 33);

        // Act
        var valueObject = ProviderCodeValueObject.Build(code);

        // Assert (limite: 33 não cabe)
        Assert.False(valueObject.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(valueObject.MethodResult.Notifications).Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NoCode_When_Building_Should_ReturnInvalidCodeNotification(string? code)
    {
        // Arrange & Act
        var valueObject = ProviderCodeValueObject.Build(code);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(valueObject.MethodResult.Notifications).Code);
    }

    [Fact]
    public void Given_InvalidCode_When_ReadingValue_Should_Throw()
    {
        // Arrange
        var valueObject = ProviderCodeValueObject.Build(string.Empty);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => valueObject.Value);
    }
}
