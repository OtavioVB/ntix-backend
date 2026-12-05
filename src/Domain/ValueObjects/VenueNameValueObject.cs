using Domain.CrossCutting.MethodResultContext;
using Domain.CrossCutting.NotificationContext;

namespace Domain.ValueObjects;

/// <summary>Nome do local do evento (RQ#0002): de 1 a 120 caracteres.</summary>
public readonly struct VenueNameValueObject
{
    public bool IsValid { get; }

    private readonly string? _value;
    public string Value => IsValid
        ? _value!
        : throw new InvalidOperationException("It is not possible to get venue name because value object is invalid");

    public MethodResult MethodResult { get; }

    private VenueNameValueObject(bool isValid, MethodResult methodResult, string? value = null)
    {
        IsValid = isValid;
        _value = value;
        MethodResult = methodResult;
    }

    public const int MAX_LENGTH = 120;

    private const string VENUE_NAME_INVALID_NOTIFICATION_CODE = "VENUE_NAME_INVALID";
    private const string VENUE_NAME_INVALID_NOTIFICATION_MESSAGE = "O nome do local deve ter de 1 a 120 caracteres.";

    public static VenueNameValueObject Build(string? value)
    {
        var normalized = string.Join(' ', (value ?? string.Empty).Split(default(char[]), StringSplitOptions.RemoveEmptyEntries));

        if (normalized.Length == 0 || normalized.Length > MAX_LENGTH)
        {
            var notification = Notification.Error(
                code: VENUE_NAME_INVALID_NOTIFICATION_CODE,
                message: VENUE_NAME_INVALID_NOTIFICATION_MESSAGE);

            return new VenueNameValueObject(isValid: false, methodResult: MethodResult.Error([notification]));
        }

        return new VenueNameValueObject(isValid: true, value: normalized, methodResult: MethodResult.Success());
    }

    public static implicit operator VenueNameValueObject(string? obj)
        => Build(obj);
}
