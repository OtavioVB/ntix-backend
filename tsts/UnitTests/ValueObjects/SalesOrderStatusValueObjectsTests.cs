using Domain.BoundedContexts.OrderContext.Enums;
using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

public sealed class OrderStatusValueObjectTests
{
    [Theory]
    [InlineData("PENDING_PAYMENT", OrderStatus.PENDING_PAYMENT)]
    [InlineData("PAID", OrderStatus.PAID)]
    [InlineData("EXPIRED", OrderStatus.EXPIRED)]
    public void Given_KnownOrderStatus_When_Building_Should_ReturnStatus(string value, OrderStatus expected)
    {
        // Arrange & Act
        var valueObject = OrderStatusValueObject.Build(value);

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal(expected, valueObject.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("paid")]
    [InlineData("PENDING")]
    [InlineData("1")]
    public void Given_UnknownOrderStatus_When_Building_Should_ReturnOrderStatusInvalid(string? value)
    {
        // Arrange & Act
        var valueObject = OrderStatusValueObject.Build(value);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == "ORDER_STATUS_INVALID");
    }
}

public sealed class StatusToneValueObjectTests
{
    [Theory]
    [InlineData(StatusTone.SUCCESS)]
    [InlineData(StatusTone.WARNING)]
    [InlineData(StatusTone.DANGER)]
    [InlineData(StatusTone.NEUTRAL)]
    public void Given_KnownTone_When_Building_Should_KeepTheTone(StatusTone tone)
    {
        // Arrange & Act
        var valueObject = StatusToneValueObject.Build(tone);

        // Assert (o tom vem do mapa da Application, então o objeto de valor é sempre válido)
        Assert.True(valueObject.IsValid);
        Assert.Equal(tone, valueObject.Value);
    }
}

public sealed class StatusLabelValueObjectTests
{
    [Theory]
    [InlineData("Pago")]
    [InlineData("Aguardando pagamento")]
    [InlineData("Expirado")]
    [InlineData("Não disponível")]
    public void Given_Label_When_Building_Should_KeepTheLabelText(string label)
    {
        // Arrange & Act
        var valueObject = StatusLabelValueObject.Build(label);

        // Assert
        Assert.True(valueObject.IsValid);
        Assert.Equal(label, valueObject.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_EmptyLabel_When_Building_Should_ReturnStatusLabelInvalid(string? label)
    {
        // Arrange & Act
        var valueObject = StatusLabelValueObject.Build(label);

        // Assert
        Assert.False(valueObject.IsValid);
        Assert.Contains(valueObject.MethodResult.Notifications, notification => notification.Code == "STATUS_LABEL_INVALID");
    }
}
