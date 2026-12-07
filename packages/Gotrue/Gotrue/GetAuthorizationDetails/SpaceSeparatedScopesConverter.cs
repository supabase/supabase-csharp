using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Supabase.Gotrue.GetAuthorizationDetails;

internal sealed class SpaceSeparatedScopesConverter : JsonConverter<IReadOnlyList<string>>
{
    private const char Separator = ' ';

    public override bool HandleNull => true;

    public override IReadOnlyList<string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString()?.Split(new[] { Separator }, StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<string> value, JsonSerializerOptions options) =>
        writer.WriteStringValue(string.Join(Separator.ToString(), value));
}
