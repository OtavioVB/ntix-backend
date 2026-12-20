namespace WebApi.Controllers.Payloads;

/// <summary>Check-in de um ingresso (REQ18). <paramref name="Device"/> e <paramref name="Location"/> são opcionais: nunca travam a entrada.</summary>
public sealed record CheckInTicketV1Request(string? TicketCode, CheckInDeviceV1Request? Device = null, CheckInLocationV1Request? Location = null);

/// <summary>Dados do aparelho do operador (REQ18). Cada campo é opcional; valor inválido ou longo demais é descartado, sem recusa.</summary>
public sealed record CheckInDeviceV1Request(
    string? BrowserName = null,
    string? BrowserVersion = null,
    string? OperatingSystem = null,
    string? OperatingSystemVersion = null,
    string? DeviceBrand = null,
    string? DeviceModel = null);

/// <summary>Localização do operador no check-in (contrato v2). Best-effort: coordenada inválida zera a localização inteira, sem recusa.</summary>
public sealed record CheckInLocationV1Request(double? Latitude = null, double? Longitude = null, double? AccuracyMeters = null);
