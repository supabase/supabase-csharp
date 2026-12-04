using System.Text.Json.Serialization;

namespace Supabase.Gotrue.DenyAuthorization;

internal sealed record DenyAuthorizationBody
{
    [JsonPropertyName("action")]
    public string Action => "deny";
}
