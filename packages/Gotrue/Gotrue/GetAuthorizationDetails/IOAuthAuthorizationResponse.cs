using System.Text.Json.Serialization;
using Supabase.Gotrue.Common;

namespace Supabase.Gotrue.GetAuthorizationDetails;

/// <summary>
/// The answer to an OAuth authorization request: an <see cref="OAuthAuthorizationDetails" /> when the user has to
/// consent, or an <see cref="OAuthRedirect" /> when the user already granted consent to the OAuth client.
/// </summary>
/// <example>
///     <code><![CDATA[
/// switch (await client.GetAuthorizationDetailsAsync(authorizationId))
/// {
///     case OAuthAuthorizationDetails details:
///         ShowConsentPage(details.Client, details.Scopes);
///         break;
///     case OAuthRedirect redirect:
///         SendUserTo(redirect.RedirectUrl);
///         break;
/// }
/// ]]></code>
/// </example>
[JsonConverter(typeof(OAuthAuthorizationResponseConverter))]
public interface IOAuthAuthorizationResponse
{
}
