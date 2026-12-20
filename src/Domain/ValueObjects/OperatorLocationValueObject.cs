using Domain.CrossCutting.MethodResultContext;

namespace Domain.ValueObjects;

/// <summary>
/// Localização de quem fez o check-in (REQ18, localização best-effort). Sempre válido: se uma coordenada for inválida, a localização
/// inteira vira nula (latitude, longitude e precisão inválidas), sem notificação. A precisão só existe junto com as coordenadas.
/// </summary>
public readonly struct OperatorLocationValueObject
{
    public bool IsValid => true;

    public MethodResult MethodResult => MethodResult.Success();

    public LatitudeValueObject Latitude { get; }
    public LongitudeValueObject Longitude { get; }
    public AccuracyMetersValueObject AccuracyMeters { get; }

    private OperatorLocationValueObject(LatitudeValueObject latitude, LongitudeValueObject longitude, AccuracyMetersValueObject accuracyMeters)
    {
        Latitude = latitude;
        Longitude = longitude;
        AccuracyMeters = accuracyMeters;
    }

    public static OperatorLocationValueObject Build(double? latitude, double? longitude, double? accuracyMeters)
    {
        var latitudeValue = LatitudeValueObject.Build(latitude);
        var longitudeValue = LongitudeValueObject.Build(longitude);

        if (!latitudeValue.IsValid || !longitudeValue.IsValid)
            return new OperatorLocationValueObject(LatitudeValueObject.Build(null), LongitudeValueObject.Build(null), AccuracyMetersValueObject.Build(null));

        return new OperatorLocationValueObject(latitudeValue, longitudeValue, AccuracyMetersValueObject.Build(accuracyMeters));
    }
}
