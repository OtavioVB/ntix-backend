using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Filtros da listagem de vendas do produtor (REQ17, RN4): prefixo do pedido sem diferença de caixa, canal e caracteres do código.</summary>
public sealed class SalesOrderFilterValueObjectTests
{
    private const string INVALID_CODE = "SALES_ORDER_FILTER_INVALID";

    [Fact]
    public void Given_NoFilters_When_Building_Should_AcceptAndLeaveEverythingOpen()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, null);

        // Assert
        Assert.True(filter.IsValid);
        Assert.Null(filter.OrderCodePrefix);
        Assert.Null(filter.EventId);
        Assert.Null(filter.Channel);
    }

    [Fact]
    public void Given_ExactOrderCode_When_Building_Should_Accept()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build("NX7K2QH9MP", null, null);

        // Assert
        Assert.True(filter.IsValid);
        Assert.Equal("NX7K2QH9MP", filter.OrderCodePrefix);
    }

    [Theory]
    [InlineData("nx7k")]
    [InlineData("NX7k")]
    [InlineData("  nx7K  ")]
    public void Given_PrefixInAnyCase_When_Building_Should_AcceptAndNormalizeToUpperCase(string prefix)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(prefix, null, null);

        // Assert (RN4)
        Assert.True(filter.IsValid);
        Assert.Equal("NX7K", filter.OrderCodePrefix);
    }

    [Theory]
    [InlineData("NX7K!")]
    [InlineData("NX 7K")]
    [InlineData("NX7K-2QH")]
    [InlineData("NX7K'OR'1")]
    public void Given_OrderCodeWithInvalidCharacters_When_Building_Should_RefuseWithSalesOrderCode(string orderCode)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(orderCode, null, null);

        // Assert
        Assert.False(filter.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(filter.MethodResult.Notifications).Code);
    }

    [Theory]
    [InlineData("HUB")]
    [InlineData("STORE")]
    [InlineData("AFFILIATE")]
    public void Given_KnownChannel_When_Building_Should_Accept(string channel)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, channel);

        // Assert
        Assert.True(filter.IsValid);
        Assert.Equal(channel, filter.Channel);
    }

    [Fact]
    public void Given_UnknownChannel_When_Building_Should_RefuseWithSalesOrderCode()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, "PDV");

        // Assert
        Assert.False(filter.IsValid);
        Assert.Equal(INVALID_CODE, Assert.Single(filter.MethodResult.Notifications).Code);
    }
}
