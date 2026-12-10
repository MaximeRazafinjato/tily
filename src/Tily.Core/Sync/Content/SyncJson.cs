using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Tily.Core.Sync.Content;

public static class SyncJson
{
    public const int CurrentFormat = 1;
    public const int MaxDepth = 64;

    private const string FormatProperty = "format";

    private static readonly SyncJsonContext Context = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        MaxDepth = MaxDepth,
        NumberHandling = JsonNumberHandling.Strict,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    });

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

        if (value is null)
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
        Context.GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
        ?? throw new InvalidOperationException($"Type non enregistré pour la synchronisation : {typeof(T).Name}.");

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
