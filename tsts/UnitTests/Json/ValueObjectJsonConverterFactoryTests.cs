using Application.UseCases.GetProducerSalesOrders.Outputs;
using Domain.BoundedContexts.OrderContext.Enums;
using Domain.ValueObjects;
using System.Text.Json;
using WebApi.Json;

namespace UnitTests.Json;

/// <summary>Serialização de objeto de valor na saída (RN10): o JSON traz o valor simples, sem IsValid nem MethodResult.</summary>
public sealed class ValueObjectJsonConverterFactoryTests
{
    private static readonly JsonSerializerOptions OPTIONS = new(JsonSerializerDefaults.Web)
    {
        Converters = { new ValueObjectJsonConverterFactory() },
    };

    private static ProducerSalesOrderItemOutput BuildItem()
        => new(
            OrderCode: OrderCodeValueObject.Build("NX7K2QH9MP"),
            PaidAt: DateTimeValueObject.Build(new DateTime(2027, 1, 10, 15, 4, 12, DateTimeKind.Utc)),
            Channel: SalesChannelValueObject.Build("HUB"),
            Buyer: new ProducerSalesOrderBuyerOutput(
                Name: FullNameValueObject.Build("Marina Souza"),
                Email: EmailValueObject.Build("marina@exemplo.com")),
            Event: new ProducerSalesOrderEventOutput(
                Id: EventIdValueObject.Build("5f0c1d2e-3a4b-4c5d-8e9f-0a1b2c3d4e5f"),
                Name: EventTitleValueObject.Build("Festival Horizonte")),
            BatchName: BatchNameValueObject.Build("1º lote - Pista"),
            Quantity: OrderItemQuantityValueObject.Build(3),
            UnitPriceCents: CentsValueObject.Build(13000),
            TotalCents: CentsValueObject.Build(39000),
            FeeCents: CentsValueObject.Build(0),
            CommissionCents: CentsValueObject.Build(0));

    [Fact]
    public void Given_ItemWithValueObjects_When_Serializing_Should_WriteTheSimpleValues()
    {
        // Act
        var json = JsonSerializer.Serialize(BuildItem(), OPTIONS);

        // Assert
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("NX7K2QH9MP", root.GetProperty("orderCode").GetString());
        Assert.Equal("HUB", root.GetProperty("channel").GetString());
        Assert.Equal(13000, root.GetProperty("unitPriceCents").GetInt64());
        Assert.Equal(39000, root.GetProperty("totalCents").GetInt64());
        Assert.Equal(3, root.GetProperty("quantity").GetInt32());
        Assert.Equal("Marina Souza", root.GetProperty("buyer").GetProperty("name").GetString());
        Assert.Equal("Festival Horizonte", root.GetProperty("event").GetProperty("name").GetString());
    }

    [Fact]
    public void Given_ItemWithValueObjects_When_Serializing_Should_NotExposeValidityOrMethodResult()
    {
        // Act
        var json = JsonSerializer.Serialize(BuildItem(), OPTIONS);

        // Assert
        Assert.DoesNotContain("isValid", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("methodResult", json, StringComparison.OrdinalIgnoreCase);
    }
}
