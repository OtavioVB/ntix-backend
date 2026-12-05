using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebApi.Json;

/// <summary>
/// Serializa objeto de valor (RN10) pelo valor simples que ele guarda (<c>Value</c>, ou <c>Cents</c> em valor monetário).
/// <c>IsValid</c> e <c>MethodResult</c> não saem no JSON, e enum sai pelo nome (ex.: <c>"HUB"</c>), como no contrato.
/// Membro de enum com <c>JsonStringEnumMemberName</c> sai pelo nome de fio dele (ex.: tom <c>"success"</c>, RQ#0002).
/// Só leitura de saída: a entrada passa pelos payloads, que não usam objeto de valor.
/// </summary>
public sealed class ValueObjectJsonConverterFactory : JsonConverterFactory
{
    private const string VALUE_OBJECTS_NAMESPACE = "Domain.ValueObjects";
    private const string VALUE_PROPERTY_NAME = "Value";
    private const string CENTS_PROPERTY_NAME = "Cents";

    public override bool CanConvert(Type typeToConvert)
        => typeToConvert.IsValueType && typeToConvert.Namespace == VALUE_OBJECTS_NAMESPACE && FindSimpleValueProperty(typeToConvert) is not null;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        => (JsonConverter)Activator.CreateInstance(
            typeof(ValueObjectJsonConverter<>).MakeGenericType(typeToConvert),
            FindSimpleValueProperty(typeToConvert)!)!;

    private static PropertyInfo? FindSimpleValueProperty(Type type)
        => type.GetProperty(VALUE_PROPERTY_NAME) ?? type.GetProperty(CENTS_PROPERTY_NAME);

    private sealed class ValueObjectJsonConverter<TValueObject> : JsonConverter<TValueObject>
        where TValueObject : struct
    {
        private readonly PropertyInfo _simpleValueProperty;

        public ValueObjectJsonConverter(PropertyInfo simpleValueProperty)
        {
            _simpleValueProperty = simpleValueProperty;
        }

        public override TValueObject Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException("Objeto de valor não é lido do JSON de entrada.");

        public override void Write(Utf8JsonWriter writer, TValueObject value, JsonSerializerOptions options)
        {
            var simpleValue = _simpleValueProperty.GetValue(value);

            if (simpleValue is Enum enumValue)
                writer.WriteStringValue(GetEnumWireName(enumValue));
            else
                JsonSerializer.Serialize(writer, simpleValue, options);
        }

        private static string GetEnumWireName(Enum enumValue)
        {
            var member = enumValue.GetType().GetField(enumValue.ToString());

            return member?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? enumValue.ToString();
        }
    }
}
