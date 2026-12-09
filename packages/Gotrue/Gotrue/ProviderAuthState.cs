using System;
using Supabase.Core.Attributes;
namespace Supabase.Gotrue;

/// <summary>
/// Represents an OAuth Provider's URI and Parameters.
///
/// For use with Provider Auth, PKCE Auth, and ID Token auth.
/// </summary>
[ImplementedCapability("auth.sign_in.sign_in_with_oauth")]
public class ProviderAuthState
{
    /// <summary>
    /// The Generated Provider's URI
    /// </summary>
    public Uri Uri { get; set; }

    /// <summary>
    /// The PKCE Verifier nonce, only set during a PKCE auth flow.
    /// </summary>
    public string? PKCEVerifier { get; set; }

    /// <summary>
    /// Creates the state for a provider sign-in that starts at <paramref name="uri" />.
    /// </summary>
    /// <param name="uri">The provider URI to send the user to.</param>
    public ProviderAuthState(Uri uri) => this.Uri = uri;
}
