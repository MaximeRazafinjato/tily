using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tily.Core.Session;

public sealed class LenientStringEnumConverter<TEnum> : JsonConverter<TEnum> where TEnum : struct, Enum
{
    public static readonly TEnum Unknown = (TEnum)Enum.ToObject(typeof(TEnum), -1);

    private static readonly Dictionary<TEnum, string> Names = Enum.GetValues<TEnum>().ToDictionary(value => value, NameOf);
    private static readonly Dictionary<string, TEnum> Values = Names.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return Unknown;
        }

        return ValueOf(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) => writer.WriteStringValue(Names.GetValueOrDefault(value, value.ToString()));

    public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => ValueOf(reader.GetString());

    public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) => writer.WritePropertyName(Names.GetValueOrDefault(value, value.ToString()));

    private static TEnum ValueOf(string? name) => name is not null && Values.TryGetValue(name, out var value) ? value : Unknown;

    private static string NameOf(TEnum value) =>
        typeof(TEnum).GetField(value.ToString())?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? value.ToString();
}
