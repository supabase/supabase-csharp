#region

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Supabase.Core.Attributes;
using Supabase.Core.Diagnostics;
using Supabase.Core.Logging;
using Supabase.Gotrue.Claims;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.GenerateRecoveryCodes;
using Supabase.Gotrue.GetAuthorizationDetails;
using Supabase.Gotrue.GetRecoveryCodesStatus;
using Supabase.Gotrue.Interfaces;
using Supabase.Gotrue.ListGrants;
using Supabase.Gotrue.Mfa;
using Supabase.Gotrue.Resend;
using Supabase.Gotrue.Responses;
using Supabase.Gotrue.SignInWithPasskey;
using Supabase.Gotrue.SignInWithWeb3;
using Supabase.Gotrue.SignUp;
using static Supabase.Gotrue.Common.SignOutReason;
using static Supabase.Gotrue.Constants;
using static Supabase.Gotrue.Constants.AuthState;
using static Supabase.Gotrue.Exceptions.FailureHint.Reason;

#endregion

namespace Supabase.Gotrue;

/// <inheritdoc />
public class Client : IGotrueClient<User, Session>
{
    /// <summary>
    ///     The underlying API requests object that sends the requests
    /// </summary>
    private readonly IGotrueApi<User, Session> api;

    /// <summary>
    ///     Handlers for notifications of state changes.
    /// </summary>
    private readonly List<IGotrueClient<User, Session>.AuthEventHandler> authEventHandlers =
        new List<IGotrueClient<User, Session>.AuthEventHandler>();

    /// <summary>
    ///     Gets notifications if there is a failure not visible by exceptions (e.g. background thread refresh failure)
    /// </summary>
#pragma warning disable CS0618 // internal plumbing for the obsolete debug surface, removed together in v8
    private DebugNotification? debugNotification;
#pragma warning restore CS0618

    /// <summary>
    ///     Object called to persist the session (e.g. filesystem or cookie)
    /// </summary>
    private IGotruePersistenceListener<Session>? sessionPersistence;

    /// <summary>
    ///     Guards <see cref="refreshAttempt" /> and the writes to <see cref="CurrentSession" />.
    /// </summary>
    private readonly object refreshGate = new();

    /// <summary>
    ///     Orders persistence writes, so a destroy in flight cannot land after the save that replaced it.
    /// </summary>
    private readonly SerialGate persistenceGate = new();

    /// <summary>
    ///     The running token refresh, shared by concurrent callers. A completed attempt is replaced, never reused.
    /// </summary>
    internal RefreshAttempt? refreshAttempt;

    private object sessionMarker = new();

    /// <summary>
    ///     How long a fetched key set is reused before the server is asked again.
    /// </summary>
    private static readonly TimeSpan JwksTtl = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     Cached public keys, refreshed when no matching key is found.
    /// </summary>
    private JwksCache? jwksCache;

    /// <summary>
    ///     Initializes the GoTrue stateful client.
    ///     You will likely want to at least specify a
    ///     <see cref="ClientOptions.Url"/>.
    ///     Sessions are not automatically retrieved when this object is created.
    ///     If you want to load the session from your persistence store, see <see cref="LoadSession"/>.
    ///     If you want to load/refresh the session, see <see cref="RetrieveSessionAsync"/>.
    ///     For a typical client application, you'll want to load the session from persistence
    ///     and then refresh it. If your application is listening for session changes, a valid
    ///     persisted session raises UserUpdated when it is loaded from disk, and TokenRefreshed
    ///     once the refresh succeeds - neither step raises SignedIn.
    /// </summary>
    /// <param name="options">The server URL, headers, flow type and refresh settings. Defaults to <see cref="ClientOptions" />'s defaults.</param>
    /// <example>
    ///     <code><![CDATA[
    ///     var client = new Supabase.Gotrue.Client(options);
    ///     client.LoadSession();
    ///     await client.RetrieveSessionAsync();
    ///     ]]></code>
    /// </example>
    public Client(ClientOptions? options = null)
    {
        options ??= new ClientOptions();
        this.Options = options;
        this.api = new Api(options.Url, options.Headers, Helpers.ResolveHttpClient(options.HttpClient, options.Proxy), options.Retry)
        {
            TracePropagation = options.TracePropagation,
            Logger = options.Logger,
            TimeProvider = options.TimeProvider
        };
        if (options.AutoRefreshToken)
            this.StartAutoRefresh();
    }

    /// <summary>
    ///     The background token refresh, created by <see cref="StartAutoRefresh" />; <c>null</c> until it first runs.
    /// </summary>
    public TokenRefresh? TokenRefresh { get; private set; }

    /// <inheritdoc />
    [ImplementedCapability("client.session_management.custom_storage")]
    public void SetPersistence(IGotrueSessionPersistence<Session> persistence) =>
        this.sessionPersistence = new PersistenceListener(persistence);

    /// <inheritdoc />
    public ClientOptions Options { get; }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_user")]
    public Task<User?> GetUser(string jwt) => this.api.GetUser(jwt);

    /// <inheritdoc />
    [ImplementedCapability("auth.session.subscribe_auth_events")]
    public void NotifyAuthStateChange(AuthState stateChanged) => this.InvokeStateChangedHandlers(stateChanged);

    /// <inheritdoc />
    public async Task NotifyAuthStateChangeAsync(AuthState stateChanged, CancellationToken cancellationToken = default)
    {
        await this.PersistSessionChangeAsync(stateChanged, cancellationToken).ConfigureAwait(false);
        this.InvokeStateChangedHandlers(stateChanged);
    }

    private async Task PersistSessionChangeAsync(AuthState stateChanged, CancellationToken cancellationToken)
    {
        if (this.sessionPersistence == null)
        {
            return;
        }
        await this.persistenceGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // A SignedOut that finds a session was raced by a sign-in, and must not wipe what that sign-in saved.
            if (stateChanged == SignedOut && this.CurrentSession != null)
            {
                return;
            }
            await this.sessionPersistence.EventHandlerAsync(this, stateChanged, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            this.debugNotification?.Log("Auth State Change Handler Failure", e);
            this.Options.Logger.BackgroundWorkFailed(GotrueDiagnostics.SourceName, "Session persistence handler", e);
        }
        finally
        {
            this.persistenceGate.Release();
        }
    }

