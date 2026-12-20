using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>
/// Código do ingresso lido na portaria (REQ18 v2). <c>Build</c> aparava e põe em maiúscula (minúscula com espaço é aceita, corrigindo a
/// divergência com o backlog), recusa texto acima de 64 caracteres antes de varrer, e recusa caractere de controle e de formato Unicode.
/// O código bruto recusado nunca fica no valor: o value object inválido não expõe o texto.
/// </summary>
public sealed class TicketCodeValueObjectTests
{
    private const string TICKET_CODE_INVALID = "TICKET_CODE_INVALID";
    private const string BIDI_OVERRIDE = "\u202E";
    private const string BELL = "\u0007";

    [Fact]
    public void Given_LowercaseCodeWithSurroundingSpaces_When_Building_Should_TrimAndUppercase()
    {
        // Act
        var valueObject = TicketCodeValueObject.Build("  a2b3c4d5e6f7  ");

        // Assert (corrige a divergência com o backlog: minúscula com espaço passa a ser aceita)
        Assert.True(valueObject.IsValid);
        Assert.Equal("A2B3C4D5E6F7", valueObject.Value);
    }

    [Fact]
    public void Given_ValidUppercaseCode_When_Building_Should_BeValid()
        => Assert.Equal("A2B3C4D5E6F7", TicketCodeValueObject.Build("A2B3C4D5E6F7").Value);

    [Fact]
    public void Given_TextLongerThan64Characters_When_Building_Should_BeInvalidWithoutScanningAll()
    {
        // Arrange (a recusa é por tamanho, antes de percorrer o texto inteiro)
        var value = new string('A', 10_000);

        // Act
        var valueObject = TicketCodeValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == TICKET_CODE_INVALID);
    }

    [Fact]
    public void Given_TextOfExactly64Characters_When_Building_Should_BeInvalidOnlyByFormat()
    {
        // Arrange (valor-limite: 64 caracteres ainda são lidos; o formato de 12 é que recusa)
        var value = new string('A', 64);

        // Act
        var valueObject = TicketCodeValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
    }

    [Theory]
    [InlineData("A2B3C4D5E" + BELL + "F7")]
    [InlineData(BIDI_OVERRIDE + "A2B3C4D5E6F")]
    [InlineData("A2B3C4D5E\u200BF7")]
    [InlineData("A2B3C4D5E6\nF7")]
    public void Given_ControlOrFormatCharacter_When_Building_Should_BeInvalid(string value)
    {
        // Act
        var valueObject = TicketCodeValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == TICKET_CODE_INVALID);
    }

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("A2B3C4D5E6'; --")]
    [InlineData("A2B3C4D5E6F\"")]
    public void Given_InjectionText_When_Building_Should_BeInvalidAndNotExposeIt(string value)
    {
        // Act
        var valueObject = TicketCodeValueObject.Build(value);

        // Assert (o texto recusado não volta para quem chama)
        Assert.False(valueObject.IsValid);
        Assert.Throws<InvalidOperationException>(() => valueObject.Value);
    }

    [Theory]
    [InlineData("A2B3C4D5E6F0")]
    [InlineData("A2B3C4D5E6F1")]
    [InlineData("A2B3C4D5E6FI")]
    [InlineData("A2B3C4D5E6FO")]
    public void Given_CharacterOutsideAlphabet_When_Building_Should_BeInvalid(string value)
        => Assert.False(TicketCodeValueObject.Build(value).IsValid);
}
