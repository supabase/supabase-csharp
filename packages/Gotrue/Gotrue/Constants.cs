using System.Collections.Generic;
using Supabase.Core.Attributes;

#pragma warning disable CS1591

namespace Supabase.Gotrue;

/// <summary>
/// Constants used throughout the Gotrue Client
/// </summary>
public static class Constants
{
    /// <summary>
    /// URL for the Gotrue server. Defaults to localhost:9999.
    /// </summary>
    public const string GOTRUE_URL = "http://localhost:9999";
    /// <summary>
    /// Not used by the client. Kept for compatibility.
    /// </summary>
    public const string AUDIENCE = "";
    /// <summary>
    /// Not used by the client. Kept for compatibility.
    /// </summary>
    public const int EXPIRY_MARGIN = 60 * 1000;
    /// <summary>
    /// Not used by the client. Kept for compatibility.
    /// </summary>
    public const string STORAGE_KEY = "supabase.auth.token";
    /// <summary>
    /// Not used by the client. Kept for compatibility.
    /// </summary>
    public static readonly Dictionary<string, object> CookieOptions = new Dictionary<string, object>
    {
        { "name", "sb:token" },
        { "lifetime", 60 * 60 * 8 },
        { "domain", "" },
        { "path", "/" },
        { "sameSite", "lax" },
    };

    /// <summary>
    /// The direction to sort a list in.
    /// </summary>
    public enum SortOrder
    {
        /// <summary>
        /// Smallest or oldest first.
        /// </summary>
        [MapTo("asc")]
        Ascending,

        /// <summary>
        /// Largest or newest first.
        /// </summary>
        [MapTo("desc")]
        Descending,
    }

    /// <summary>
    /// The kind of one-time code sent by SMS.
    /// </summary>
    public enum MobileOtpType
    {
        /// <summary>
        /// A code that signs the user in or confirms their phone number.
        /// </summary>
        [MapTo("sms")]
        SMS,

        /// <summary>
        /// A code that confirms a change of phone number.
        /// </summary>
        [MapTo("phone_change")]
        PhoneChange,
    }

    /// <summary>
    /// The kind of one-time code or token hash sent by email.
    /// </summary>
    public enum EmailOtpType
    {
        /// <summary>
        /// Confirms a sign-up.
        /// </summary>
        [MapTo("signup")]
        Signup,

        /// <summary>
        /// Accepts an invite.
        /// </summary>
        [MapTo("invite")]
        Invite,

        /// <summary>
        /// Signs the user in from a magic link.
        /// </summary>
        [MapTo("magiclink")]
        MagicLink,

        /// <summary>
        /// Signs the user in to reset their password.
        /// </summary>
        [MapTo("recovery")]
        Recovery,

        /// <summary>
        /// Confirms a change of email address.
        /// </summary>
        [MapTo("email_change")]
        EmailChange,

        /// <summary>
        /// A code that signs the user in or up.
        /// </summary>
        [MapTo("email")]
        Email,
    }

    /// <summary>
    /// The external providers a user can sign in with.
    /// </summary>
    public enum Provider
    {
        /// <summary>
        /// Anonymous sign-in.
        /// </summary>
        [MapTo("anonymous_users")]
        AnonymousUsers,

        /// <summary>
        /// Sign in with Apple (<c>apple</c>).
        /// </summary>
        [MapTo("apple")]
        Apple,

        /// <summary>
        /// Sign in with Azure (<c>azure</c>).
        /// </summary>
        [MapTo("azure")]
        Azure,

        /// <summary>
        /// Sign in with Bitbucket (<c>bitbucket</c>).
        /// </summary>
        [MapTo("bitbucket")]
        Bitbucket,

        /// <summary>
        /// Sign in with Discord (<c>discord</c>).
        /// </summary>
        [MapTo("discord")]
        Discord,

        /// <summary>
        /// Sign in with Facebook (<c>facebook</c>).
        /// </summary>
        [MapTo("facebook")]
        Facebook,

        /// <summary>
        /// Sign in with Figma (<c>figma</c>).
        /// </summary>
        [MapTo("figma")]
        Figma,

        /// <summary>
        /// Sign in with Fly.io (<c>fly</c>).
        /// </summary>
        [MapTo("fly")]
        Fly,

        /// <summary>
        /// Sign in with GitHub (<c>github</c>).
        /// </summary>
        [MapTo("github")]
        Github,

        /// <summary>
        /// Sign in with GitLab (<c>gitlab</c>).
        /// </summary>
        [MapTo("gitlab")]
        Gitlab,

