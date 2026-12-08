using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Supabase.Postgrest.WriteServerTime;

internal sealed class ServerTimeOrConverter<T> : JsonConverter<ServerTimeOr<T>> where T : struct
{
    public override ServerTimeOr<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.ValueTextEquals(ServerTimeOrConverter.Now)
            ? ServerTime.Now
            : JsonSerializer.Deserialize<T>(ref reader, options);

    public override void Write(Utf8JsonWriter writer, ServerTimeOr<T> value, JsonSerializerOptions options)
    {
        if (value.IsServerTime)
            writer.WriteStringValue(ServerTimeOrConverter.Now);
        else
            JsonSerializer.Serialize(writer, value.Value, options);
    }
}
