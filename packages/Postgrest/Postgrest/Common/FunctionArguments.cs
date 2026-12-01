using System.Collections.Generic;
using System.Text.Json;

namespace Supabase.Postgrest.Common;

internal static class FunctionArguments
{
    internal static Dictionary<string, object>? From(object? parameters, JsonSerializerOptions serializerSettings) =>
        JsonSerializer.Deserialize<Dictionary<string, object>>(
            JsonSerializer.Serialize(parameters, serializerSettings), PostgrestSerializerOptions.Passthrough);
}