        /// <summary>
        /// Sign in with Google (<c>google</c>).
        /// </summary>
        [MapTo("google")]
        Google,

        /// <summary>
        /// Sign in with Kakao (<c>kakao</c>).
        /// </summary>
        [MapTo("kakao")]
        Kakao,

        /// <summary>
        /// Sign in with Keycloak (<c>keycloak</c>).
        /// </summary>
        [MapTo("keycloak")]
        KeyCloak,

        /// <summary>
        /// Sign in with LinkedIn (<c>linkedin</c>).
        /// </summary>
        [MapTo("linkedin")]
        LinkedIn,

        /// <summary>
        /// Sign in with LinkedIn, through OpenID Connect (<c>linkedin_oidc</c>).
        /// </summary>
        [MapTo("linkedin_oidc")]
        LinkedInOIDC,

        /// <summary>
        /// Sign in with Notion (<c>notion</c>).
        /// </summary>
        [MapTo("notion")]
        Notion,

        /// <summary>
        /// Sign in with Slack (<c>slack</c>).
        /// </summary>
        [MapTo("slack")]
        Slack,

        /// <summary>
        /// Sign in with Spotify (<c>spotify</c>).
        /// </summary>
        [MapTo("spotify")]
        Spotify,

        /// <summary>
        /// Sign in with Twitch (<c>twitch</c>).
        /// </summary>
        [MapTo("twitch")]
        Twitch,

        /// <summary>
        /// Sign in with Twitter (X) (<c>twitter</c>).
        /// </summary>
        [MapTo("twitter")]
        Twitter,

        /// <summary>
        /// Sign in with WorkOS (<c>workos</c>).
        /// </summary>
        [MapTo("workos")]
        WorkOS,

        /// <summary>
        /// Sign in with Zoom (<c>zoom</c>).
        /// </summary>
        [MapTo("zoom")]
        Zoom,
    }

    /// <summary>
    /// States that the Auth Client will raise events for.
    /// </summary>
    public enum AuthState
    {
        /// <summary>
        /// A session started, for example from a sign-in or a verified code.
        /// </summary>
        SignedIn,
        /// <summary>
        /// The session ended.
        /// </summary>
        SignedOut,
        /// <summary>
        /// The signed-in user changed.
        /// </summary>
        UserUpdated,
        /// <summary>
        /// The user signed in from a password recovery link, in addition to <see cref="SignedIn" />.
        /// </summary>
        PasswordRecovery,
        /// <summary>
        /// The access token was refreshed.
        /// </summary>
        TokenRefreshed,
        /// <summary>
        /// The client was shut down.
        /// </summary>
        Shutdown,
        /// <summary>
        /// An MFA challenge was verified and the session moved to the aal2 level.
        /// </summary>
        MfaChallengeVerified,
    }

    /// <summary>
    /// Specifies the functionality expected from the `SignIn` method
    /// </summary>
    public enum SignInType
    {
        /// <summary>
        /// Sign in with an email address and a password.
        /// </summary>
        Email,
        /// <summary>
        /// Sign in with a phone number and a password.
        /// </summary>
        Phone,
        /// <summary>
        /// Start a session from a refresh token.
        /// </summary>
        RefreshToken,
    }

    /// <summary>
    /// Represents an OAuth Flow type
    /// </summary>
    public enum OAuthFlowType
    {
        /// <summary>
        /// The tokens come back in the fragment of the redirect URL.
        /// </summary>
        [MapTo("implicit")]
        Implicit,

        /// <summary>
        /// An auth code comes back in the redirect URL and is exchanged for a session with the code verifier.
        /// </summary>
        [MapTo("pkce")]
        PKCE,
    }

    /// <summary>
    /// Specifies the functionality expected from the `SignUp` method
    /// </summary>
    public enum SignUpType
    {
        /// <summary>
        /// Sign up with an email address.
        /// </summary>
        Email,
        /// <summary>
        /// Sign up with a phone number.
        /// </summary>
        Phone,
    }

    /// <summary>
    /// Which sessions a sign-out revokes.
    /// </summary>
    public enum SignOutScope
    {
        /// <summary>
        /// All of the user's sessions.
        /// </summary>
        [MapTo("global")]
        Global,

        /// <summary>
        /// Only the current session.
        /// </summary>
        [MapTo("local")]
        Local,

        /// <summary>
        /// All of the user's sessions except the current one.
        /// </summary>
        [MapTo("others")]
        Others,
    }
}
