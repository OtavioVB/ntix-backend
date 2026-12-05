using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Dado pessoal ofuscado na saída do detalhe do pedido (RQ#0001): o CPF mostra só os 3 primeiros e os 2 últimos dígitos.</summary>
public sealed class OffuscatedValueObjectTests
{
    /// <remarks>Entrada é o documento como está na base (CHAR(11), só dígitos). A aceitação de CPF com máscara não está no contrato: pendente.</remarks>
    [Fact]
    public void Given_CpfWithElevenDigits_When_Obfuscating_Should_KeepFirstThreeAndLastTwoDigits()
    {
        // Act
        var valueObject = OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945");

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal("123.***.***-45", valueObject.Value);
    }

    [Fact]
    public void Given_CpfWithElevenDigits_When_Obfuscating_Should_ShowOnlyFiveDigits()
    {
        // Act
        var valueObject = OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945");

        // Assert: 3 + 2 dígitos visíveis, e nenhum dígito do meio aparece.
        Assert.Equal(5, valueObject.Value.Count(char.IsDigit));
        Assert.DoesNotContain("456", valueObject.Value);
        Assert.DoesNotContain("789", valueObject.Value);
    }

    [Fact]
    public void Given_CpfWithElevenDigits_When_Converting_ToString_Should_NotExposeTheFullDocument()
    {
        // Act
        var valueObject = OffuscatedValueObject.Build(OffuscatedDataType.CPF, "12345678945");

        // Assert (saída e log passam por ToString)
        Assert.DoesNotContain("12345678945", valueObject.ToString());
        Assert.DoesNotContain("123.456.789-45", valueObject.ToString());
    }
}
