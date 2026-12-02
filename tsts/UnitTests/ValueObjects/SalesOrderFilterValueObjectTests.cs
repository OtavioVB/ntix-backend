using Domain.BoundedContexts.OrderContext.Enums;
using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>Filtros da lista de vendas do produtor (REQ17, RN4, RN8): prefixo do pedido, evento, canal e período. Qualquer campo inválido recusa com SALES_ORDER_FILTER_INVALID.</summary>
public sealed class SalesOrderFilterValueObjectTests
{
    private const string INVALID_CODE = "SALES_ORDER_FILTER_INVALID";
    private static readonly SalesOrderPeriodValueObject NO_PERIOD = SalesOrderPeriodValueObject.Build(null, null);

    [Fact]
    public void Given_NoFilters_When_Building_Should_AcceptAndLeaveEverythingOpen()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, null, NO_PERIOD);

        // Assert
        Assert.True(filter.IsValid);
        Assert.Null(filter.OrderCode);
        Assert.Null(filter.EventId);
        Assert.Null(filter.Channel);
        Assert.Null(filter.Period.StartsAtUtc);
    }

    [Theory]
    [InlineData("nx7k")]
    [InlineData("NX7k")]
    [InlineData("  nx7K  ")]
    public void Given_PrefixInAnyCase_When_Building_Should_AcceptAndNormalizeToUpperCase(string prefix)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(OrderCodeValueObject.BuildPrefix(prefix), null, null, NO_PERIOD);

        // Assert (RN4)
        Assert.True(filter.IsValid);
        Assert.Equal("NX7K", filter.OrderCode!.Value.Value);
    }

    [Theory]
    [InlineData("NX7K!")]
    [InlineData("NX 7K")]
    [InlineData("NX7K-2QH")]
    [InlineData("NX7K'OR'1")]
    [InlineData("NXO7K")]
    [InlineData("NX7KQ2QH9MP1")]
    public void Given_PrefixOutsideTheCodeRules_When_Building_Should_RefuseWithSalesOrderCode(string prefix)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(OrderCodeValueObject.BuildPrefix(prefix), null, null, NO_PERIOD);

        // Assert
        Assert.False(filter.IsValid);
        Assert.Contains(filter.MethodResult.Notifications, notification => notification.Code == INVALID_CODE);
    }

    [Theory]
    [InlineData("HUB", SalesChannel.HUB)]
    [InlineData("STORE", SalesChannel.STORE)]
    public void Given_KnownChannel_When_Building_Should_Accept(string channel, SalesChannel expected)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, SalesChannelValueObject.Build(channel), NO_PERIOD);

        // Assert
        Assert.True(filter.IsValid);
        Assert.Equal(expected, filter.Channel!.Value.Value);
    }

    [Theory]
    [InlineData("PDV")]
    [InlineData("AFFILIATE")]
    public void Given_ChannelOutsideHubAndStore_When_Building_Should_RefuseWithSalesOrderCode(string channel)
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, SalesChannelValueObject.Build(channel), NO_PERIOD);

        // Assert
        Assert.False(filter.IsValid);
        Assert.Contains(filter.MethodResult.Notifications, notification => notification.Code == INVALID_CODE);
    }

    [Fact]
    public void Given_EventIdNotAGuid_When_Building_Should_RefuseWithSalesOrderCode()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, EventIdValueObject.Build("nao-e-guid"), null, NO_PERIOD);

        // Assert
        Assert.False(filter.IsValid);
        Assert.Contains(filter.MethodResult.Notifications, notification => notification.Code == INVALID_CODE);
    }

    [Fact]
    public void Given_InvalidPeriod_When_Building_Should_RefuseWithSalesOrderCode()
    {
        // Act
        var filter = SalesOrderFilterValueObject.Build(null, null, null, SalesOrderPeriodValueObject.Build("2026-12-31", "2026-01-01"));

        // Assert
        Assert.False(filter.IsValid);
        Assert.Contains(filter.MethodResult.Notifications, notification => notification.Code == INVALID_CODE);
    }
}
