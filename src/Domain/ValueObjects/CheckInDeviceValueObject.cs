using Domain.CrossCutting.MethodResultContext;

namespace Domain.ValueObjects;

/// <summary>
/// Dados do aparelho e da requisição do check-in (REQ18, RN11). Composto só de outros value objects, e sempre válido:
/// cada campo é best-effort, então o campo inválido fica nulo e nunca trava o check-in.
/// </summary>
public readonly struct CheckInDeviceValueObject
{
    public bool IsValid => true;

    public MethodResult MethodResult => MethodResult.Success();

    public BrowserNameValueObject BrowserName { get; }
    public BrowserVersionValueObject BrowserVersion { get; }
    public OperatingSystemValueObject OperatingSystem { get; }
    public OperatingSystemVersionValueObject OperatingSystemVersion { get; }
    public DeviceBrandValueObject DeviceBrand { get; }
    public DeviceModelValueObject DeviceModel { get; }
    public IpAddressValueObject IpAddress { get; }
    public UserAgentValueObject UserAgent { get; }

    private CheckInDeviceValueObject(
        BrowserNameValueObject browserName,
        BrowserVersionValueObject browserVersion,
        OperatingSystemValueObject operatingSystem,
        OperatingSystemVersionValueObject operatingSystemVersion,
        DeviceBrandValueObject deviceBrand,
        DeviceModelValueObject deviceModel,
        IpAddressValueObject ipAddress,
        UserAgentValueObject userAgent)
    {
        BrowserName = browserName;
        BrowserVersion = browserVersion;
        OperatingSystem = operatingSystem;
        OperatingSystemVersion = operatingSystemVersion;
        DeviceBrand = deviceBrand;
        DeviceModel = deviceModel;
        IpAddress = ipAddress;
        UserAgent = userAgent;
    }

    public static CheckInDeviceValueObject Build(
        string? browserName,
        string? browserVersion,
        string? operatingSystem,
        string? operatingSystemVersion,
        string? deviceBrand,
        string? deviceModel,
        string? ipAddress,
        string? userAgent)
        => new(
            browserName: BrowserNameValueObject.Build(browserName),
            browserVersion: BrowserVersionValueObject.Build(browserVersion),
            operatingSystem: OperatingSystemValueObject.Build(operatingSystem),
            operatingSystemVersion: OperatingSystemVersionValueObject.Build(operatingSystemVersion),
            deviceBrand: DeviceBrandValueObject.Build(deviceBrand),
            deviceModel: DeviceModelValueObject.Build(deviceModel),
            ipAddress: IpAddressValueObject.Build(ipAddress),
            userAgent: UserAgentValueObject.Build(userAgent));
}