    private void InvokeStateChangedHandlers(AuthState stateChanged)
    {
        foreach (var handler in this.authEventHandlers)
        {
            try
            {
                handler.Invoke(this, stateChanged);
            }
            catch (Exception e)
            {
                this.debugNotification?.Log("Auth State Change Handler Failure", e);
                this.Options.Logger.BackgroundWorkFailed(GotrueDiagnostics.SourceName, "Auth state change handler", e);
            }
        }
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_user")]
    public User? CurrentUser => this.CurrentSession?.User;

    /// <inheritdoc />
    [ImplementedCapability("auth.session.subscribe_auth_events")]
    public void AddStateChangedListener(IGotrueClient<User, Session>.AuthEventHandler authEventHandler)
    {
        if (this.authEventHandlers.Contains(authEventHandler))
        {
            return;
        }
        this.authEventHandlers.Add(authEventHandler);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.subscribe_auth_events")]
    public void RemoveStateChangedListener(IGotrueClient<User, Session>.AuthEventHandler authEventHandler)
    {
        if (!this.authEventHandlers.Contains(authEventHandler))
        {
            return;
        }
        this.authEventHandlers.Remove(authEventHandler);
    }

    /// <inheritdoc />
    public void ClearStateChangedListeners() => this.authEventHandlers.Clear();

    /// <inheritdoc />
    public bool Online { get; set; } = true;

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_session")]
    public Session? CurrentSession { get; private set; }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.sign_out_reason")]
    public SignOutReason? SignOutReason { get; private set; }

    /// <inheritdoc />
    [Obsolete("Ignores SignUpOptions.FlowType and SignUpOptions.Channel. Favor SignUpAsync instead, which returns a SignUpState. This member will be removed in v9.")]
    public Task<Session?> SignUp(string email, string password, SignUpOptions? options = null) =>
        this.SignUp(SignUpType.Email, email, password, options);

    /// <inheritdoc />
    [Obsolete("Ignores SignUpOptions.FlowType and SignUpOptions.Channel. Favor SignUpAsync instead, which returns a SignUpState. This member will be removed in v9.")]
    public async Task<Session?> SignUp(SignUpType type, string identifier, string password,
        SignUpOptions? options = null)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignUp);
        activity?.SetTag(GotrueInstrumentation.Tags.SignUpType, type.ToString());
        this.ThrowWhenOffline();
        var session = type switch
        {
            SignUpType.Email => await this.api.SignUpWithEmail(identifier, password, options).ConfigureAwait(false),
            SignUpType.Phone => await this.api.SignUpWithPhone(identifier, password, options).ConfigureAwait(false),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
        if (session?.User?.IsConfirmed == true || session?.User != null && this.Options.AllowUnconfirmedUserSessions)
        {
            await this.UpdateSessionAsync(session).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return this.CurrentSession;
        }
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_up")]
    public async Task<SignUpState> SignUpAsync(SignUpType type, string identifier, string password, SignUpOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignUp);
        activity?.SetTag(GotrueInstrumentation.Tags.SignUpType, type.ToString());
        this.ThrowWhenOffline();
        var signedUp = await this.api.SignUpAsync(type, identifier, password, this.WithClientFlowType(options), cancellationToken).ConfigureAwait(false);
        if (this.SessionToAdopt(signedUp) is not { } session)
        {
            return signedUp;
        }
        await this.UpdateSessionAsync(session, cancellationToken).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(SignedIn, cancellationToken).ConfigureAwait(false);
        return signedUp with { Session = this.CurrentSession };
    }

    private Session? SessionToAdopt(SignUpState signedUp) =>
        signedUp.Session ?? this.PendingUserSession(signedUp.User);

    private Session? PendingUserSession(User? pendingUser) =>
        pendingUser != null && this.Options.AllowUnconfirmedUserSessions ? new Session { User = pendingUser } : null;

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_oauth")]
    [ImplementedCapability("auth.sign_in.sign_in_with_password")]
    public async Task<bool> SignIn(string email, SignInOptions? options = null)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SendMagicLink);
        this.ThrowWhenOffline();
        await this.api.SendMagicLinkEmail(email, options).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_id_token")]
    public async Task<Session?> SignInWithIdToken(Provider provider, string idToken, string? accessToken = null, string? nonce = null,
        string? captchaToken = null)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInWithIdToken);
        activity?.SetTag(GotrueInstrumentation.Tags.Provider, provider.ToString());
        this.ThrowWhenOffline();
        var result = await this.api.SignInWithIdToken(provider, idToken, accessToken, nonce, captchaToken).ConfigureAwait(false);
        await this.UpdateSessionAsync(result).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_otp")]
    public async Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessEmailOptions options)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInWithOtp);
        activity?.SetTag(GotrueInstrumentation.Tags.OtpChannel, GotrueInstrumentation.Channels.Email);
        this.ThrowWhenOffline();
        return await this.api.SignInWithOtp(options.WithDefaultFlowType(this.Options.FlowType)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessPhoneOptions options)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInWithOtp);
        activity?.SetTag(GotrueInstrumentation.Tags.OtpChannel, GotrueInstrumentation.Channels.Phone);
        this.ThrowWhenOffline();
        return await this.api.SignInWithOtp(options).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_otp")]
    public Task<bool> SendMagicLink(string email, SignInOptions? options = null) => this.SignIn(email, options);

    /// <inheritdoc />
    public Task<Session?> SignIn(string email, string password) => this.SignIn(SignInType.Email, email, password);

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_password")]
    public Task<Session?> SignInWithPassword(string email, string password) => this.SignIn(email, password);

    /// <inheritdoc />
    public Task<Session?> SignInWithPassword(SignInType type, string identifier, string password, SignInWithPasswordOptions options)
    {
        if (type == SignInType.RefreshToken)
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
        if (string.IsNullOrEmpty(password))
        {
            throw new GotrueException("Password not provided.", UserBadLogin);
        }
        return this.SignIn(type, identifier, password, options);
    }

    /// <inheritdoc />
    public Task<Session?> SignIn(SignInType type, string identifierOrToken, string? password = null,
        string? scopes = null) => this.SignIn(type, identifierOrToken, password, new SignInWithPasswordOptions());

    private async Task<Session?> SignIn(SignInType type, string identifierOrToken, string? password, SignInWithPasswordOptions options)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignIn);
        activity?.SetTag(GotrueInstrumentation.Tags.SignInType, type.ToString());
        this.ThrowWhenOffline();
        Session? newSession;
        switch (type)
        {
            case SignInType.Email:
                newSession = await this.api.SignInWithEmail(identifierOrToken, password!, options).ConfigureAwait(false);
                await this.UpdateSessionAsync(newSession).ConfigureAwait(false);
                break;
            case SignInType.Phone:
                if (string.IsNullOrEmpty(password))
                {
                    await this.api.SendMobileOTP(identifierOrToken).ConfigureAwait(false);
                    return null;
                }
                newSession = await this.api.SignInWithPhone(identifierOrToken, password!, options).ConfigureAwait(false);
                await this.UpdateSessionAsync(newSession).ConfigureAwait(false);
                break;
            case SignInType.RefreshToken:
                if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
                {
                    throw new GotrueException("Not logged in.", NoSessionFound);
                }
                await this.RefreshToken(this.CurrentSession.AccessToken!, identifierOrToken).ConfigureAwait(false);
                return this.CurrentSession;
            default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }

        // Handle case when a user registers and has not confirmed email (and options do not allow for this), return null for session.
        if (newSession?.User?.IsConfirmed != true &&
            (newSession?.User == null || !this.Options.AllowUnconfirmedUserSessions))
        {
            return null;
        }
        await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
        return this.CurrentSession;
    }

    /// <inheritdoc />
    public async Task<ProviderAuthState> SignIn(Provider provider, SignInOptions? options = null)
    {
        this.ThrowWhenOffline();
        return this.api.GetUriForProvider(provider, this.WithClientFlowType(options));
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_sso")]
    public async Task<SSOResponse?> SignInWithSSO(Guid providerId, SignInWithSSOOptions? options = null)
    {
        this.ThrowWhenOffline();
        return await this.api.SignInWithSSO(providerId, this.WithClientFlowType(options)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<SSOResponse?> SignInWithSSO(string domain, SignInWithSSOOptions? options = null)
    {
        this.ThrowWhenOffline();
        return await this.api.SignInWithSSO(domain, this.WithClientFlowType(options)).ConfigureAwait(false);
    }

    private TOptions WithClientFlowType<TOptions>(TOptions? options) where TOptions : SignInOptions, new() =>
        (TOptions) (options ?? new TOptions()).WithDefaultFlowType(this.Options.FlowType);

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_anonymously")]
    public async Task<Session?> SignInAnonymously(SignInAnonymouslyOptions? options = null)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInAnonymously);
        this.ThrowWhenOffline();
        var newSession = await this.api.SignInAnonymously(options).ConfigureAwait(false);
        await this.UpdateSessionAsync(newSession).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
        return this.CurrentSession;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.verify_otp")]
    public async Task<Session?> VerifyOTP(string phone, string token, MobileOtpType type = MobileOtpType.SMS)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.VerifyOtp);
        activity?.SetTag(GotrueInstrumentation.Tags.OtpChannel, GotrueInstrumentation.Channels.Phone);
        this.ThrowWhenOffline();
        var session = await this.api.VerifyMobileOTP(phone, token, type).ConfigureAwait(false);
        if (session?.AccessToken != null)
        {
            await this.UpdateSessionAsync(session).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return session;
        }
        return null;
    }

    /// <inheritdoc />
    public async Task<Session?> VerifyOTP(string email, string token, EmailOtpType type = EmailOtpType.MagicLink)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.VerifyOtp);
        activity?.SetTag(GotrueInstrumentation.Tags.OtpChannel, GotrueInstrumentation.Channels.Email);
        this.ThrowWhenOffline();
        var session = await this.api.VerifyEmailOTP(email, token, type).ConfigureAwait(false);
        if (session?.AccessToken != null)
        {
            await this.UpdateSessionAsync(session).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return session;
        }
        return null;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.verify_otp")]
    public async Task<Session?> VerifyTokenHash(string tokenHash, EmailOtpType type = EmailOtpType.Email)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.VerifyTokenHash);
        this.ThrowWhenOffline();
        var session = await this.api.VerifyTokenHash(tokenHash, type).ConfigureAwait(false);
        if (session?.AccessToken != null)
        {
            await this.UpdateSessionAsync(session).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return session;
        }
        return null;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.identities.link_identity")]
    public Task<ProviderAuthState> LinkIdentity(Provider provider, SignInOptions options)
    {
        this.ThrowWhenOffline();
        if (this.CurrentSession == null || this.CurrentUser == null)
        {
            throw new GotrueException("A valid session is required.", NoSessionFound);
        }
        var resolved = this.WithClientFlowType(options);
        if (resolved.FlowType != OAuthFlowType.PKCE)
        {
            throw new GotrueException("PKCE flow type is required for this action.", InvalidFlowType);
        }
        return this.api.LinkIdentity(this.CurrentSession.AccessToken!, provider, resolved);
    }

    /// <inheritdoc />
    public async Task<Session?> LinkIdentityWithIdToken(LinkIdentityWithIdTokenOptions options)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.LinkIdentityWithIdToken);
        activity?.SetTag(GotrueInstrumentation.Tags.Provider, options.Provider.ToString());
        this.ThrowWhenOffline();
        var (markerAtStart, session) = this.CaptureSession();
        if (session?.User == null)
        {
            throw new GotrueException("A valid session is required.", NoSessionFound);
        }
        var result = await this.api.LinkIdentityWithIdToken(session.AccessToken!, options).ConfigureAwait(false);
        if (result?.AccessToken != null)
        {
            await this.ContinueSessionAsync(result, markerAtStart, SignedIn).ConfigureAwait(false);
        }
        return result;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.identities.unlink_identity")]
    public Task<bool> UnlinkIdentity(UserIdentity userIdentity)
    {
        this.ThrowWhenOffline();
        if (this.CurrentSession == null || this.CurrentUser == null)
        {
            throw new GotrueException("A valid session is required.", NoSessionFound);
        }
        return this.api.UnlinkIdentity(this.CurrentSession.AccessToken!, userIdentity);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.identities.list_identities")]
    public async Task<IReadOnlyList<UserIdentity>> GetUserIdentitiesAsync(CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.GetUserIdentities);
        this.ThrowWhenOffline();
        var accessToken = this.RetrieveAccessTokenOrThrow();
        var user = await this.api.GetUserAsync(accessToken, cancellationToken).ConfigureAwait(false);
        return user?.Identities ?? new List<UserIdentity>();
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.list_passkeys")]
    public Task<IReadOnlyList<Passkey>> ListPasskeysAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.ListPasskeys, accessToken => this.api.ListPasskeysAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.delete_passkey")]
    public Task DeletePasskeyAsync(Guid passkeyId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.DeletePasskey, accessToken => this.api.DeletePasskeyAsync(accessToken, passkeyId, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.update_passkey")]
    public Task<Passkey> RenamePasskeyAsync(Guid passkeyId, string friendlyName, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.RenamePasskey, accessToken => this.api.RenamePasskeyAsync(accessToken, passkeyId, friendlyName, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.register_passkey")]
    public Task<PasskeyChallenge> StartPasskeyRegistrationAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.StartPasskeyRegistration, accessToken => this.api.StartPasskeyRegistrationAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.register_passkey")]
    public Task<Passkey> RegisterPasskeyAsync(Guid challengeId, JsonElement credential, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.RegisterPasskey, accessToken => this.api.RegisterPasskeyAsync(accessToken, challengeId, credential, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.sign_in_with_passkey")]
    public async Task<PasskeyChallenge> StartPasskeySignInAsync(SignInWithPasskeyOptions? options = null, CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.StartPasskeySignIn);
        this.ThrowWhenOffline();
        return await this.api.StartPasskeySignInAsync(options, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey.sign_in_with_passkey")]
    public async Task<Session> SignInWithPasskeyAsync(Guid challengeId, JsonElement credential, CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInWithPasskey);
        this.ThrowWhenOffline();
        var session = await this.api.SignInWithPasskeyAsync(challengeId, credential, cancellationToken).ConfigureAwait(false);
        await this.UpdateSessionAsync(session, cancellationToken).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(SignedIn, cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.sign_in_with_web3")]
    public async Task<Session> SignInWithWeb3Async(Web3Credentials credentials, SignInWithWeb3Options? options = null, CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignInWithWeb3);
        activity?.SetTag(GotrueInstrumentation.Tags.Web3Chain, credentials.Chain);
        this.ThrowWhenOffline();
        var session = await this.api.SignInWithWeb3Async(credentials, options, cancellationToken).ConfigureAwait(false);
        await this.UpdateSessionAsync(session, cancellationToken).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(SignedIn, cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.sign_out")]
    public async Task SignOut(SignOutScope scope = SignOutScope.Global)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SignOut);
        activity?.SetTag(GotrueInstrumentation.Tags.SignOutScope, scope.ToString());
        switch (scope)
        {
            case SignOutScope.Global:
                await this.SignOutEverywhereAsync().ConfigureAwait(false);
                break;
            case SignOutScope.Local:
                await this.SignOutThisDeviceAsync().ConfigureAwait(false);
                break;
            default:
                await this.RevokeSessionsAsync(scope).ConfigureAwait(false);
                break;
        }
    }

    private async Task SignOutEverywhereAsync()
    {
        await this.RevokeSessionsUnlessUserIsGoneAsync().ConfigureAwait(false);
        await this.EndSessionAsync(UserInitiated).ConfigureAwait(false);
    }

    private async Task RevokeSessionsUnlessUserIsGoneAsync()
    {
        try
        {
            await this.RevokeSessionsAsync(SignOutScope.Global).ConfigureAwait(false);
        }
        catch (GotrueException ex) when (ex.Reason == UserNotFound)
        {
        }
    }

    private async Task SignOutThisDeviceAsync()
    {
        try
        {
            await this.RevokeSessionsAsync(SignOutScope.Local).ConfigureAwait(false);
        }
        finally
        {
            await this.EndSessionAsync(UserInitiated).ConfigureAwait(false);
        }
    }

    private async Task RevokeSessionsAsync(SignOutScope scope)
    {
        if (this.CurrentSession?.AccessToken is { } accessToken)
        {
            await this.api.SignOut(accessToken, scope).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.update_user")]
    public async Task<User?> Update(UserAttributes attributes)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.UpdateUser);
        var session = this.CurrentSession;
        if (session == null || string.IsNullOrEmpty(session.AccessToken))
        {
            throw new GotrueException("Not Logged in.");
        }
        this.ThrowWhenOffline();
        var result = await this.api.UpdateUser(session.AccessToken!, attributes).ConfigureAwait(false);
        // The session may have refreshed meanwhile, so the update lands on the current one if it is still this user's.
        var current = this.CurrentSession;
        if (current == null || current.User?.Id != result?.Id)
        {
            return result;
        }
        current.User = result;
        await this.NotifyAuthStateChangeAsync(UserUpdated).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.reauthenticate")]
    public async Task<bool> Reauthenticate()
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        var response = await this.api.Reauthenticate(this.CurrentSession.AccessToken!).ConfigureAwait(false);
        return response.ResponseMessage?.IsSuccessStatusCode ?? false;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.send_password_reset_email")]
    public async Task<bool> ResetPasswordForEmail(string email)
    {
        var result = await this.api.ResetPasswordForEmail(email).ConfigureAwait(false);
        result.ResponseMessage?.EnsureSuccessStatusCode();
        return true;
    }

    /// <inheritdoc />
    public async Task<ResetPasswordForEmailState> ResetPasswordForEmail(ResetPasswordForEmailOptions options)
    {
        var state = await this.api.ResetPasswordForEmail(options.WithDefaultFlowType(this.Options.FlowType)).ConfigureAwait(false);
        return state;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.refresh_session")]
    public async Task<Session?> RefreshSession()
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.RefreshSession);
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        await this.RefreshToken().ConfigureAwait(false);
        var session = this.CurrentSession;
        if (session == null)
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        session.User = await this.api.GetUser(session.AccessToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.set_session")]
    public async Task<Session> SetSession(string accessToken, string refreshToken, bool forceAccessTokenRefresh = false)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.SetSession);
        if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(refreshToken))
        {
            throw new GotrueException("`accessToken` and `refreshToken` cannot be empty.", NoSessionFound);
        }
        var token = DecodedJwt.Read(accessToken);
        if (token.ExpiresAt is not { } expiresAt)
        {
            throw new GotrueException("`accessToken`'s payload was of an unknown structure.", NoSessionFound);
        }
        if (expiresAt < DateTime.UtcNow || forceAccessTokenRefresh)
        {
            var result = await this.api.RefreshAccessToken(accessToken, refreshToken).ConfigureAwait(false);
            if (result == null || string.IsNullOrEmpty(result.AccessToken))
            {
                throw new GotrueException("Could not generate a session given the provided parameters.", NoSessionFound);
            }
            this.SetCurrentSession(result);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return result;
        }
        var iat = token.IssuedAt ?? DateTime.MinValue;
        var expiresIn = (long) (expiresAt - iat).TotalSeconds;
        var session = new Session
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            TokenType = "bearer",
            ExpiresIn = expiresIn,
        };
        // Installed before the user is fetched, so a refresh meanwhile moves to these tokens instead of spending them.
        this.SetCurrentSession(session);
        try
        {
            session.User = await this.api.GetUser(accessToken).ConfigureAwait(false);
        }
        catch
        {
            // Nothing was announced yet, so the failed install just goes away.
            this.TryReplaceSession(null, refreshToken);
            throw;
        }
        await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [NotApplicableCapability("client.authentication_integration.session_url_detection", "Redirect detection is browser-only: supabase-js reads the current page URL (window.location), which a .NET process does not have. .NET apps receive the OAuth callback through their own route, WebAuthenticator or NavigationManager and pass the callback URI explicitly to GetSessionFromUrl(Uri), or the code to ExchangeCodeForSession(verifier, code) for PKCE.")]
    public async Task<Session?> GetSessionFromUrl(Uri uri, bool storeSession = true)
    {
        var query = string.IsNullOrEmpty(uri.Fragment)
            ? HttpUtility.ParseQueryString(uri.Query)
            : HttpUtility.ParseQueryString('?' + uri.Fragment.TrimStart('#'));
        var errorDescription = query.Get("error_description");
        if (!string.IsNullOrEmpty(errorDescription))
        {
            throw new GotrueException(errorDescription, BadSessionUrl);
        }
        var accessToken = query.Get("access_token");
        if (string.IsNullOrEmpty(accessToken))
        {
            throw new GotrueException("No access_token detected.", BadSessionUrl);
        }
        var expiresIn = query.Get("expires_in");
        if (string.IsNullOrEmpty(expiresIn))
        {
            throw new GotrueException("No expires_in detected.", BadSessionUrl);
        }
        var refreshToken = query.Get("refresh_token");
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw new GotrueException("No refresh_token detected.", BadSessionUrl);
        }
        var tokenType = query.Get("token_type");
        if (string.IsNullOrEmpty(tokenType))
        {
            throw new GotrueException("No token_type detected.", BadSessionUrl);
        }
        var user = await this.api.GetUser(accessToken).ConfigureAwait(false);
        var session = new Session
        {
            AccessToken = accessToken,
            ExpiresIn = long.Parse(expiresIn),
            RefreshToken = refreshToken,
            TokenType = tokenType,
            User = user,
        };
        if (storeSession)
        {
            await this.UpdateSessionAsync(session).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            if (query.Get("type") == "recovery")
            {
                await this.NotifyAuthStateChangeAsync(PasswordRecovery).ConfigureAwait(false);
            }
        }
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_session")]
    public async Task<Session?> RetrieveSessionAsync()
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.RetrieveSession);

        // No session, so just return.
        if (this.CurrentSession == null)
        {
            return null;
        }

        // We can't refresh the token offline, so return the session as loaded.
        if (!this.Online)
        {
            return this.CurrentSession;
        }

        // We have a session, and hasn't expired, and we seem to be online. Let's try to refresh it.
        if (this.Options.AutoRefreshToken && this.CurrentSession?.RefreshToken != null)
        {
            try
            {
                await this.RefreshToken().ConfigureAwait(false);
                return this.CurrentSession;
            }
            catch (GotrueException e) when (IsDefinitiveRefreshRejection(e))
            {
                // RefreshToken destroyed the session, unless it was replaced mid-flight.
                activity.SetFailure(e);
                return this.CurrentSession;
            }
            catch (Exception e)
            {
                // Anything else is treated as transient - keep the session so the next refresh can retry.
                // Never log the session itself here - it contains the access and refresh tokens.
                this.debugNotification?.Log($"Failed to refresh token ({e.Message})", e);
                this.Options.Logger.BackgroundWorkFailed(GotrueDiagnostics.SourceName, "Token refresh", e);
                activity.SetFailure(e);
                return this.CurrentSession;
            }
        }
        return this.CurrentSession;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.exchange_code_for_session")]
    [ImplementedCapability("auth.sign_in.concurrent_pkce_flows", "The SDK never stores a code verifier: every PKCE-starting call returns its own verifier and ExchangeCodeForSession takes it explicitly, so concurrent flows cannot overwrite each other and no flow id is needed.")]
    public async Task<Session?> ExchangeCodeForSession(string codeVerifier, string authCode)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.ExchangeCode);
        var result = await this.api.ExchangeCodeForSession(codeVerifier, authCode).ConfigureAwait(false);
        if (result != null)
        {
            await this.UpdateSessionAsync(result).ConfigureAwait(false);
            await this.NotifyAuthStateChangeAsync(SignedIn).ConfigureAwait(false);
            return this.CurrentSession;
        }
        return null;
    }

    /// <inheritdoc />
    public Func<Dictionary<string, string>>? GetHeaders
    {
        get => this.api.GetHeaders;
        set => this.api.GetHeaders = value;
    }

    /// <inheritdoc />
    [Obsolete("The debug listener is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.gotrue\". This member will be removed in v8.")]
    public void AddDebugListener(Action<string, Exception?> listener)
    {
#pragma warning disable CS0618 // internal plumbing for the obsolete debug surface, removed together in v8
        this.debugNotification ??= new DebugNotification();
#pragma warning restore CS0618
        this.debugNotification.AddDebugListener(listener);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.refresh_session")]
    public Task RefreshToken(string accessToken, string refreshToken) =>
        this.RefreshSuppliedSession([accessToken, refreshToken], refreshToken,
            () => this.api.RefreshAccessToken(accessToken, refreshToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.session.refresh_session")]
    public Task RefreshToken(string refreshToken) =>
        this.RefreshSuppliedSession([refreshToken], refreshToken,
            () => this.api.RefreshAccessToken(refreshToken));

    private async Task RefreshSuppliedSession(IReadOnlyList<string> suppliedTokens, string refreshToken,
        Func<Task<Session?>> exchangeRefreshToken)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.RefreshToken);
        this.ThrowWhenOffline();
        if (suppliedTokens.Any(string.IsNullOrEmpty))
        {
            throw new GotrueException("No token provided", NoSessionFound);
        }
        try
        {
            var result = await exchangeRefreshToken().ConfigureAwait(false);
            if (result == null || string.IsNullOrEmpty(result.AccessToken))
            {
                throw new GotrueException("Could not refresh token from provided session.", NoSessionFound);
            }
            this.SetCurrentSession(result);
            await this.NotifyAuthStateChangeAsync(TokenRefreshed).ConfigureAwait(false);
        }
        catch (GotrueException ex) when (IsDefinitiveRefreshRejection(ex))
        {
            activity.SetFailure(ex);
            await this.ClearRejectedSessionAsync(refreshToken).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            activity.SetFailure(ex);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task RefreshToken()
    {
        this.ThrowWhenOffline();
        Task attempt;
        TaskCompletionSource<Task>? start = null;
        string? accessToken = null, refreshToken = null;
        // Refresh tokens are single-use, and startup can race the auto-refresh timer here - so callers share the in-flight attempt.
        // The session is read and the attempt registered under one hold of the gate, so a sign-out cannot interleave.
        lock (this.refreshGate)
        {
            var session = this.CurrentSession;
            if (session == null || string.IsNullOrEmpty(session.AccessToken) || string.IsNullOrEmpty(session.RefreshToken))
            {
                throw new GotrueException("No current session.", NoSessionFound);
            }
            if (this.refreshAttempt is { Refresh.IsCompleted: false } current && current.Token == session.RefreshToken)
            {
                attempt = current.Refresh;
            }
            else
            {
                // Registered here but started below, once the gate is released: app code must never run under it.
                // Starting it after the lock rather than yielding inside it keeps the refresh off the thread pool,
                // which single-threaded hosts (Unity WebGL) don't have.
                start = new TaskCompletionSource<Task>();
                attempt = start.Task.Unwrap();
                accessToken = session.AccessToken;
                refreshToken = session.RefreshToken;
                this.refreshAttempt = new RefreshAttempt(session.RefreshToken!, attempt);
            }
        }
        start?.SetResult(this.RefreshCurrentSession(accessToken!, refreshToken!));
        try
        {
            await attempt.ConfigureAwait(false);
        }
        finally
        {
            // Only this attempt's own registration is cleared, so a later attempt is never deregistered.
            lock (this.refreshGate)
            {
                if (ReferenceEquals(this.refreshAttempt?.Refresh, attempt))
                {
                    this.refreshAttempt = null;
                }
            }
        }
    }

    private async Task RefreshCurrentSession(string accessToken, string refreshToken)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.RefreshToken);
        try
        {
            var result = await this.api.RefreshAccessToken(accessToken, refreshToken).ConfigureAwait(false);
            if (result == null || string.IsNullOrEmpty(result.AccessToken))
            {
                throw new GotrueException("Could not refresh token from provided session.", NoSessionFound);
            }
            // The session was replaced while this call was in flight, so the result is the previous user's.
            if (!this.TryReplaceSession(result, refreshToken))
            {
                return;
            }
            await this.NotifyAuthStateChangeAsync(TokenRefreshed).ConfigureAwait(false);
        }
        catch (GotrueException ex) when (IsDefinitiveRefreshRejection(ex))
        {
            activity.SetFailure(ex);
            await this.ClearRejectedSessionAsync(refreshToken).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            // The auto-refresh timer swallows this exception, so mark the span failed to keep it in traces.
            activity.SetFailure(ex);
            throw;
        }
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_session")]
    public void LoadSession()
    {
        if (this.sessionPersistence == null)
        {
            return;
        }
        var before = this.CurrentSession;
        Session? session;
        try
        {
            session = this.sessionPersistence.Persistence.LoadSession();
        }
        catch (Exception e)
        {
            this.debugNotification?.Log($"Failed to load the persisted session ({e.Message})", e);
            this.Options.Logger.BackgroundWorkFailed(GotrueDiagnostics.SourceName, "Session load", e);
            return;
        }
        this.ApplyLoadedSession(before, session);
    }

    /// <inheritdoc />
    public async Task LoadSessionAsync(CancellationToken cancellationToken = default)
    {
        if (this.sessionPersistence == null)
        {
            return;
        }
        var before = this.CurrentSession;
        Session? session;
        try
        {
            session = await this.sessionPersistence.Persistence.LoadSessionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            this.debugNotification?.Log($"Failed to load the persisted session ({e.Message})", e);
            this.Options.Logger.BackgroundWorkFailed(GotrueDiagnostics.SourceName, "Session load", e);
            return;
        }
        this.ApplyLoadedSession(before, session);
    }

    private void ApplyLoadedSession(Session? before, Session? loaded)
    {
        var coldStartWithNothingToRestore = loaded == null && before == null;
        var signInRacedTheLoad = !ReferenceEquals(this.CurrentSession, before);
        if (coldStartWithNothingToRestore || signInRacedTheLoad)
        {
            return;
        }
        if (this.SetCurrentSession(loaded, SignOutReasonOnRestore(loaded)) is { } stateChanged)
        {
            this.NotifyAuthStateChange(stateChanged);
        }
    }

    private static SignOutReason? SignOutReasonOnRestore(Session? loaded) => loaded == null ? SessionMissing : null;

    /// <inheritdoc />
    public Task<Settings?> Settings()
    {
        if (!this.Online)
        {
            return Task.FromResult<Settings?>(null);
        }
        return this.api.Settings();
    }

    /// <inheritdoc />
    public void Debug(string message, Exception? e = null) => this.debugNotification?.Log(message, e);

    /// <inheritdoc />
    public void Shutdown() => this.NotifyAuthStateChange(AuthState.Shutdown);

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.resend_confirmation")]
    public Task<BaseResponse> Resend(ResendParameters resendParameters) => this.api.Resend(resendParameters);

    /// <inheritdoc />
    [ImplementedCapability("auth.sign_in.resend_confirmation")]
    public Task<ResendState> Resend(ResendParameters resendParameters, OAuthFlowType flowType) => this.api.Resend(resendParameters, flowType);

    /// <inheritdoc />
    [ImplementedCapability("auth.session.auto_refresh")]
    public void StartAutoRefresh()
    {
        this.TokenRefresh ??= new TokenRefresh(this) { Logger = this.Options.Logger };
        this.AddStateChangedListener(this.TokenRefresh.ManageAutoRefresh);
        this.TokenRefresh.Start();
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.session.auto_refresh")]
    public void StopAutoRefresh() => this.TokenRefresh?.Stop();

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.enroll")]
    public async Task<MfaEnrollResponse?> Enroll(MfaEnrollParams mfaEnrollParams)
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        return await this.api.Enroll(this.CurrentSession.AccessToken, mfaEnrollParams).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.challenge")]
    public async Task<MfaChallengeResponse?> Challenge(MfaChallengeParams mfaChallengeParams)
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        return await this.api.Challenge(this.CurrentSession.AccessToken, mfaChallengeParams).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.verify")]
    public async Task<Session?> Verify(MfaVerifyParams mfaVerifyParams)
    {
        var (markerAtStart, signedIn) = this.CaptureSession();
        if (string.IsNullOrEmpty(signedIn?.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        var result = await this.api.Verify(signedIn!.AccessToken!, mfaVerifyParams).ConfigureAwait(false);
        if (result == null || string.IsNullOrEmpty(result.AccessToken))
        {
            throw new GotrueException("Could not verify MFA.", MfaChallengeUnverified);
        }
        var session = new Session
        {
            AccessToken = result.AccessToken,
            RefreshToken = result.RefreshToken,
            TokenType = "bearer",
            ExpiresIn = result.ExpiresIn,
            User = result.User,
        };
        await this.ContinueSessionAsync(session, markerAtStart, MfaChallengeVerified).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.challenge_and_verify")]
    public async Task<Session?> ChallengeAndVerify(MfaChallengeAndVerifyParams mfaChallengeAndVerifyParams)
    {
        var (markerAtStart, signedIn) = this.CaptureSession();
        if (string.IsNullOrEmpty(signedIn?.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        var accessToken = signedIn!.AccessToken!;
        var challengeResponse = await this.api.Challenge(accessToken, new MfaChallengeParams
        {
            FactorId = mfaChallengeAndVerifyParams.FactorId,
        }).ConfigureAwait(false);
        if (challengeResponse == null)
        {
            return null;
        }
        var result = await this.api.Verify(accessToken, new MfaVerifyParams
        {
            FactorId = mfaChallengeAndVerifyParams.FactorId,
            Code = mfaChallengeAndVerifyParams.Code,
            ChallengeId = challengeResponse.Id,
        }).ConfigureAwait(false);
        if (result == null || string.IsNullOrEmpty(result.AccessToken))
        {
            throw new GotrueException("Could not verify MFA.", MfaChallengeUnverified);
        }
        var session = new Session
        {
            AccessToken = result.AccessToken,
            RefreshToken = result.RefreshToken,
            TokenType = "bearer",
            ExpiresIn = result.ExpiresIn,
            User = result.User,
        };
        await this.ContinueSessionAsync(session, markerAtStart, MfaChallengeVerified).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.unenroll")]
    public async Task<MfaUnenrollResponse?> Unenroll(MfaUnenrollParams mfaUnenrollParams)
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        this.ThrowWhenOffline();
        return await this.api.Unenroll(this.CurrentSession.AccessToken, mfaUnenrollParams).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.challenge")]
    public Task<WebAuthnFactorChallenge> ChallengeWebAuthnFactorAsync(string factorId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.ChallengeWebAuthnFactor, accessToken => this.api.ChallengeWebAuthnFactorAsync(accessToken, factorId, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.verify")]
    public Task<Session> VerifyWebAuthnFactorAsync(string factorId, WebAuthnFactorChallenge challenge, JsonElement credential, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.VerifyWebAuthnFactor, async (accessToken, markerAtStart) =>
        {
            var verified = await this.api.VerifyWebAuthnFactorAsync(accessToken, factorId, challenge, credential, cancellationToken).ConfigureAwait(false);
            return await this.AdoptVerifiedSessionAsync(verified, markerAtStart, cancellationToken).ConfigureAwait(false);
        });

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.list_factors")]
    public Task<MfaListFactorsResponse?> ListFactors()
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        return Task.FromResult<MfaListFactorsResponse?>(MfaListFactorsResponse.Of(this.CurrentSession.User!.Factors));
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa.get_authenticator_assurance_level")]
    public Task<MfaGetAuthenticatorAssuranceLevelResponse?> GetAuthenticatorAssuranceLevel()
    {
        if (this.CurrentSession == null || string.IsNullOrEmpty(this.CurrentSession.AccessToken))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        var token = DecodedJwt.Read(this.CurrentSession.AccessToken);
        if (token.ExpiresAt == null)
        {
            throw new GotrueException("`accessToken`'s payload was of an unknown structure.", NoSessionFound);
        }
        AuthenticatorAssuranceLevel? currentLevel = Enum.TryParse(token.ClaimText("aal"), out AuthenticatorAssuranceLevel parsedLevel) ? parsedLevel : null;
        var nextLevel = currentLevel;
        var verifiedFactors = this.CurrentSession.User!.Factors?.Where(factor => factor.Status == "verified").ToList() ?? new List<Factor>();
        if (verifiedFactors.Count > 0)
        {
            nextLevel = AuthenticatorAssuranceLevel.aal2;
        }
        var currentAuthenticationMethods = token.AuthenticationMethods.Select(x => JsonSerializer.Deserialize<AmrEntry>(x, Helpers.SerializerOptions));
        var response = new MfaGetAuthenticatorAssuranceLevelResponse
        {
            CurrentLevel = currentLevel,
            NextLevel = nextLevel,
            CurrentAuthenticationMethods = currentAuthenticationMethods.ToArray(),
        };
        return Task.FromResult(response);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa_recovery_codes.get_status")]
    public Task<RecoveryCodesStatus?> GetRecoveryCodesStatusAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.GetRecoveryCodesStatus, accessToken => this.api.GetRecoveryCodesStatusAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa_recovery_codes.generate")]
    public Task<RecoveryCodes> GenerateRecoveryCodesAsync(GenerateRecoveryCodesOptions? options = null, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.GenerateRecoveryCodes, accessToken => this.api.GenerateRecoveryCodesAsync(accessToken, options, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa_recovery_codes.regenerate")]
    public Task<RecoveryCodes> RegenerateRecoveryCodesAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.RegenerateRecoveryCodes, accessToken => this.api.RegenerateRecoveryCodesAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa_recovery_codes.verify")]
    public async Task<Session> VerifyRecoveryCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(GotrueInstrumentation.Spans.VerifyRecoveryCode);
        RequireRecoveryCode(code);
        this.ThrowWhenOffline();
        var (markerAtStart, session) = this.CaptureSession();
        var accessToken = AccessTokenOrThrow(session);
        var verified = await this.api.VerifyRecoveryCodeAsync(accessToken, code, cancellationToken).ConfigureAwait(false);
        return await this.AdoptVerifiedSessionAsync(verified, markerAtStart, cancellationToken).ConfigureAwait(false);
    }

    private static void RequireRecoveryCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ArgumentException("A recovery code is required.", nameof(code));
        }
    }

    private static Session RequireVerifiedSession(Session? verified) =>
        string.IsNullOrEmpty(verified?.AccessToken) ? throw new GotrueException("Could not verify MFA.", MfaChallengeUnverified) : verified!;

    private async Task<Session> AdoptVerifiedSessionAsync(Session? verified, object markerAtStart, CancellationToken cancellationToken)
    {
        var session = RequireVerifiedSession(verified);
        await this.ContinueSessionAsync(session, markerAtStart, MfaChallengeVerified, cancellationToken).ConfigureAwait(false);
        return session;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.mfa_recovery_codes.unenroll")]
    public Task UnenrollRecoveryCodesAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.UnenrollRecoveryCodes, accessToken => this.api.UnenrollRecoveryCodesAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.session.get_claims")]
    public async Task<GetClaimsResponse> GetClaimsAsync(string? jwt = null, GetClaimsOptions? options = null, CancellationToken cancellationToken = default)
    {
        var token = jwt ?? this.CurrentSession?.AccessToken;
        if (string.IsNullOrEmpty(token))
        {
            throw new GotrueException("Not Logged in.", NoSessionFound);
        }
        var decoded = JwtVerification.Decode(token);
        if (options?.AllowExpired != true)
        {
            JwtVerification.ValidateExpiry(decoded);
        }
        var key = await this.FindSigningKeyAsync(decoded.Alg, decoded.Kid, options?.Jwks, cancellationToken).ConfigureAwait(false);
        if (key == null)
        {
            await this.api.GetUserAsync(token, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            JwtVerification.VerifySignature(decoded, key);
        }
        return JwtVerification.BuildResponse(decoded);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_server.get_authorization_details")]
    public Task<OAuthAuthorizationResponse> GetAuthorizationDetailsAsync(string authorizationId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.GetAuthorizationDetails, accessToken => this.api.GetAuthorizationDetailsAsync(accessToken, authorizationId, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_server.approve_authorization")]
    public Task<OAuthRedirect> ApproveAuthorizationAsync(string authorizationId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.ApproveAuthorization, accessToken => this.api.ApproveAuthorizationAsync(accessToken, authorizationId, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_server.deny_authorization")]
    public Task<OAuthRedirect> DenyAuthorizationAsync(string authorizationId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.DenyAuthorization, accessToken => this.api.DenyAuthorizationAsync(accessToken, authorizationId, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_server.list_grants")]
    public Task<IReadOnlyList<OAuthGrant>> ListGrantsAsync(CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.ListGrants, accessToken => this.api.ListGrantsAsync(accessToken, cancellationToken));

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_server.revoke_grant")]
    public Task RevokeGrantAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        this.AsSignedInUserAsync(GotrueInstrumentation.Spans.RevokeGrant, accessToken => this.api.RevokeGrantAsync(accessToken, clientId, cancellationToken));

    /// <summary>
    ///     Finds a matching public key, or returns null to use server verification.
    /// </summary>
    private async Task<Jwk?> FindSigningKeyAsync(string? alg, string? kid, Jwks? suppliedKeys, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(kid) || !JwtVerification.CanVerify(alg))
        {
            return null;
        }
        Jwk? Match(Jwks? keys) => keys?.Keys?.FirstOrDefault(jwk => jwk?.Kid == kid);
        var cachedKeys = this.jwksCache is { } cached && cached.FetchedAt + JwksTtl > DateTime.UtcNow
            ? cached.Jwks
            : null;
        var matchingKey = Match(suppliedKeys) ?? Match(cachedKeys);
        if (matchingKey != null)
        {
            return matchingKey;
        }
        var fetched = await this.api.GetJwksAsync(cancellationToken).ConfigureAwait(false);
        if (fetched != null)
        {
            this.jwksCache = new JwksCache(fetched, DateTime.UtcNow);
        }
        return Match(fetched);
    }

    private async Task<T> AsSignedInUserAsync<T>(string span, Func<string, Task<T>> call)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(span);
        this.ThrowWhenOffline();
        return await call(this.RetrieveAccessTokenOrThrow()).ConfigureAwait(false);
    }

    // Hands the call the marker read together with the token, so its answer can be adopted only for that session.
    private async Task<T> AsSignedInUserAsync<T>(string span, Func<string, object, Task<T>> call)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(span);
        this.ThrowWhenOffline();
        var (marker, session) = this.CaptureSession();
        return await call(AccessTokenOrThrow(session), marker).ConfigureAwait(false);
    }

    private async Task AsSignedInUserAsync(string span, Func<string, Task> call)
    {
        using var activity = GotrueInstrumentation.Source.StartActivity(span);
        this.ThrowWhenOffline();
        await call(this.RetrieveAccessTokenOrThrow()).ConfigureAwait(false);
    }

    private void ThrowWhenOffline()
    {
        if (!this.Online)
        {
            throw new GotrueException("Only supported when online", Offline);
        }
    }

    private string RetrieveAccessTokenOrThrow() => AccessTokenOrThrow(this.CurrentSession);

    private static string AccessTokenOrThrow(Session? session) =>
        session?.AccessToken ?? throw new GotrueException("A valid session is required.", NoSessionFound);

    private AuthState? SetCurrentSession(Session? session) => this.SetCurrentSession(session, null);

    private AuthState? SetCurrentSession(Session? session, SignOutReason? reason)
    {
        lock (this.refreshGate)
        {
            this.sessionMarker = new object();
            return this.WriteSession(session, reason);
        }
    }

    // Callers hold refreshGate.
    private AuthState? WriteSession(Session? session, SignOutReason? reason)
    {
        var dirty = this.CurrentSession != session;
        this.CurrentSession = session;
        this.SignOutReason = reason;
        if (session == null)
        {
            // The session and the in-flight attempt clear together, so a concurrent RefreshToken cannot see one without the other.
            this.refreshAttempt = null;
            return SignedOut;
        }
        return dirty ? UserUpdated : null;
    }

    // The marker and the session are read together, so a sign-in halfway through cannot pair its marker with the old token.
    private (object Marker, Session? Session) CaptureSession()
    {
        lock (this.refreshGate)
        {
            return (this.sessionMarker, this.CurrentSession);
        }
    }

    private async Task ContinueSessionAsync(Session session, object markerAtStart, AuthState outcome, CancellationToken cancellationToken = default)
    {
        var changed = this.TryContinueSession(session, markerAtStart);
        if (changed == null)
        {
            return;
        }
        await this.NotifyAuthStateChangeAsync(changed.Value, cancellationToken).ConfigureAwait(false);
        await this.NotifyAuthStateChangeAsync(outcome, cancellationToken).ConfigureAwait(false);
    }

    private AuthState? TryContinueSession(Session session, object markerAtStart)
    {
        lock (this.refreshGate)
        {
            // A rejected refresh token signs out without a new marker, so the marker alone is not enough.
            var sessionStillCurrent = ReferenceEquals(this.sessionMarker, markerAtStart) && this.CurrentSession != null;
            return sessionStillCurrent ? this.WriteSession(session, null) : null;
        }
    }

    // Writes the session only while the given refresh token is still the current one.
    private bool TryReplaceSession(Session? session, string expectedRefreshToken) =>
        this.TryReplaceSession(session, null, expectedRefreshToken);

    private bool TryReplaceSession(Session? session, SignOutReason? reason, string expectedRefreshToken)
    {
        lock (this.refreshGate)
        {
            if (this.CurrentSession?.RefreshToken != expectedRefreshToken)
            {
                return false;
            }
            this.WriteSession(session, reason);
            return true;
        }
    }

    private async Task EndSessionAsync(SignOutReason reason)
    {
        this.SetCurrentSession(null, reason);
        await this.NotifyAuthStateChangeAsync(SignedOut).ConfigureAwait(false);
    }

    private async Task UpdateSessionAsync(Session? session, CancellationToken cancellationToken = default)
    {
        if (this.SetCurrentSession(session) is { } stateChanged)
        {
            await this.NotifyAuthStateChangeAsync(stateChanged, cancellationToken).ConfigureAwait(false);
        }
    }

    // A refresh the server answers with a client error (4xx other than rate limiting) will never succeed
    // with that token, so the session it belonged to is definitively rejected. Transient failures -
    // offline, network, 5xx, rate limiting - keep the session so the next refresh can retry.
    private static bool IsDefinitiveRefreshRejection(GotrueException ex) =>
        ex.StatusCode is >= 400 and < 500 and not 429;

    // Only signs out the session the token belonged to.
    private async Task ClearRejectedSessionAsync(string refreshToken)
    {
        if (!this.TryReplaceSession(null, SessionExpired, refreshToken) || this.CurrentSession != null)
        {
            return;
        }
        await this.NotifyAuthStateChangeAsync(SignedOut).ConfigureAwait(false);
    }

    /// <summary>
    ///     A token refresh in flight, with the refresh token it was started for. A caller holding a different
    ///     one belongs to another session, so it starts its own attempt instead of joining this one.
    /// </summary>
    internal readonly struct RefreshAttempt(string token, Task refresh)
    {
        internal string Token { get; } = token;

        internal Task Refresh { get; } = refresh;
    }

    private sealed record JwksCache(Jwks Jwks, DateTime FetchedAt);
}
