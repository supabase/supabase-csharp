using System.Text.Json.Serialization;

namespace Supabase.Gotrue.ApproveAuthorization;

internal sealed record ApproveAuthorizationBody
{
    [JsonPropertyName("action")]
    public string Action => "approve";
}
