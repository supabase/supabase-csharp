using System;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Supabase.Postgrest.WriteServerTime;

internal sealed class ServerTimeOrConverter : JsonConverterFactory
{
    internal const string Now = "now";

    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.GetGenericTypeDefinition() == typeof(ServerTimeOr<>);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter) typeToConvert
            .GetProperty(nameof(ServerTimeOr<int>.Converter), BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!;
}
