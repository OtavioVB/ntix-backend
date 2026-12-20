using Domain.ValueObjects;

namespace UnitTests.ValueObjects;

/// <summary>
/// Localização de quem faz o check-in (REQ18 v2, contrato v2). Latitude em [-90, 90] e longitude em [-180, 180], arredondadas em 5 casas.
/// Coordenada inválida zera a localização inteira; precisão em metros em [0, 100000] e, se inválida, zera só a precisão.
/// Ausente ou inválida nunca gera notificação para quem chama: o check-in segue (RN13).
/// TODO(confirmar com dotnet-developer): nomes <c>LatitudeValueObject</c>, <c>LongitudeValueObject</c>, <c>AccuracyMetersValueObject</c>,
/// <c>OperatorLocationValueObject</c> seguem a convenção <c>XxxValueObject</c> do projeto; o contrato cita só <c>Latitude</c>, <c>Longitude</c>,
/// <c>AccuracyMeters</c> e <c>OperatorLocation</c>. Assinatura assumida: <c>Build(double?)</c>, e <c>OperatorLocationValueObject.Build(double?, double?, double?)</c>.
/// </summary>
public sealed class OperatorLocationValueObjectsTests
{
    [Theory]
    [InlineData(-90)]
    [InlineData(0)]
    [InlineData(90)]
    public void Given_LatitudeWithinBounds_When_Building_Should_BeValid(double value)
        => Assert.True(LatitudeValueObject.Build(value).IsValid);

    [Theory]
    [InlineData(90.000001)]
    [InlineData(-90.000001)]
    [InlineData(180)]
    public void Given_LatitudeOutOfBounds_When_Building_Should_BeInvalid(double value)
        => Assert.False(LatitudeValueObject.Build(value).IsValid);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Given_NonFiniteLatitude_When_Building_Should_BeInvalidWithoutThrowing(double value)
        => Assert.False(LatitudeValueObject.Build(value).IsValid);

    [Fact]
    public void Given_NullLatitude_When_Building_Should_BeInvalidWithoutThrowing()
        => Assert.False(LatitudeValueObject.Build(null).IsValid);

    [Fact]
    public void Given_LatitudeWithMoreThanFiveDecimals_When_Building_Should_RoundToFiveDecimals()
    {
        // Act
        var valueObject = LatitudeValueObject.Build(-8.0542812345);

        // Assert (arredondado em 5 casas: a precisão extra não sai do aparelho)
        Assert.Equal(-8.05428, valueObject.Value);
    }

    [Theory]
    [InlineData(-180)]
    [InlineData(0)]
    [InlineData(180)]
    public void Given_LongitudeWithinBounds_When_Building_Should_BeValid(double value)
        => Assert.True(LongitudeValueObject.Build(value).IsValid);

    [Theory]
    [InlineData(180.000001)]
    [InlineData(-180.5)]
    public void Given_LongitudeOutOfBounds_When_Building_Should_BeInvalid(double value)
        => Assert.False(LongitudeValueObject.Build(value).IsValid);

    [Fact]
    public void Given_NonFiniteLongitude_When_Building_Should_BeInvalid()
        => Assert.False(LongitudeValueObject.Build(double.NaN).IsValid);

    [Fact]
    public void Given_LongitudeWithMoreThanFiveDecimals_When_Building_Should_RoundToFiveDecimals()
        => Assert.Equal(-34.8813, LongitudeValueObject.Build(-34.88130004).Value);

    [Theory]
    [InlineData(0)]
    [InlineData(12.5)]
    [InlineData(100000)]
    public void Given_AccuracyWithinBounds_When_Building_Should_BeValid(double value)
        => Assert.True(AccuracyMetersValueObject.Build(value).IsValid);

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100000.1)]
    public void Given_AccuracyOutOfBounds_When_Building_Should_BeInvalid(double value)
        => Assert.False(AccuracyMetersValueObject.Build(value).IsValid);

    [Fact]
    public void Given_NullAccuracy_When_Building_Should_BeInvalidWithoutThrowing()
        => Assert.False(AccuracyMetersValueObject.Build(null).IsValid);

    [Fact]
    public void Given_ValidCoordinatesAndAccuracy_When_BuildingLocation_Should_ExposeEachValue()
    {
        // Act
        var location = OperatorLocationValueObject.Build(-8.0542812345, -34.8813, 12.5);

        // Assert
        Assert.True(location.Latitude.IsValid);
        Assert.Equal(-8.05428, location.Latitude.Value);
        Assert.Equal(-34.8813, location.Longitude.Value);
        Assert.Equal(12.5, location.AccuracyMeters.Value);
    }

    [Fact]
    public void Given_InvalidLatitude_When_BuildingLocation_Should_ZeroTheWholeLocation()
    {
        // Arrange (contrato v2: coordenada inválida zera a localização inteira, inclusive a precisão válida)
        // Act
        var location = OperatorLocationValueObject.Build(91, -34.8813, 12.5);

        // Assert
        Assert.False(location.Latitude.IsValid);
        Assert.False(location.Longitude.IsValid);
        Assert.False(location.AccuracyMeters.IsValid);
        Assert.Empty(location.MethodResult.Notifications);
    }

    [Fact]
    public void Given_InvalidLongitude_When_BuildingLocation_Should_ZeroTheWholeLocation()
    {
        // Act
        var location = OperatorLocationValueObject.Build(-8.0542, 200, 12.5);

        // Assert
        Assert.False(location.Latitude.IsValid);
        Assert.False(location.Longitude.IsValid);
        Assert.False(location.AccuracyMeters.IsValid);
    }

    [Fact]
    public void Given_InvalidAccuracyOnly_When_BuildingLocation_Should_KeepCoordinates()
    {
        // Act
        var location = OperatorLocationValueObject.Build(-8.0542, -34.8813, 100000.5);

        // Assert (contrato v2: a precisão inválida zera só a precisão)
        Assert.True(location.Latitude.IsValid);
        Assert.True(location.Longitude.IsValid);
        Assert.False(location.AccuracyMeters.IsValid);
        Assert.Empty(location.MethodResult.Notifications);
    }

    [Fact]
    public void Given_NoLocation_When_BuildingLocation_Should_BeEmptyWithoutNotification()
    {
        // Act
        var location = OperatorLocationValueObject.Build(null, null, null);

        // Assert (ausente: sem notificação e sem recusa)
        Assert.False(location.Latitude.IsValid);
        Assert.False(location.Longitude.IsValid);
        Assert.False(location.AccuracyMeters.IsValid);
        Assert.Empty(location.MethodResult.Notifications);
    }
}
