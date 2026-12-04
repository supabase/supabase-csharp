using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;

namespace Supabase.Gotrue.GetAuthorizationDetails;

internal sealed class OAuthAuthorizationResponseConverter : JsonConverter<OAuthAuthorizationResponse>
{
    private const string RedirectProperty = "redirect_url";

    public override OAuthAuthorizationResponse Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("The OAuth authorization response must be a JSON object.");
        return root.TryGetProperty(RedirectProperty, out _)
            ? new OAuthAuthorizationResponse { Redirect = root.Deserialize<OAuthRedirect>(options) }
            : new OAuthAuthorizationResponse { Details = root.Deserialize<OAuthAuthorizationDetails>(options) };
    }

    public override void Write(Utf8JsonWriter writer, OAuthAuthorizationResponse value, JsonSerializerOptions options) =>
        throw new NotSupportedException("An OAuth authorization response is only read from the auth server.");
}
