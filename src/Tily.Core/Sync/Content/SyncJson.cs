using System.Collections;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Tily.Core.Sync.Content;

public static class SyncJson
{
    public const int CurrentFormat = 1;
    public const int MaxDepth = 64;

    private const string FormatProperty = "format";

    private static readonly JsonSerializerOptions Options = new()
    {
        TypeInfoResolver = SyncJsonContext.Default.WithAddedModifier(RejectNullElements),
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = MaxDepth,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public static T Read<T>(ReadOnlySpan<byte> utf8)
    {
        var typeInfo = TypeInfoOf<T>();
        T? value;
        try
        {
            value = JsonSerializer.Deserialize(utf8, typeInfo);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            throw new SyncException(DeclaresNewerFormat(utf8) ? SyncMessages.NewerFormat : SyncMessages.Invalid);
        }

        if (value is null || HasNullElement(value))
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        if (value is ISyncFormatModel { Format: var format } && format != CurrentFormat)
        {
            throw new SyncException(format > CurrentFormat ? SyncMessages.NewerFormat : SyncMessages.Invalid);
        }

        return value;
    }

    public static byte[] Write<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, TypeInfoOf<T>());

    private static JsonTypeInfo<T> TypeInfoOf<T>() =>
        Options.TryGetTypeInfo(typeof(T), out var typeInfo) && typeInfo is JsonTypeInfo<T> typed
            ? typed
            : throw new InvalidOperationException($"Type non enregistré pour la synchronisation : {typeof(T).Name}.");

    private static void RejectNullElements(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        var getters = typeInfo.Properties.Select(property => property.Get).OfType<Func<object, object?>>().ToArray();
        if (getters.Length == 0)
        {
            return;
        }

        typeInfo.OnDeserialized = value =>
        {
            if (getters.Any(getter => HasNullElement(getter(value))))
            {
                throw new JsonException();
            }
        };
    }

    private static bool HasNullElement(object? value) => value switch
    {
        null or string => false,
        IDictionary dictionary => dictionary.Values.Cast<object?>().Any(item => item is null),
        IEnumerable items => items.Cast<object?>().Any(item => item is null),
        _ => false
    };

    private static bool DeclaresNewerFormat(ReadOnlySpan<byte> utf8)
    {
        try
        {
            var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { MaxDepth = MaxDepth });
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return false;
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isFormat = reader.ValueTextEquals(FormatProperty);
                reader.Read();
                if (isFormat)
                {
                    return reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var format) && format > CurrentFormat;
                }

                reader.Skip();
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }
}
