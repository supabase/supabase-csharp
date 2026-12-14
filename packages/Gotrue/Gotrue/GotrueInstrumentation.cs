#region

using System;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http;
using Supabase.Core.Diagnostics;

#endregion

namespace Supabase.Gotrue;

/// <summary>
///     Diagnostics for the GoTrue client, exposed through <see cref="System.Diagnostics" /> so
///     consumers can subscribe with the OpenTelemetry SDK using <see cref="GotrueDiagnostics.SourceName" />
///     (<c>AddSource(...)</c> / <c>AddMeter(...)</c>). Emission is zero-cost when nothing is listening.
///     Telemetry must never carry secrets: URLs are recorded without their query string (GoTrue
///     puts grant types, tokens and API keys there) and no tag may contain a JWT, refresh token,
///     or other credential or PII.
/// </summary>
internal static class GotrueInstrumentation
{

    internal static readonly ActivitySource Source =
        Instrumentation.CreateActivitySource(typeof(GotrueInstrumentation).Assembly, GotrueDiagnostics.SourceName);

    private static readonly Meter Meter =
        Instrumentation.CreateMeter(typeof(GotrueInstrumentation).Assembly, GotrueDiagnostics.SourceName);

    private static readonly HttpClientRequestDuration RequestDuration = HttpClientRequestDuration.On(Meter);

    /// <summary>
    ///     The instrumentation of each attempt of a request: a client span and an <c>http.client.request.duration</c>
    ///     measurement per attempt.
    /// </summary>
    internal static readonly HttpAttemptTelemetry Attempts = new(Source, RequestDuration);

    /// <summary>
    ///     Starts the span of a request, which parents the client span of each attempt and carries the outcome the caller
    ///     sees, tagged per OpenTelemetry HTTP conventions with the sanitized (query-less) URL. Returns null when nothing is
    ///     listening.
    /// </summary>
    internal static Activity? StartCallActivity(HttpMethod method, Uri uri) =>
        Source.StartActivity($"{method.Method} {uri.AbsolutePath}", ActivityKind.Internal)
            .SetHttpRequestTags(method.Method, uri);

    /// <summary>Names of the domain spans emitted for the public GoTrue operations.</summary>
    internal static class Spans
    {
        internal const string SignUp = "gotrue.sign_up";
        internal const string SendMagicLink = "gotrue.send_magic_link";
        internal const string SignInWithIdToken = "gotrue.sign_in.id_token";
        internal const string StartPasskeySignIn = "gotrue.start_passkey_sign_in";
        internal const string SignInWithPasskey = "gotrue.sign_in.passkey";
        internal const string SignInWithWeb3 = "gotrue.sign_in.web3";
        internal const string LinkIdentityWithIdToken = "gotrue.link_identity.id_token";
        internal const string GetUserIdentities = "gotrue.get_user_identities";
        internal const string ListPasskeys = "gotrue.list_passkeys";
        internal const string DeletePasskey = "gotrue.delete_passkey";
        internal const string RenamePasskey = "gotrue.rename_passkey";
        internal const string StartPasskeyRegistration = "gotrue.start_passkey_registration";
        internal const string RegisterPasskey = "gotrue.register_passkey";
        internal const string GetRecoveryCodesStatus = "gotrue.get_recovery_codes_status";
        internal const string GenerateRecoveryCodes = "gotrue.generate_recovery_codes";
        internal const string RegenerateRecoveryCodes = "gotrue.regenerate_recovery_codes";
        internal const string UnenrollRecoveryCodes = "gotrue.unenroll_recovery_codes";
        internal const string GetAuthorizationDetails = "gotrue.get_authorization_details";
        internal const string ApproveAuthorization = "gotrue.approve_authorization";
        internal const string DenyAuthorization = "gotrue.deny_authorization";
        internal const string ListGrants = "gotrue.list_grants";
        internal const string RevokeGrant = "gotrue.revoke_grant";
        internal const string VerifyRecoveryCode = "gotrue.verify_recovery_code";
        internal const string ChallengeWebAuthnFactor = "gotrue.challenge_webauthn_factor";
        internal const string VerifyWebAuthnFactor = "gotrue.verify_webauthn_factor";
        internal const string SignInWithOtp = "gotrue.sign_in.otp";
        internal const string SignIn = "gotrue.sign_in";
        internal const string SignInAnonymously = "gotrue.sign_in.anonymous";
        internal const string VerifyOtp = "gotrue.verify_otp";
        internal const string VerifyTokenHash = "gotrue.verify_token_hash";
        internal const string SignOut = "gotrue.sign_out";
        internal const string UpdateUser = "gotrue.update_user";
        internal const string RefreshSession = "gotrue.refresh_session";
        internal const string SetSession = "gotrue.set_session";
        internal const string RetrieveSession = "gotrue.retrieve_session";
        internal const string ExchangeCode = "gotrue.exchange_code";
        internal const string RefreshToken = "gotrue.refresh_token";
    }

    /// <summary>Keys of the tags set on the domain spans.</summary>
    internal static class Tags
    {
        internal const string SignUpType = "gotrue.sign_up.type";
        internal const string Provider = "gotrue.provider";
        internal const string OtpChannel = "gotrue.otp.channel";
        internal const string SignInType = "gotrue.sign_in.type";
        internal const string SignOutScope = "gotrue.sign_out.scope";
        internal const string Web3Chain = "gotrue.web3.chain";
    }

    /// <summary>Values for the <see cref="Tags.OtpChannel" /> tag.</summary>
    internal static class Channels
    {
        internal const string Email = "email";
        internal const string Phone = "phone";
    }
}