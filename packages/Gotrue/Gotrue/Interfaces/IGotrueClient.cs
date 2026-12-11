#region

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Interfaces;
using Supabase.Gotrue.Claims;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.Exceptions;
using Supabase.Gotrue.GenerateRecoveryCodes;
using Supabase.Gotrue.GetAuthorizationDetails;
using Supabase.Gotrue.GetRecoveryCodesStatus;
using Supabase.Gotrue.ListGrants;
using Supabase.Gotrue.Mfa;
using Supabase.Gotrue.Resend;
using Supabase.Gotrue.Responses;
using Supabase.Gotrue.SignInWithPasskey;
using Supabase.Gotrue.SignInWithWeb3;
using Supabase.Gotrue.SignUp;
using static Supabase.Gotrue.Constants;

#endregion

#pragma warning disable CS1591

namespace Supabase.Gotrue.Interfaces;

/// <summary>
///     GoTrue stateful Client.
///     This class is best used as a long-lived singleton object in your application. You can attach listeners
///     to be notified of changes to the user log in state, a persistence system for sessions across application
///     launches, and more. It includes a (optional, on by default) background thread that runs to refresh the
///     user's session token.
///     Check out the test suite for examples of use.
/// </summary>
/// <typeparam name="TUser">The user model the client returns.</typeparam>
/// <typeparam name="TSession">The session model the client keeps.</typeparam>
/// <example>
///     <code><![CDATA[
///     var client = new Supabase.Gotrue.Client(options);
///     var session = await client.SignIn("user@email.com", "fancyPassword");
///     ]]></code>
/// </example>
public interface IGotrueClient<TUser, TSession> : IGettableHeaders
    where TUser : User
    where TSession : Session
{

    /// <summary>
    ///     The method that is called when there is a user state change.
    /// </summary>
    /// <param name="sender">The client whose state changed.</param>
    /// <param name="stateChanged">The new state.</param>
    delegate void AuthEventHandler(IGotrueClient<TUser, TSession> sender, AuthState stateChanged);

    /// <summary>
    ///     Indicates if the client should be considered online or offline.
    ///     In a server environment, this client would likely always be online.
    ///     On a mobile client, you will want to pair this with a network implementation
    ///     to turn this on and off as the device goes online and offline.
    /// </summary>
    bool Online { get; set; }

    /// <summary>
    ///     The current Session as managed by this client. Does not refresh tokens or have any other side effects.
    ///     You probably don't want to directly make changes to this object - you'll want to use other methods
    ///     on this class to make changes.
    /// </summary>
    TSession? CurrentSession { get; }

    /// <summary>
    ///     The currently logged in User. This is a local cache of the current session User.
    ///     To persist modifications to the User, use <see cref="Update" />.
    /// </summary>
    TUser? CurrentUser { get; }

    /// <summary>
    ///     Why the user was signed out: an explicit sign-out, a session the server rejected, or a stored session
    ///     that could not be recovered. Read it while handling <see cref="AuthState.SignedOut" /> to tell a
    ///     voluntary sign-out from an involuntary one. It is <c>null</c> while a user is signed in, and when the
    ///     client cannot tell why no user is signed in.
    /// </summary>
    /// <example>
    ///     <code><![CDATA[
    ///     client.AddStateChangedListener((sender, state) =>
    ///     {
    ///         if (state == AuthState.SignedOut && sender.SignOutReason == SignOutReason.SessionExpired)
    ///             ShowSessionExpiredNotice();
    ///     });
    ///     ]]></code>
    /// </example>
    SignOutReason? SignOutReason { get; }

    /// <summary>
    ///     The options the client was created with.
    /// </summary>
    ClientOptions Options { get; }

    /// <summary>
    ///     Sets the persistence implementation for the client (e.g. file system, local storage, etc).
    /// </summary>
    /// <param name="persistence">The store that saves, loads and destroys the session.</param>
    void SetPersistence(IGotrueSessionPersistence<TSession> persistence);

    /// <summary>
    ///     Adds a listener to be notified when the user state changes (e.g. the user logs in, logs out,
    ///     the token is refreshed, etc).
    ///     <see cref="AuthState" />
    /// </summary>
    /// <param name="authEventHandler">The handler to call on each state change. Adding the same handler twice has no effect.</param>
    /// <example>
    ///     <code><![CDATA[
    ///     client.AddStateChangedListener((sender, state) =>
    ///     {
    ///         if (state == AuthState.SignedIn)
    ///             Console.WriteLine($"Signed in as {sender.CurrentUser?.Email}");
    ///     });
    ///     ]]></code>
    /// </example>
    void AddStateChangedListener(AuthEventHandler authEventHandler);

    /// <summary>
    ///     Removes a specified listener from event state changes.
    /// </summary>
    /// <param name="authEventHandler">The handler to remove.</param>
    void RemoveStateChangedListener(AuthEventHandler authEventHandler);

    /// <summary>
    ///     Clears all of the listeners from receiving event state changes.
    ///     WARNING: The persistence handler and refresh token thread are installed as state change
    ///     listeners. Clearing the listeners will also delete these handlers.
    /// </summary>
    void ClearStateChangedListeners();

    /// <summary>
    ///     Notifies all listeners that the current user auth state has changed.
    ///     This is mainly used internally to fire notifications - most client applications won't need this.
    /// </summary>
    /// <param name="stateChanged">The state to announce.</param>
    void NotifyAuthStateChange(AuthState stateChanged);

    /// <summary>
    ///     Notifies all listeners that the current user auth state has changed, awaiting the persistence
    ///     write so an async store can be persisted before the call returns. This is mainly used internally
    ///     to fire notifications - most client applications won't need this.
    /// </summary>
    /// <param name="stateChanged">The state to announce.</param>
    /// <param name="cancellationToken">Cancels the persistence write.</param>
    /// <returns>A task that completes once the session is persisted and the listeners have run.</returns>
    Task NotifyAuthStateChangeAsync(AuthState stateChanged, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Reads a session from the <c>access_token</c>, <c>refresh_token</c>, <c>expires_in</c> and
    ///     <c>token_type</c> parameters of a callback URL's fragment or query, and fetches its user.
    ///     For client apps, this probably requires setting up URL handlers.
    /// </summary>
    /// <param name="uri">The callback URL the auth server redirected to.</param>
    /// <param name="storeSession">
    ///     When true, the session becomes the current session, is persisted, and <see cref="AuthState.SignedIn" /> is
    ///     raised, followed by <see cref="AuthState.PasswordRecovery" /> for a recovery link.
    /// </param>
    /// <returns>The session read from the URL.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.BadSessionUrl" /> when the URL carries an <c>error_description</c> or lacks
    ///     one of the token parameters, or the server's rejection of the access token.
    /// </exception>
    Task<TSession?> GetSessionFromUrl(Uri uri, bool storeSession = true);

    /// <summary>
    ///     Refreshes the currently logged in User's Session.
    /// </summary>
    /// <returns>The refreshed session, with its user fetched again.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the refresh.
    /// </exception>
    Task<TSession?> RefreshSession();

    /// <summary>
    ///     Sends a reset request to an email address.
    /// </summary>
    /// <param name="email">The address to send the password reset link to.</param>
    /// <returns><c>true</c> once the server accepted the request.</returns>
    /// <exception cref="GotrueException">The server rejected the request.</exception>
    Task<bool> ResetPasswordForEmail(string email);

    /// <summary>
    ///     Sends a password reset request to an email address.
    ///     Supports the PKCE Flow (the `verifier` from <see cref="ResetPasswordForEmailState" /> will be combined with
    ///     <see cref="ExchangeCodeForSession" /> in response)
    /// </summary>
    /// <param name="options">The email address, redirect URL, CAPTCHA token and flow type.</param>
    /// <returns>The PKCE verifier to pass to <see cref="ExchangeCodeForSession" /> when the flow is PKCE.</returns>
    /// <exception cref="GotrueException">The server rejected the request.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var state = await client.ResetPasswordForEmail(new ResetPasswordForEmailOptions("user@example.com")
    ///     {
    ///         FlowType = OAuthFlowType.PKCE,
    ///         RedirectTo = "https://app.example/reset",
    ///     });
    ///     var session = await client.ExchangeCodeForSession(state.PKCEVerifier!, codeFromLink);
    ///     ]]></code>
    /// </example>
    Task<ResetPasswordForEmailState> ResetPasswordForEmail(ResetPasswordForEmailOptions options);

    /// <summary>
    ///     Typically called as part of the startup process for the client.
    ///     This will take the currently loaded session (e.g. from a persistence implementation) and
    ///     if possible attempt to refresh it. The user is logged out only when the server rejects
    ///     the refresh token as invalid; any other failure keeps the session, so a returned session
    ///     is not a guarantee that its access token is still valid. When the client is marked
    ///     offline the session is returned without a refresh attempt.
    /// </summary>
    /// <returns>The current session, refreshed when possible, or <c>null</c> when no session is loaded.</returns>
    /// <example>
    ///     <code><![CDATA[
    ///     client.SetPersistence(new MySessionStore());
    ///     client.LoadSession();
    ///     var session = await client.RetrieveSessionAsync();
    ///     ]]></code>
    /// </example>
    Task<TSession?> RetrieveSessionAsync();

    /// <summary>
    ///     Sends a Magic email login link to the specified email.
    ///     Most of the interesting configuration for this flow is done in the
    ///     Supabase/GoTrue admin panel.
    /// </summary>
    /// <param name="email">The address to send the link to.</param>
    /// <param name="options">The URL the link redirects to and the flow type.</param>
    /// <returns><c>true</c> once the server sent the email.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    Task<bool> SendMagicLink(string email, SignInOptions? options = null);

    /// <summary>
    ///     Sets a new session given a user's access token and their refresh token.
    ///     1. Decode token
    ///     1a. If expired (or bool <paramref name="forceAccessTokenRefresh"></paramref> set), force an access token refresh.
    ///     1b. If not expired, set the <see cref="CurrentSession" /> and retrieve <see cref="CurrentUser" /> from the server
    ///     using the <paramref name="accessToken" />.
    ///     2. Raise a <see cref="AuthState.SignedIn" /> event if successful.
    ///     The current session (if any) is kept until the new one replaces it.
    /// </summary>
    /// <param name="accessToken">The user's access token.</param>
    /// <param name="refreshToken">The user's refresh token.</param>
    /// <param name="forceAccessTokenRefresh">When true, the tokens are refreshed even if the access token has not expired.</param>
    /// <returns>The new current session.</returns>
    /// <exception cref="GotrueException">
    ///     Either token is empty, the access token has no expiry, the refresh returned no session,
    ///     or the server rejected the tokens.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="accessToken" /> is not a well-formed JWT.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SetSession(storedAccessToken, storedRefreshToken);
    ///     ]]></code>
    /// </example>
    Task<TSession> SetSession(string accessToken, string refreshToken, bool forceAccessTokenRefresh = false);

    /// <summary>
    ///     Log in an existing user, or login via a third-party provider.
    /// </summary>
    /// <param name="type">Type of Credentials being passed</param>
    /// <param name="identifierOrToken">An email, phone, or RefreshToken</param>
    /// <param name="password">Password to account (optional if `RefreshToken`). A phone sign-in without a password sends an OTP instead.</param>
    /// <param name="scopes">Not used.</param>
    /// <returns>
    ///     The new session, or <c>null</c> when a phone sign-in has no password (an OTP is sent) or the user is not
    ///     confirmed.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> for a refresh token sign-in with no current session,
    ///     or the server's rejection of the credentials.
    /// </exception>
    Task<TSession?> SignIn(SignInType type, string identifierOrToken, string? password = null, string? scopes = null);

    /// <summary>
    ///     Sends a magic link login email to the specified email.
    /// </summary>
    /// <param name="email">The address to send the link to.</param>
    /// <param name="options">The URL the link redirects to and the flow type.</param>
    /// <returns><c>true</c> once the server sent the email.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    Task<bool> SignIn(string email, SignInOptions? options = null);

    /// <summary>
    ///     Signs in a user with an email address and password.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="password">The user's password.</param>
    /// <returns>The new session, or <c>null</c> when the user is not confirmed.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the credentials.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SignIn("user@example.com", "a-strong-password");
    ///     ]]></code>
    /// </example>
    Task<TSession?> SignIn(string email, string password);

    /// <summary>
    ///     Log in a user using magiclink or a one-time password (OTP).
    ///     If the `{{ .ConfirmationURL }}` variable is specified in the email template, a magiclink will be sent.
    ///     If the `{{ .Token }}` variable is specified in the email template, an OTP will be sent.
    ///     If you're using phone sign-ins, only an OTP will be sent. You won't be able to send a magiclink for phone sign-ins.
    ///     Be aware that you may get back an error message that will not distinguish
    ///     between the cases where the account does not exist or, that the account
    ///     can only be accessed via social login.
    ///     Do note that you will need to configure a Whatsapp sender on Twilio
    ///     if you are using phone sign in with the 'whatsapp' channel. The whatsapp
    ///     channel is not supported on other providers at this time.
    /// </summary>
    /// <param name="options">The email address, redirect URL, user metadata, CAPTCHA token and flow type.</param>
    /// <returns>The PKCE verifier to pass to <see cref="ExchangeCodeForSession" /> when the flow is PKCE.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.SignInWithOtp(new SignInWithPasswordlessEmailOptions("user@example.com"));
    ///     var session = await client.VerifyOTP("user@example.com", codeFromEmail, EmailOtpType.Email);
    ///     ]]></code>
    /// </example>
    Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessEmailOptions options);

    /// <summary>
    ///     Log in a user using magiclink or a one-time password (OTP).
    ///     If the `{{ .ConfirmationURL }}` variable is specified in the email template, a magiclink will be sent.
    ///     If the `{{ .Token }}` variable is specified in the email template, an OTP will be sent.
    ///     If you're using phone sign-ins, only an OTP will be sent. You won't be able to send a magiclink for phone sign-ins.
    ///     Be aware that you may get back an error message that will not distinguish
    ///     between the cases where the account does not exist or, that the account
    ///     can only be accessed via social login.
    ///     Do note that you will need to configure a Whatsapp sender on Twilio
    ///     if you are using phone sign in with the 'whatsapp' channel. The whatsapp
    ///     channel is not supported on other providers at this time.
    /// </summary>
    /// <param name="options">The phone number, messaging channel, user metadata and CAPTCHA token.</param>
    /// <returns>An empty state: phone sign-ins carry no PKCE verifier. Check the code with <see cref="VerifyOTP(string, string, MobileOtpType)" />.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.SignInWithOtp(new SignInWithPasswordlessPhoneOptions("+15555550100"));
    ///     var session = await client.VerifyOTP("+15555550100", codeFromSms, MobileOtpType.SMS);
    ///     ]]></code>
    /// </example>
    Task<PasswordlessSignInState> SignInWithOtp(SignInWithPasswordlessPhoneOptions options);

    /// <summary>
    ///     Log in an existing user with an email address and password.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="password">The user's password.</param>
    /// <returns>The new session, or <c>null</c> when the user is not confirmed.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the credentials.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SignInWithPassword("user@example.com", "a-strong-password");
    ///     ]]></code>
    /// </example>
    Task<TSession?> SignInWithPassword(string email, string password);

    /// <summary>
    ///     Log in an existing user with an email or phone and password.
    /// </summary>
    /// <param name="type">Whether <paramref name="identifier" /> is an email address or a phone number.</param>
    /// <param name="identifier">The user's email address or phone number.</param>
    /// <param name="password">The user's password.</param>
    /// <param name="options">The CAPTCHA token.</param>
    /// <returns>The new session, or <c>null</c> when the user is not confirmed.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type" /> is <see cref="SignInType.RefreshToken" />.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.UserBadLogin" /> when <paramref name="password" /> is empty,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the credentials.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SignInWithPassword(SignInType.Phone, "+15555550100", "a-strong-password",
    ///         new SignInWithPasswordOptions { CaptchaToken = captchaToken });
    ///     ]]></code>
    /// </example>
    Task<TSession?> SignInWithPassword(SignInType type, string identifier, string password, SignInWithPasswordOptions options);

    /// <summary>
    ///     Retrieves a <see cref="ProviderAuthState" /> to redirect to for signing in with a <see cref="Provider" />.
    ///     This will likely be paired with a PKCE flow (set in SignInOptions) - after redirecting the
    ///     user to the flow, you should pair with <see cref="ExchangeCodeForSession(string, string)" />
    /// </summary>
    /// <param name="provider">The OAuth provider to sign in with.</param>
    /// <param name="options">Redirect URL, scopes, query parameters and flow type.</param>
    /// <returns>The URL to send the user to, and the PKCE verifier when the flow is PKCE.</returns>
    /// <exception cref="GotrueException"><see cref="FailureHint.Reason.Offline" /> when the client is offline.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var state = await client.SignIn(Provider.Github, new SignInOptions
    ///     {
    ///         FlowType = OAuthFlowType.PKCE,
    ///         RedirectTo = "myapp://callback",
    ///     });
    ///     OpenBrowser(state.Uri);
    ///     var session = await client.ExchangeCodeForSession(state.PKCEVerifier!, codeFromCallback);
    ///     ]]></code>
    /// </example>
    Task<ProviderAuthState> SignIn(Provider provider, SignInOptions? options = null);

    /// <summary>
    ///     Allows signing in with an ID token issued by certain supported providers.
    ///     The <paramref name="idToken" /> is verified for validity and a new session is established.
    ///     This method of signing in only supports <see cref="Provider.Google" />, <see cref="Provider.Apple" />,
    ///     <see cref="Provider.Azure" /> and <see cref="Provider.Facebook" />.
    /// </summary>
    /// <param name="provider">
    ///     Provider name or OIDC `iss` value identifying which provider should be used to verify the
    ///     provided token. Supported names: `google`, `apple`, `azure`, `facebook`
    /// </param>
    /// <param name="idToken">
    ///     OIDC ID token issued by the specified provider. The `iss` claim in the ID token must match the
    ///     supplied provider. Some ID tokens contain an `at_hash` which require that you provide an `access_token` value to be
    ///     accepted properly. If the token contains a `nonce` claim you must supply the nonce used to obtain the ID token.
    /// </param>
    /// <param name="accessToken">
    ///     If the ID token contains an `at_hash` claim, then the hash of this value is compared to the
    ///     value in the ID token.
    /// </param>
    /// <param name="nonce">
    ///     If the ID token contains a `nonce` claim, then the hash of this value is compared to the value in
    ///     the ID token.
    /// </param>
    /// <param name="captchaToken">Verification token received when the user completes the captcha on the site.</param>
    /// <returns>The new session.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, the provider is not one of the four
    ///     supported, or the server's rejection of the token.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SignInWithIdToken(Provider.Google, googleIdToken);
    ///     ]]></code>
    /// </example>
    Task<TSession?> SignInWithIdToken(Provider provider, string idToken, string? accessToken = null, string? nonce = null, string? captchaToken = null);

    /// <summary>
    ///     Creates a new anonymous user.
    /// </summary>
    /// <param name="options">The new user's metadata and the CAPTCHA token.</param>
    /// <returns>A session where the is_anonymous claim in the access token JWT set to true</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.SignInAnonymously();
    ///     ]]></code>
    /// </example>
    Task<TSession?> SignInAnonymously(SignInAnonymouslyOptions? options = null);

    /// <summary>
    ///     Sign in using single sign on (SSO) as supported by supabase
    ///     To use SSO you need to first set up the providers using the supabase CLI
    ///     please follow the guide found here: https://supabase.com/docs/guides/auth/enterprise-sso/auth-sso-saml
    /// </summary>
    /// <param name="providerId">The guid of the provider you wish to use, obtained from running supabase sso list from the CLI</param>
    /// <param name="options">The redirect uri and captcha token, if any</param>
    /// <returns>
    ///     The Uri returned from supabase auth that a user can use to sign in to their given SSO provider (okta,
    ///     microsoft entra, gsuite ect...). With the PKCE flow, it also carries the
    ///     <see cref="ProviderAuthState.PKCEVerifier" /> to pass to <see cref="ExchangeCodeForSession" /> with the code
    ///     the SSO callback returns.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    Task<SSOResponse?> SignInWithSSO(Guid providerId, SignInWithSSOOptions? options = null);

    /// <summary>
    ///     Sign in using single sign on (SSO) as supported by supabase
    ///     To use SSO you need to first set up the providers using the supabase CLI
    ///     please follow the guide found here: https://supabase.com/docs/guides/auth/enterprise-sso/auth-sso-saml
    /// </summary>
    /// <param name="domain">
    ///     Your organizations email domain to use for sign in, this domain needs to already be registered with supabase by
    ///     running the CLI commands
    ///     Example: `google.com`
    /// </param>
    /// <param name="options">The redirect uri and captcha token, if any</param>
    /// <returns>
    ///     The Uri returned from supabase auth that a user can use to sign in to their given SSO provider (okta,
    ///     microsoft entra, gsuite ect...). With the PKCE flow, it also carries the
    ///     <see cref="ProviderAuthState.PKCEVerifier" /> to pass to <see cref="ExchangeCodeForSession" /> with the code
    ///     the SSO callback returns.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var sso = await client.SignInWithSSO("example.com", new SignInWithSSOOptions
    ///     {
    ///         FlowType = OAuthFlowType.PKCE,
    ///         RedirectTo = "https://app.example/callback",
    ///     });
    ///     OpenBrowser(sso!.Uri);
    ///     ]]></code>
    /// </example>
    Task<SSOResponse?> SignInWithSSO(string domain, SignInWithSSOOptions? options = null);

    /// <summary>
    ///     Completes a PKCE flow: exchanges the code from the callback for a session, which becomes the current
    ///     session.
    /// </summary>
    /// <param name="codeVerifier">The PKCE verifier returned by the call that started the flow.</param>
    /// <param name="authCode">The code from the callback URL.</param>
    /// <returns>The new session, or <c>null</c> when the server returned none.</returns>
    /// <exception cref="GotrueException">The server rejected the code or the verifier.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.ExchangeCodeForSession(state.PKCEVerifier!, codeFromCallback);
    ///     ]]></code>
    /// </example>
    Task<TSession?> ExchangeCodeForSession(string codeVerifier, string authCode);

    /// <summary>
    ///     Signs up a user with an email or phone identifier.
    /// </summary>
    /// <remarks>
    ///     Returns a <see cref="Session" /> whose <see cref="Session.User" /> is the signed-up user. Whether that
    ///     session is usable depends on your project's Confirm email/phone settings:
    ///     - Confirmation required: the user must confirm first. The returned user is unconfirmed
    ///     (<see cref="User.ConfirmedAt" /> is null, <see cref="User.ConfirmationSentAt" /> is set) and the
    ///     client does not sign them in: <see cref="CurrentUser" /> and <see cref="CurrentSession" /> stay unchanged.
    ///     - Confirmation disabled: the user is auto-confirmed, the session is adopted as the current session,
    ///     and a <c>SignedIn</c> state change fires.
    ///     If the identifier already belongs to an account, GoTrue avoids revealing that it exists, so the outcome
    ///     depends on your project's settings: either a <see cref="Session" /> is returned whose
    ///     <see cref="User.Identities" /> is empty (an obfuscated user, meaning no new account was created), or a
    ///     <see cref="GotrueException" /> is thrown with <see cref="FailureHint.Reason.UserAlreadyRegistered" />.
    /// </remarks>
    /// <param name="type">Whether <paramref name="identifier" /> is an email address or a phone number.</param>
    /// <param name="identifier">The email address or phone number to register.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="options">Optional redirect URL and user metadata (data).</param>
    /// <returns>
    ///     The <see cref="Session" /> for the new (or, for an existing account, obfuscated) user; an empty
    ///     <see cref="User.Identities" /> on <see cref="Session.User" /> indicates the account already existed.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     Thrown with <see cref="FailureHint.Reason.UserAlreadyRegistered" /> when the identifier is already
    ///     registered and your project surfaces that as an error rather than an obfuscated user.
    /// </exception>
    [Obsolete("Ignores SignUpOptions.FlowType and SignUpOptions.Channel. Favor SignUpAsync instead, which returns a SignUpState. This member will be removed in v9.")]
    Task<TSession?> SignUp(SignUpType type, string identifier, string password, SignUpOptions? options = null);

    /// <summary>
    ///     Signs up a user by email address.
    /// </summary>
    /// <remarks>
    ///     Returns a <see cref="Session" /> whose <see cref="Session.User" /> is the signed-up user. Whether that
    ///     session is usable depends on your project's Confirm email setting:
    ///     - Confirm email enabled: the user must confirm their address first. The returned user is unconfirmed
    ///     (<see cref="User.ConfirmedAt" /> is null, <see cref="User.ConfirmationSentAt" /> is set) and the
    ///     client does not sign them in: <see cref="CurrentUser" /> and <see cref="CurrentSession" /> stay unchanged.
    ///     - Confirm email disabled: the user is auto-confirmed, the session is adopted as the current session,
    ///     and a <c>SignedIn</c> state change fires.
    ///     If the email already belongs to an account, GoTrue avoids revealing that it exists, so the outcome
    ///     depends on your project's settings: either a <see cref="Session" /> is returned whose
    ///     <see cref="User.Identities" /> is empty (an obfuscated user, meaning no new account was created), or a
    ///     <see cref="GotrueException" /> is thrown with <see cref="FailureHint.Reason.UserAlreadyRegistered" />.
    /// </remarks>
    /// <param name="email">The email address to register.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="options">Optional redirect URL and user metadata (data).</param>
    /// <returns>
    ///     The <see cref="Session" /> for the new (or, for an existing account, obfuscated) user; an empty
    ///     <see cref="User.Identities" /> on <see cref="Session.User" /> indicates the account already existed.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     Thrown with <see cref="FailureHint.Reason.UserAlreadyRegistered" /> when the email is already registered
    ///     and your project surfaces that as an error rather than an obfuscated user.
    /// </exception>
    [Obsolete("Ignores SignUpOptions.FlowType and SignUpOptions.Channel. Favor SignUpAsync instead, which returns a SignUpState. This member will be removed in v9.")]
    Task<TSession?> SignUp(string email, string password, SignUpOptions? options = null);

    /// <summary>
    ///     Registers a user with an email address or a phone number and a password.
    /// </summary>
    /// <remarks>
    ///     Whether the user is signed in depends on your project's Confirm email/phone settings:
    ///     - Confirmation disabled: the server issues a session. The client adopts it as
    ///     <see cref="CurrentSession" />, persists it, raises <c>SignedIn</c>, and returns it in
    ///     <see cref="SignUpState.Session" />.
    ///     - Confirmation required: the server sends a confirmation email or code. <see cref="SignUpState.Session" />
    ///     is <c>null</c>, <see cref="SignUpState.User" /> is the unconfirmed user, and the client does not sign them
    ///     in, unless <see cref="ClientOptions.AllowUnconfirmedUserSessions" /> is on.
    ///     With <see cref="SignInOptions.FlowType" /> set to <see cref="OAuthFlowType.PKCE" />, an email sign-up
    ///     sends a code challenge, and <see cref="SignUpState.PKCEVerifier" /> is the verifier to pass to
    ///     <see cref="ExchangeCodeForSession" /> with the code from the confirmation link. A phone sign-up sends its
    ///     code through <see cref="SignUpOptions.Channel" />.
    ///     If the identifier already belongs to an account, GoTrue avoids revealing that it exists: either
    ///     <see cref="SignUpState.User" /> is an obfuscated user whose <see cref="User.Identities" /> is empty, or a
    ///     <see cref="GotrueException" /> is thrown with <see cref="FailureHint.Reason.UserAlreadyRegistered" />.
    /// </remarks>
    /// <param name="type">Whether <paramref name="identifier" /> is an email address or a phone number.</param>
    /// <param name="identifier">The email address or phone number to register.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="options">Redirect URL, user metadata, captcha token, flow type (email) and messaging channel (phone).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The session the user is signed in with, the signed-up user, and the PKCE verifier.</returns>
    /// <exception cref="GotrueException">The server rejected the sign-up, or the client is offline.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var signedUp = await client.SignUpAsync(SignUpType.Email, "user@example.com", "a-strong-password",
    ///         new SignUpOptions { FlowType = OAuthFlowType.PKCE, RedirectTo = "https://app.example/confirm" });
    ///     if (signedUp.Session == null)
    ///         SaveVerifier(signedUp.PKCEVerifier);
    ///     ]]></code>
    /// </example>
    Task<SignUpState> SignUpAsync(SignUpType type, string identifier, string password, SignUpOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Used for re-authenticating a user in password changes: the server sends the signed-in user a nonce
    ///     to pass as <see cref="UserAttributes.Nonce" /> to <see cref="Update" />.
    ///     See: https://github.com/supabase/gotrue#get-reauthenticate
    /// </summary>
    /// <returns><c>true</c> when the server accepted the request.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the request.
    /// </exception>
    Task<bool> Reauthenticate();

    /// <summary>
    ///     Signs the user out, ending the sessions <paramref name="scope" /> selects.
    /// </summary>
    /// <remarks>
    ///     What happens to this device's session depends on <paramref name="scope" />:
    ///     - <see cref="SignOutScope.Global" />: the session is cleared, and <c>SignedOut</c> raised, only once the
    ///     server has ended the user's sessions, or answers that the user no longer exists. When the server refuses
    ///     or cannot be reached, the session is kept and the <see cref="GotrueException" /> is thrown, so you can
    ///     retry, or fall back to <see cref="SignOutScope.Local" /> to sign this device out regardless.
    ///     - <see cref="SignOutScope.Local" />: the session is always cleared; a server failure is still thrown.
    ///     - <see cref="SignOutScope.Others" />: the session is never cleared.
    /// </remarks>
    /// <param name="scope">
    ///     Determines which sessions should be invalidated. By default, it will invalidate all session for a
    ///     user
    /// </param>
    /// <returns>A task that completes once the sign-out is done.</returns>
    /// <exception cref="GotrueException">The server refused the sign-out or could not be reached.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.SignOut();
    ///     ]]></code>
    /// </example>
    Task SignOut(SignOutScope scope = SignOutScope.Global);

    /// <summary>
    ///     Updates the signed-in user. When the user is still the current session's, the session's user is replaced and
    ///     <see cref="AuthState.UserUpdated" /> is raised.
    /// </summary>
    /// <param name="attributes">The details to change, such as the email, the password or the user metadata.</param>
    /// <returns>The updated user.</returns>
    /// <exception cref="GotrueException">
    ///     No user is signed in, <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the change.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var user = await client.Update(new UserAttributes { Email = "new@example.com" });
    ///     ]]></code>
    /// </example>
    Task<TUser?> Update(UserAttributes attributes);

    /// <summary>
    ///     Log in a user given a User supplied OTP received via mobile.
    /// </summary>
    /// <param name="phone">The user's phone number.</param>
    /// <param name="token">Token sent to the user's phone.</param>
    /// <param name="type">SMS or phone change</param>
    /// <returns>The new session, or <c>null</c> when the server returned no access token.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the code.
    /// </exception>
    Task<TSession?> VerifyOTP(string phone, string token, MobileOtpType type = MobileOtpType.SMS);

    /// <summary>
    ///     Log in a user given a user supplied OTP received via email.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="token">The code from the email.</param>
    /// <param name="type">Defaults to MagicLink</param>
    /// <returns>The new session, or <c>null</c> when the server returned no access token.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the code.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.VerifyOTP("user@example.com", codeFromEmail, EmailOtpType.Email);
    ///     ]]></code>
    /// </example>
    Task<TSession?> VerifyOTP(string email, string token, EmailOtpType type = EmailOtpType.MagicLink);

    /// <summary>
    ///     Log in a user given the token hash used in an email confirmation link.
    /// </summary>
    /// <param name="tokenHash">The token hash from the confirmation link.</param>
    /// <param name="type">The kind of link the token hash came from.</param>
    /// <returns>The new session, or <c>null</c> when the server returned no access token.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline, or the server's rejection of the token hash.
    /// </exception>
    Task<TSession?> VerifyTokenHash(string tokenHash, EmailOtpType type = EmailOtpType.Email);

    /// <summary>
    ///     Links an oauth identity to an existing user.
    ///     This method requires the PKCE flow.
    /// </summary>
    /// <param name="provider">Provider to Link</param>
    /// <param name="options">
    ///     Redirect URL, scopes and query parameters. The flow must be PKCE, set here or on
    ///     <see cref="ClientOptions.FlowType" />.
    /// </param>
    /// <returns>The URL to send the user to, and the PKCE verifier to pass to <see cref="ExchangeCodeForSession" />.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.InvalidFlowType" /> when the flow is not PKCE,
    ///     or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var state = await client.LinkIdentity(Provider.Github, new SignInOptions { FlowType = OAuthFlowType.PKCE });
    ///     OpenBrowser(state.Uri);
    ///     var session = await client.ExchangeCodeForSession(state.PKCEVerifier!, codeFromCallback);
    ///     ]]></code>
    /// </example>
    Task<ProviderAuthState> LinkIdentity(Provider provider, SignInOptions options);

    /// <summary>
    ///     Links a native OIDC identity to the currently signed-in user using an ID token.
    ///     Unlike <see cref="LinkIdentity(Provider, SignInOptions)" /> this does not require the PKCE flow, and
    ///     is only defined for the native providers: Google, Apple, Azure, and Facebook.
    ///     The returned session replaces the current one and <see cref="AuthState.SignedIn" /> is raised. If the user signs
    ///     out or another session is installed while the call is in flight, the session is returned but not adopted and
    ///     nothing is raised.
    ///     Refreshing the current session with <see cref="RefreshToken()" /> in the meantime does not count, but
    ///     <see cref="RefreshToken(string, string)" /> and <see cref="RefreshToken(string)" /> install a supplied session and do.
    /// </summary>
    /// <param name="options">The provider, ID token, and optional proofs describing the identity to link.</param>
    /// <returns>The session reflecting the linked identity, or <c>null</c> when GoTrue returns no session.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in, the provider is not one of the
    ///     four supported, or the server's rejection of the token.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var options = new LinkIdentityWithIdTokenOptions(Constants.Provider.Google, googleIdToken);
    ///     var session = await client.LinkIdentityWithIdToken(options);
    ///     ]]></code>
    /// </example>
    Task<TSession?> LinkIdentityWithIdToken(LinkIdentityWithIdTokenOptions options);

    /// <summary>
    ///     Unlinks an identity from a user by deleting it. The user will no longer be able to sign in with that identity once
    ///     it's unlinked.
    /// </summary>
    /// <param name="userIdentity">Identity to be unlinked</param>
    /// <returns><c>true</c> when the server removed the identity.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request.
    /// </exception>
    Task<bool> UnlinkIdentity(UserIdentity userIdentity);

    /// <summary>
    ///     Lists the external identities linked to the signed-in user, read from the server so identities linked
    ///     or unlinked since sign-in are included. Returns an empty list when the user has none.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The identities linked to the signed-in user.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var identities = await client.GetUserIdentitiesAsync();
    ///     var github = identities.FirstOrDefault(identity => identity.Provider == "github");
    ///     if (github != null)
    ///     {
    ///         await client.UnlinkIdentity(github);
    ///     }
    ///     ]]></code>
    /// </example>
    Task<IReadOnlyList<UserIdentity>> GetUserIdentitiesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Lists the passkeys the signed-in user has registered, oldest first, read from the server so the user can
    ///     review the credentials tied to their account. Returns an empty list when the user has none. Works at any
    ///     authenticator assurance level.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The signed-in user's passkeys, in registration order.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />
    ///     (<c>passkey_disabled</c> when passkeys are disabled on the server).
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var passkeys = await client.ListPasskeysAsync();
    ///     foreach (var passkey in passkeys)
    ///     {
    ///         Console.WriteLine($"{passkey.FriendlyName ?? "Passkey"}, last used {passkey.LastUsedAt?.ToString() ?? "never"}");
    ///     }
    ///     ]]></code>
    /// </example>
    Task<IReadOnlyList<Passkey>> ListPasskeysAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Deletes one of the signed-in user's passkeys, revoking that credential: it can no longer sign the user in.
    ///     No admin privileges are needed. When the user has multi-factor authentication enabled, the session must be
    ///     at the <c>aal2</c> assurance level. The current session is kept.
    /// </summary>
    /// <param name="passkeyId">The id of the passkey, as listed by <see cref="ListPasskeysAsync" />.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once the passkey is deleted.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>insufficient_aal</c> (403) when the user has MFA enabled and the session is not at <c>aal2</c>,
    ///     <c>validation_failed</c> (404) when the user has no passkey with that id,
    ///     <c>passkey_disabled</c> when passkeys are disabled on the server.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var passkeys = await client.ListPasskeysAsync();
    ///     var lost = passkeys.First(passkey => passkey.FriendlyName == "Old laptop");
    ///     await client.DeletePasskeyAsync(lost.Id);
    ///     ]]></code>
    /// </example>
    Task DeletePasskeyAsync(Guid passkeyId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Renames one of the signed-in user's passkeys, replacing the name the server derived from its authenticator
    ///     so the user can tell their passkeys apart. Works at any authenticator assurance level. The current session
    ///     is kept.
    /// </summary>
    /// <param name="passkeyId">The id of the passkey, as listed by <see cref="ListPasskeysAsync" />.</param>
    /// <param name="friendlyName">The new name, at most 120 characters.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The passkey with its new name.</returns>
    /// <exception cref="ArgumentException"><paramref name="friendlyName" /> is null or empty. Nothing is sent.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>validation_failed</c> (400) when the name is longer than 120 characters,
    ///     <c>validation_failed</c> (404) when the user has no passkey with that id,
    ///     <c>passkey_disabled</c> when passkeys are disabled on the server.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var passkeys = await client.ListPasskeysAsync();
    ///     var renamed = await client.RenamePasskeyAsync(passkeys[0].Id, "Work laptop");
    ///     ]]></code>
    /// </example>
    Task<Passkey> RenamePasskeyAsync(Guid passkeyId, string friendlyName, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Starts registering a new passkey for the signed-in user: asks the server for a WebAuthn challenge. Run the
    ///     platform's WebAuthn ceremony with <see cref="PasskeyChallenge.Options" /> (the SDK cannot, as .NET
    ///     has no cross-platform credential API), then complete the registration with <see cref="RegisterPasskeyAsync" />
    ///     before <see cref="PasskeyChallenge.ExpiresAt" />. Anonymous and SSO users cannot register passkeys,
    ///     and a user with multi-factor authentication enabled needs a session at the <c>aal2</c> assurance level.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The challenge and the WebAuthn creation options to hand to the platform.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>no_authorization</c> for an anonymous user,
    ///     <c>validation_failed</c> for an SSO user,
    ///     <c>insufficient_aal</c> when the user has MFA enabled and the session is not at <c>aal2</c>,
    ///     <c>too_many_passkeys</c> when the user already has the maximum number of passkeys,
    ///     <c>passkey_disabled</c> when passkeys are disabled on the server.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var challenge = await client.StartPasskeyRegistrationAsync();
    ///     var credential = await js.InvokeAsync<JsonElement>("passkeys.create", challenge.Options);
    ///     var passkey = await client.RegisterPasskeyAsync(challenge.Id, credential);
    ///     ]]></code>
    /// </example>
    Task<PasskeyChallenge> StartPasskeyRegistrationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Completes a passkey registration started with <see cref="StartPasskeyRegistrationAsync" />: the server checks
    ///     the credential the platform's WebAuthn ceremony created and adds it to the signed-in user's passkeys. The
    ///     current session is kept.
    /// </summary>
    /// <param name="challengeId">The <see cref="PasskeyChallenge.Id" /> the credential answers.</param>
    /// <param name="credential">
    ///     The new credential, as the W3C <c>RegistrationResponseJSON</c> object (what <c>PublicKeyCredential.toJSON()</c>
    ///     and Android's Credential Manager produce), passed to the server verbatim.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    ///     The registered passkey, named by the server after the authenticator that created it and never used yet. Rename
    ///     it with <see cref="RenamePasskeyAsync" />.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="credential" /> is not a JSON object. Nothing is sent.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>webauthn_challenge_not_found</c> when the challenge is unknown or already used (a failed attempt uses it
    ///     too: start again), <c>webauthn_challenge_expired</c> when it expired,
    ///     <c>webauthn_verification_failed</c> when the credential does not check out,
    ///     <c>webauthn_credential_exists</c> when the credential is already registered,
    ///     <c>too_many_passkeys</c>, <c>insufficient_aal</c>, <c>no_authorization</c>, <c>validation_failed</c> and
    ///     <c>passkey_disabled</c> as for <see cref="StartPasskeyRegistrationAsync" />.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var challenge = await client.StartPasskeyRegistrationAsync();
    ///     var credential = await js.InvokeAsync<JsonElement>("passkeys.create", challenge.Options);
    ///     var passkey = await client.RegisterPasskeyAsync(challenge.Id, credential);
    ///     ]]></code>
    /// </example>
    Task<Passkey> RegisterPasskeyAsync(Guid challengeId, JsonElement credential, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Starts a passkey sign-in: asks the server for a WebAuthn challenge that any of the user's passkeys can answer.
    ///     No session is needed. Run the platform's WebAuthn ceremony with <see cref="PasskeyChallenge.Options" />
    ///     (the SDK cannot, as .NET has no cross-platform credential API), then complete the sign-in with
    ///     <see cref="SignInWithPasskeyAsync" /> before <see cref="PasskeyChallenge.ExpiresAt" />.
    /// </summary>
    /// <param name="options">The CAPTCHA token, when CAPTCHA protection is enabled.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The challenge and the WebAuthn request options to hand to the platform.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.UserTooManyRequests" /> when the passkey sign-in rate limit is reached,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />
    ///     (<c>captcha_failed</c> when the CAPTCHA token is missing or invalid,
    ///     <c>passkey_disabled</c> when passkeys are disabled on the server).
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var challenge = await client.StartPasskeySignInAsync();
    ///     var assertion = await js.InvokeAsync<JsonElement>("passkeys.get", challenge.Options);
    ///     var session = await client.SignInWithPasskeyAsync(challenge.Id, assertion);
    ///     ]]></code>
    /// </example>
    Task<PasskeyChallenge> StartPasskeySignInAsync(SignInWithPasskeyOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Completes a passkey sign-in started with <see cref="StartPasskeySignInAsync" />: the server checks the
    ///     assertion the platform's WebAuthn ceremony produced and signs in the passkey's owner. The new session replaces
    ///     the current one, is persisted, and is announced like any other sign-in.
    /// </summary>
    /// <param name="challengeId">The <see cref="PasskeyChallenge.Id" /> the assertion answers.</param>
    /// <param name="credential">
    ///     The assertion, as the W3C <c>AuthenticationResponseJSON</c> object (what <c>PublicKeyCredential.toJSON()</c>
    ///     and Android's Credential Manager produce), passed to the server verbatim.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The signed-in session.</returns>
    /// <exception cref="ArgumentException"><paramref name="credential" /> is not a JSON object. Nothing is sent.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.UserEmailNotConfirmed" /> when the user has not confirmed their email,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>webauthn_challenge_not_found</c> when the challenge is unknown or already used (a failed attempt uses it
    ///     too: start again), <c>webauthn_challenge_expired</c> when it expired,
    ///     <c>webauthn_verification_failed</c> when the assertion does not check out,
    ///     <c>phone_not_confirmed</c>, <c>user_banned</c>,
    ///     <c>passkey_disabled</c> when passkeys are disabled on the server.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var challenge = await client.StartPasskeySignInAsync();
    ///     var assertion = await js.InvokeAsync<JsonElement>("passkeys.get", challenge.Options);
    ///     var session = await client.SignInWithPasskeyAsync(challenge.Id, assertion);
    ///     ]]></code>
    /// </example>
    Task<TSession> SignInWithPasskeyAsync(Guid challengeId, JsonElement credential, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Signs in with a Web3 wallet (Solana or Ethereum): the server checks the wallet's signature of a Sign in with
    ///     Solana / Sign in with Ethereum message and signs in the user the wallet's address identifies, creating it on
    ///     first sign-in. The wallet library writes and signs the message; .NET has no injected browser wallet for the
    ///     SDK to drive. The new session replaces the current one, is persisted, and is announced like any other sign-in.
    /// </summary>
    /// <param name="credentials">
    ///     The signed message, from <see cref="Web3Credentials.ForSolana" /> or <see cref="Web3Credentials.ForEthereum" />.
    /// </param>
    /// <param name="options">The CAPTCHA token, when CAPTCHA protection is enabled.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The signed-in session.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.UserTooManyRequests" /> when the Web3 sign-in rate limit is reached,
    ///     or the server's rejection of the request: <see cref="GotrueException.ErrorCode" /> <c>web3_provider_disabled</c>
    ///     when the chain is disabled on the server, <c>validation_failed</c> when the message or signature is malformed,
    ///     <c>captcha_failed</c> when the CAPTCHA token is missing or invalid; an <c>invalid_grant</c> answer when the
    ///     signature does not match the message's address, or the message is expired, not yet valid, issued too long
    ///     ago, or signed for a URI the project does not allow.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var message = siweMessage.ToString();
    ///     var signature = await wallet.PersonalSignAsync(message);
    ///     var session = await client.SignInWithWeb3Async(Web3Credentials.ForEthereum(message, signature));
    ///     ]]></code>
    /// </example>
    Task<TSession> SignInWithWeb3Async(Web3Credentials credentials, SignInWithWeb3Options? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Add a listener to get errors that occur outside of a typical Exception flow.
    ///     In particular, this is used to get errors and messages from the background thread
    ///     that automatically manages refreshing the user's token.
    /// </summary>
    /// <param name="listener">Callback method for debug messages</param>
    [Obsolete("The debug listener is replaced by OpenTelemetry-compatible diagnostics: subscribe to the ActivitySource and Meter named \"supabase.gotrue\". This member will be removed in v8.")]
    void AddDebugListener(Action<string, Exception?> listener);

    /// <summary>
    ///     Loads the session from the persistence layer. An empty store clears the current
    ///     session; a store that fails to load is ignored.
    /// </summary>
    void LoadSession();

    /// <summary>
    ///     Loads the session from the persistence layer asynchronously, awaiting an async-only store
    ///     (e.g. Blazor WASM local storage) rather than blocking on it. An empty store clears the current
    ///     session; a store that fails to load is ignored.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>A task that completes once the stored session is loaded.</returns>
    Task LoadSessionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Retrieves the settings from the server
    /// </summary>
    /// <returns>The server's settings, or <c>null</c> when the client is offline.</returns>
    /// <exception cref="GotrueException">The server rejected the request.</exception>
    Task<Settings?> Settings();

    /// <summary>
    ///     Get User details by JWT. Can be used to validate a JWT.
    /// </summary>
    /// <param name="jwt">A valid JWT. Must be a JWT that originates from a user.</param>
    /// <returns>The user the token belongs to.</returns>
    /// <exception cref="GotrueException">The server rejected the token.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var user = await client.GetUser(accessToken);
    ///     ]]></code>
    /// </example>
    Task<TUser?> GetUser(string jwt);

    /// <summary>
    ///     Verifies an access token and returns its claims. Uses local verification for RS256 and ES256
    ///     when a matching public key is available; otherwise, uses server verification.
    /// </summary>
    /// <param name="jwt">The token to read. Defaults to the current session's access token.</param>
    /// <param name="options">Set <see cref="GetClaimsOptions.AllowExpired" /> to skip the local exp check.</param>
    /// <param name="cancellationToken">Cancels the key set and user requests.</param>
    /// <returns>The token's header, claims and signature.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no token is given and no user is signed in,
    ///     <see cref="FailureHint.Reason.InvalidJwt" /> when the token cannot be read, has expired or fails local
    ///     verification, or the server's rejection of the token.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var claims = await client.GetClaimsAsync();
    ///     var userId = claims.Claims.Sub;
    ///     ]]></code>
    /// </example>
    Task<GetClaimsResponse> GetClaimsAsync(string? jwt = null, GetClaimsOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Posts messages and exceptions to the debug listener. This is particularly useful for sorting
    ///     out issues with the refresh token background thread.
    /// </summary>
    /// <param name="message">The message to post.</param>
    /// <param name="e">The exception to post with it, if any.</param>
    void Debug(string message, Exception? e = null);

    /// <summary>
    ///     Let all of the listeners know that the stateless client is being shutdown.
    ///     In particular, the background thread that is used to refresh the token is stopped.
    /// </summary>
    void Shutdown();

    /// <summary>
    ///     Starts the background refresh, or resumes it after <see cref="StopAutoRefresh" />. Runs at
    ///     construction when <see cref="ClientOptions.AutoRefreshToken" /> is set. Call it when the app
    ///     returns to the foreground. An expired session is refreshed at once.
    /// </summary>
    void StartAutoRefresh();

    /// <summary>
    ///     Stops the background refresh until <see cref="StartAutoRefresh" />. The session is kept and a
    ///     later sign-in does not restart the refresh. Call it when the app goes to the background.
    /// </summary>
    void StopAutoRefresh();

    /// <summary>
    ///     Refreshes a Token using the current session. Concurrent calls share one refresh.
    ///     If the server rejects the refresh token, the session is destroyed if it is still the current one.
    /// </summary>
    /// <returns>A task that completes once the refreshed session is current.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when there is no session to refresh,
    ///     or the server's rejection of the refresh.
    /// </exception>
    Task RefreshToken();

    /// <summary>
    ///     Refreshes a Token using the provided access and refresh tokens, replacing the
    ///     current session with the result. Useful when resuming from a persisted session:
    ///     the refresh token is one-time-use and never expires server-side, so it can mint a
    ///     new session even if the access token has long expired.
    ///     If the server rejects the refresh token, a
    ///     <see cref="Exceptions.GotrueException" /> is thrown and the
    ///     session is destroyed if it is still the current one.
    /// </summary>
    /// <param name="accessToken">The access token to send as the bearer authorization.</param>
    /// <param name="refreshToken">The refresh token to exchange for a new session.</param>
    /// <returns>A task that completes once the new session is current.</returns>
    /// <exception cref="Exceptions.GotrueException">
    ///     A token is empty, the client is offline, or the server rejected the refresh.
    /// </exception>
    Task RefreshToken(string accessToken, string refreshToken);

    /// <summary>
    ///     Refreshes a Token using only the provided refresh token, replacing the current session
    ///     with the result. Same as <see cref="RefreshToken(string, string)" />, without the access
    ///     token: no user access token is needed or sent, so a session can be resumed from a stored
    ///     refresh token alone.
    ///     If the server rejects the refresh token, a <see cref="Exceptions.GotrueException" /> is
    ///     thrown and the session is destroyed if it is still the current one.
    /// </summary>
    /// <param name="refreshToken">The refresh token to exchange for a new session.</param>
    /// <returns>A task that completes once the new session is current.</returns>
    /// <exception cref="Exceptions.GotrueException">
    ///     The refresh token is empty, the client is offline, or the server rejected the refresh.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.RefreshToken(storedRefreshToken);
    ///     var session = client.CurrentSession;
    ///     ]]></code>
    /// </example>
    Task RefreshToken(string refreshToken);

    /// <summary>
    /// Resends a confirmation code to a user's email or phone.
    /// </summary>
    /// <param name="resendParameters">The kind of code to resend, the email address or phone number, and the options.</param>
    /// <returns>The server's response.</returns>
    /// <exception cref="GotrueException">The server rejected the request.</exception>
    Task<BaseResponse> Resend(ResendParameters resendParameters);

    /// <summary>
    /// Resends a confirmation code to a user's email or phone, with the PKCE code challenge on the PKCE flow.
    /// </summary>
    /// <param name="resendParameters">The kind of code to resend, the email address or phone number, and the options.</param>
    /// <param name="flowType">The flow the resent link completes with. PKCE adds a code challenge.</param>
    /// <returns>The PKCE verifier to pass to <see cref="ExchangeCodeForSession" /> when the flow is PKCE.</returns>
    /// <exception cref="GotrueException">The server rejected the request.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var state = await client.Resend(new ResendParameters(ResendType.SignUp, "user@example.com", null, null), OAuthFlowType.PKCE);
    ///     ]]></code>
    /// </example>
    Task<ResendState> Resend(ResendParameters resendParameters, OAuthFlowType flowType);

    #region MFA

    /// <summary>
    ///     Starts the enrollment process for a new Multi-Factor Authentication (MFA)
    ///     factor. This method creates a new `unverified` factor.
    ///     To verify a factor, present the QR code or secret to the user and ask them to add it to their
    ///     authenticator app.
    ///     The user has to enter the code from their authenticator app to verify it.
    ///     Upon verifying a factor, all other sessions are logged out and the current session's authenticator level is
    ///     promoted to `aal2`.
    ///     A `webauthn` factor has no QR code or secret: verify it with <see cref="ChallengeWebAuthnFactorAsync" /> and
    ///     <see cref="VerifyWebAuthnFactorAsync" />.
    /// </summary>
    /// <param name="mfaEnrollParams">The factor type, issuer and friendly name.</param>
    /// <returns>The new factor's id and, for TOTP, the QR code and secret to show the user.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the request.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var enrolled = await client.Enroll(new MfaEnrollParams { FactorType = "totp", FriendlyName = "Phone" });
    ///     ShowQrCode(enrolled!.Totp.QrCode);
    ///     var session = await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = enrolled.Id, Code = codeFromApp });
    ///     ]]></code>
    /// </example>
    Task<MfaEnrollResponse?> Enroll(MfaEnrollParams mfaEnrollParams);

    /// <summary>
    ///     Prepares a challenge used to verify that a user has access to a MFA
    ///     factor.
    /// </summary>
    /// <param name="mfaChallengeParams">The id of the factor to challenge.</param>
    /// <returns>The challenge's id and expiry.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the request.
    /// </exception>
    Task<MfaChallengeResponse?> Challenge(MfaChallengeParams mfaChallengeParams);

    /// <summary>
    ///     Verifies a code against a challenge. The verification code is
    ///     provided by the user by entering a code seen in their authenticator app.
    ///     On success the new session replaces the current one and <see cref="AuthState.MfaChallengeVerified" /> is raised.
    ///     If the user signs out or another session is installed while the call is in flight, the new session is returned
    ///     but not adopted and nothing is raised.
    ///     Refreshing the current session with <see cref="RefreshToken()" /> in the meantime does not count, but
    ///     <see cref="RefreshToken(string, string)" /> and <see cref="RefreshToken(string)" /> install a supplied session and do.
    /// </summary>
    /// <param name="mfaVerifyParams">The factor id, the challenge id and the code from the authenticator app.</param>
    /// <returns>The new session, at the <c>aal2</c> assurance level.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.MfaChallengeUnverified" /> when the server returned no session,
    ///     or the server's rejection of the code.
    /// </exception>
    Task<Session?> Verify(MfaVerifyParams mfaVerifyParams);

    /// <summary>
    ///     Helper method which creates a challenge and immediately uses the given code to verify against it thereafter. The
    ///     verification code is
    ///     provided by the user by entering a code seen in their authenticator app.
    ///     On success the new session replaces the current one and <see cref="AuthState.MfaChallengeVerified" /> is raised.
    ///     If the user signs out or another session is installed while the call is in flight, the new session is returned
    ///     but not adopted and nothing is raised.
    ///     Refreshing the current session with <see cref="RefreshToken()" /> in the meantime does not count, but
    ///     <see cref="RefreshToken(string, string)" /> and <see cref="RefreshToken(string)" /> install a supplied session and do.
    /// </summary>
    /// <param name="mfaChallengeAndVerifyParams">The factor id and the code from the authenticator app.</param>
    /// <returns>The new session, at the <c>aal2</c> assurance level, or <c>null</c> when the server returned no challenge.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.MfaChallengeUnverified" /> when the server returned no session,
    ///     or the server's rejection of the code.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var session = await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = factorId, Code = codeFromApp });
    ///     ]]></code>
    /// </example>
    Task<Session?> ChallengeAndVerify(MfaChallengeAndVerifyParams mfaChallengeAndVerifyParams);

    /// <summary>
    ///     Unenroll removes a MFA factor.
    ///     A user has to have an `aal2` authenticator level in order to unenroll a `verified` factor.
    /// </summary>
    /// <param name="mfaUnenrollParams">The id of the factor to remove.</param>
    /// <returns>The id of the removed factor.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     or the server's rejection of the request.
    /// </exception>
    Task<MfaUnenrollResponse?> Unenroll(MfaUnenrollParams mfaUnenrollParams);

    /// <summary>
    ///     Asks the server for a WebAuthn challenge for one of the signed-in user's <c>webauthn</c> MFA factors,
    ///     enrolled with <see cref="Enroll" />. A factor that is not verified yet gets a challenge to create a
    ///     credential; a verified factor gets a challenge for an assertion from that credential. Pass
    ///     <see cref="WebAuthnFactorChallenge.Options" /> to the platform's WebAuthn API, then complete the challenge
    ///     with <see cref="VerifyWebAuthnFactorAsync" /> before <see cref="WebAuthnFactorChallenge.ExpiresAt" />.
    /// </summary>
    /// <param name="factorId">The id of the factor, as <see cref="Enroll" /> and <see cref="ListFactors" /> return it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The challenge and the WebAuthn options to hand to the platform.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="factorId" /> is null. Nothing is sent.</exception>
    /// <exception cref="ArgumentException"><paramref name="factorId" /> is not a UUID in its canonical, hyphenated form. Nothing is sent.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>mfa_factor_not_found</c> when the user has no such factor,
    ///     <c>mfa_webauthn_verify_not_enabled</c> when WebAuthn MFA is disabled on the server,
    ///     or a failure without an error code when the factor is not a WebAuthn factor.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var enrolled = await client.Enroll(new MfaEnrollParams { FactorType = "webauthn", FriendlyName = "Security key" });
    ///     var challenge = await client.ChallengeWebAuthnFactorAsync(enrolled!.Id);
    ///     var credential = await js.InvokeAsync<JsonElement>("webauthn.create", challenge.Options);
    ///     var session = await client.VerifyWebAuthnFactorAsync(enrolled.Id, challenge, credential);
    ///     ]]></code>
    /// </example>
    Task<WebAuthnFactorChallenge> ChallengeWebAuthnFactorAsync(string factorId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Completes a challenge started with <see cref="ChallengeWebAuthnFactorAsync" />: the server checks the
    ///     credential the platform's WebAuthn ceremony produced and answers with a session at the <c>aal2</c> assurance
    ///     level. A <c>create</c> ceremony also verifies the factor. On success the new session replaces the current
    ///     one and is persisted, listeners receive <see cref="Constants.AuthState.UserUpdated" /> then
    ///     <see cref="Constants.AuthState.MfaChallengeVerified" />, and the server signs out the user's other
    ///     <c>aal1</c> sessions.
    ///     If the user signs out or another session is installed while the call is in flight, the new session is returned
    ///     but not adopted, persisted or announced.
    ///     Refreshing the current session with <see cref="RefreshToken()" /> in the meantime does not count, but
    ///     <see cref="RefreshToken(string, string)" /> and <see cref="RefreshToken(string)" /> install a supplied session and do.
    /// </summary>
    /// <param name="factorId">The id of the factor the challenge belongs to.</param>
    /// <param name="challenge">The challenge to complete, as <see cref="ChallengeWebAuthnFactorAsync" /> returned it.</param>
    /// <param name="credential">
    ///     The credential the ceremony produced, as the W3C <c>RegistrationResponseJSON</c> object for a <c>create</c>
    ///     challenge or <c>AuthenticationResponseJSON</c> for a <c>request</c> challenge (what
    ///     <c>PublicKeyCredential.toJSON()</c> and Android's Credential Manager produce), passed to the server verbatim.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new session, at the <c>aal2</c> assurance level.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="factorId" /> or <paramref name="challenge" /> is null. Nothing is sent.</exception>
    /// <exception cref="ArgumentException">
    ///     <paramref name="factorId" /> is not a UUID in its canonical, hyphenated form, or <paramref name="credential" />
    ///     is not a JSON object. Nothing is sent.
    /// </exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.MfaChallengeUnverified" /> when the challenge expired
    ///     (<c>mfa_challenge_expired</c>) or the server answered without a session,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>validation_failed</c> when the credential is not the kind the challenge asked for,
    ///     <c>mfa_factor_not_found</c> when the challenge or the factor is unknown.
    ///     The current session is kept on every failure.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.SignIn(email, password);
    ///     var challenge = await client.ChallengeWebAuthnFactorAsync(factorId);
    ///     var credential = await js.InvokeAsync<JsonElement>("webauthn.get", challenge.Options);
    ///     var session = await client.VerifyWebAuthnFactorAsync(factorId, challenge, credential);
    ///     // the session is now at aal2
    ///     ]]></code>
    /// </example>
    Task<TSession> VerifyWebAuthnFactorAsync(string factorId, WebAuthnFactorChallenge challenge, JsonElement credential, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Returns the list of MFA factors enabled for this user, read from the current session's user without a
    ///     request.
    /// </summary>
    /// <returns>All of the user's factors, the verified TOTP factors and the verified WebAuthn factors.</returns>
    /// <exception cref="GotrueException"><see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in.</exception>
    Task<MfaListFactorsResponse?> ListFactors();

    /// <summary>
    ///     Returns the Authenticator Assurance Level (AAL) for the active session.
    ///     - `aal1` (or `null`) means that the user's identity has been verified only
    ///     with a conventional login (email+password, OTP, magic link, social login,
    ///     etc.).
    ///     - `aal2` means that the user's identity has been verified both with a conventional login and at least one MFA
    ///     factor.
    ///     It reads the current access token and user, and makes no request. You can use this to check whether the
    ///     current user needs to be shown a screen to verify their MFA factors.
    /// </summary>
    /// <returns>
    ///     The current level, the level the user can reach with their verified factors, and the methods the user
    ///     signed in with.
    /// </returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in or the access token has no expiry.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var aal = await client.GetAuthenticatorAssuranceLevel();
    ///     if (aal!.NextLevel == AuthenticatorAssuranceLevel.aal2 && aal.CurrentLevel != AuthenticatorAssuranceLevel.aal2)
    ///         ShowMfaPrompt();
    ///     ]]></code>
    /// </example>
    Task<MfaGetAuthenticatorAssuranceLevelResponse?> GetAuthenticatorAssuranceLevel();

    /// <summary>
    ///     Returns how many of the signed-in user's MFA recovery codes remain unused, read from the server. The codes
    ///     themselves are never returned. Works at any authenticator assurance level. Returns null when the user has
    ///     not generated recovery codes.
    ///     Recovery codes are experimental on the auth server.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The recovery codes status, or null when the user has no recovery codes.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />
    ///     (<c>no_authorization</c> for an anonymous user).
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var status = await client.GetRecoveryCodesStatusAsync();
    ///     if (status == null)
    ///     {
    ///         // offer to generate recovery codes
    ///     }
    ///     else if (status.Remaining == 0)
    ///     {
    ///         // every code is used: prompt the user to regenerate them
    ///     }
    ///     ]]></code>
    /// </example>
    Task<RecoveryCodesStatus?> GetRecoveryCodesStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Generates the signed-in user's single set of MFA recovery codes. The plaintext codes are returned exactly
    ///     once and cannot be read back: show them to the user and ask them to store them safely. The session must be at
    ///     the <c>aal2</c> assurance level and the user must already have another verified factor, because recovery codes
    ///     can never be the only second factor. A user has at most one set of recovery codes.
    ///     The new <c>recovery_code</c> factor is not in the current session's <see cref="User.Factors" />, which
    ///     <see cref="ListFactors" /> reads, until the session is refreshed or the user is fetched again.
    ///     Recovery codes are experimental on the auth server.
    /// </summary>
    /// <param name="options">Optional settings, such as the factor's friendly name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The generated codes, returned only this once.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>insufficient_aal</c> when the session is not at <c>aal2</c>,
    ///     <c>mfa_recovery_codes_sole_factor</c> when the user has no other verified factor,
    ///     <c>mfa_verified_factor_exists</c> when the user already has recovery codes,
    ///     <c>mfa_factor_name_conflict</c> when another factor has the same friendly name,
    ///     <c>too_many_enrolled_mfa_factors</c> when the user has reached the factor limit,
    ///     <c>mfa_recovery_codes_enroll_not_enabled</c> when recovery codes are disabled on the server,
    ///     <c>no_authorization</c> for an anonymous user.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = totpFactorId, Code = code });
    ///     var recoveryCodes = await client.GenerateRecoveryCodesAsync(new GenerateRecoveryCodesOptions { FriendlyName = "Backup codes" });
    ///     foreach (var recoveryCode in recoveryCodes.Codes)
    ///     {
    ///         // show each code once; they cannot be retrieved again
    ///     }
    ///     ]]></code>
    /// </example>
    Task<RecoveryCodes> GenerateRecoveryCodesAsync(GenerateRecoveryCodesOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Replaces the signed-in user's MFA recovery codes with a new set. Every previous code stops working at once,
    ///     and any lockout from failed verification attempts is cleared. The plaintext codes are returned exactly once and
    ///     cannot be read back: show them to the user and ask them to store them safely. The session must be at the
    ///     <c>aal2</c> assurance level and the user must already have recovery codes; use
    ///     <see cref="GenerateRecoveryCodesAsync" /> to create the first set.
    ///     Recovery codes are experimental on the auth server.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new codes, returned only this once.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>insufficient_aal</c> when the session is not at <c>aal2</c>,
    ///     <c>mfa_factor_not_found</c> when the user has no recovery codes,
    ///     <c>mfa_recovery_codes_enroll_not_enabled</c> when recovery codes are disabled on the server,
    ///     <c>no_authorization</c> for an anonymous user.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = totpFactorId, Code = code });
    ///     var recoveryCodes = await client.RegenerateRecoveryCodesAsync();
    ///     foreach (var recoveryCode in recoveryCodes.Codes)
    ///     {
    ///         // show each code once; the previous codes no longer work
    ///     }
    ///     ]]></code>
    /// </example>
    Task<RecoveryCodes> RegenerateRecoveryCodesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Redeems one of the signed-in user's single-use MFA recovery codes and upgrades the session to the
    ///     <c>aal2</c> assurance level. Use it when the user cannot reach their other factors, such as a lost
    ///     authenticator app. The code is consumed: it cannot be used again. Letter case, whitespace and <c>-</c>
    ///     separators are ignored by the server, so pass the code as the user typed it.
    ///     On success the new session replaces the current one and is persisted, listeners receive
    ///     <see cref="Constants.AuthState.UserUpdated" /> then <see cref="Constants.AuthState.MfaChallengeVerified" />,
    ///     and the server signs out the user's other <c>aal1</c> sessions.
    ///     If the user signs out or another session is installed while the call is in flight, the new session is returned
    ///     but not adopted, persisted or announced.
    ///     Refreshing the current session with <see cref="RefreshToken()" /> in the meantime does not count, but
    ///     <see cref="RefreshToken(string, string)" /> and <see cref="RefreshToken(string)" /> install a supplied session and do.
    ///     Recovery codes are experimental on the auth server.
    /// </summary>
    /// <param name="code">The recovery code as the user typed it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new session, at the <c>aal2</c> assurance level.</returns>
    /// <exception cref="ArgumentException">When <paramref name="code" /> is null, empty or whitespace.</exception>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     <see cref="FailureHint.Reason.MfaChallengeUnverified" /> when the code is wrong or already used
    ///     (<c>mfa_verification_failed</c>), the verification hook rejected it (<c>mfa_verification_rejected</c>),
    ///     or the server answered without a session,
    ///     <see cref="FailureHint.Reason.UserTooManyRequests" /> when verification is locked after too many failed
    ///     attempts (<c>mfa_recovery_codes_locked</c>) or rate limited (<c>over_request_rate_limit</c>),
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>mfa_recovery_codes_verify_not_enabled</c> when recovery codes are disabled on the server,
    ///     <c>no_authorization</c> for an anonymous user.
    ///     The current session is kept on every failure.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.SignIn(email, password);
    ///     var session = await client.VerifyRecoveryCodeAsync("K4M9-X7QP-2AB8-HT3Z");
    ///     // the session is now at aal2
    ///     ]]></code>
    /// </example>
    Task<TSession> VerifyRecoveryCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes the signed-in user's MFA recovery codes factor, invalidating every remaining code. The session must
    ///     be at the <c>aal2</c> assurance level. Sessions that reached <c>aal2</c> with a recovery code are lowered to
    ///     <c>aal1</c> on the server; the current session keeps its tokens until it is refreshed.
    ///     Recovery codes are experimental on the auth server.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once the recovery codes are removed.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />:
    ///     <c>insufficient_aal</c> when the session is not at <c>aal2</c>,
    ///     <c>mfa_factor_not_found</c> when the user has no recovery codes,
    ///     <c>no_authorization</c> for an anonymous user.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.ChallengeAndVerify(new MfaChallengeAndVerifyParams { FactorId = totpFactorId, Code = code });
    ///     await client.UnenrollRecoveryCodesAsync();
    ///     ]]></code>
    /// </example>
    Task UnenrollRecoveryCodesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Reads an OAuth authorization request the signed-in user was sent to the consent page for. The answer carries
    ///     the details to ask the user about, or, when the user already consented to this client, the redirect to follow.
    ///     Only relevant when the OAuth 2.1 server is enabled on the project.
    /// </summary>
    /// <param name="authorizationId">The id of the authorization request, from the redirect the OAuth server sent to the consent page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The consent details, or the redirect when consent was already granted.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="authorizationId" /> is <c>.</c> or <c>..</c>.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var authorization = await client.GetAuthorizationDetailsAsync(authorizationId);
    ///     if (authorization.Redirect != null)
    ///     {
    ///         // the user already consented: send them back to the OAuth client
    ///     }
    ///     else
    ///     {
    ///         // ask the user to consent to authorization.Details.Scopes for authorization.Details.Client
    ///     }
    ///     ]]></code>
    /// </example>
    Task<OAuthAuthorizationResponse> GetAuthorizationDetailsAsync(string authorizationId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Approves an OAuth authorization request for the signed-in user. The consent is stored and the redirect carries
    ///     the authorization code. Only relevant when the OAuth 2.1 server is enabled on the project.
    /// </summary>
    /// <param name="authorizationId">The id of the authorization request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The redirect to the OAuth client, carrying the authorization code.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="authorizationId" /> is <c>.</c> or <c>..</c>.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var redirect = await client.ApproveAuthorizationAsync(authorizationId);
    ///     ]]></code>
    /// </example>
    Task<OAuthRedirect> ApproveAuthorizationAsync(string authorizationId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Denies an OAuth authorization request for the signed-in user. The redirect carries the <c>access_denied</c>
    ///     error. Only relevant when the OAuth 2.1 server is enabled on the project.
    /// </summary>
    /// <param name="authorizationId">The id of the authorization request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The redirect to the OAuth client, carrying the <c>access_denied</c> error.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="authorizationId" /> is <c>.</c> or <c>..</c>.</exception>
    /// <example>
    ///     <code><![CDATA[
    ///     var redirect = await client.DenyAuthorizationAsync(authorizationId);
    ///     ]]></code>
    /// </example>
    Task<OAuthRedirect> DenyAuthorizationAsync(string authorizationId, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Lists the OAuth clients the signed-in user authorized, with the scopes granted to each.
    ///     Only relevant when the OAuth 2.1 server is enabled on the project.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The user's grants. Empty when the user authorized no client.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     foreach (var grant in await client.ListGrantsAsync())
    ///     {
    ///         Console.WriteLine($"{grant.Client.Name}: {string.Join(" ", grant.Scopes)}");
    ///     }
    ///     ]]></code>
    /// </example>
    Task<IReadOnlyList<OAuthGrant>> ListGrantsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Revokes the authorization the signed-in user gave an OAuth client. The client's active sessions are deleted and
    ///     its refresh tokens invalidated. Only relevant when the OAuth 2.1 server is enabled on the project.
    /// </summary>
    /// <param name="clientId">The id of the OAuth client to revoke.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes once the grant is revoked.</returns>
    /// <exception cref="GotrueException">
    ///     <see cref="FailureHint.Reason.Offline" /> when the client is offline,
    ///     <see cref="FailureHint.Reason.NoSessionFound" /> when no user is signed in,
    ///     or the server's rejection of the request, with its <see cref="GotrueException.ErrorCode" />.
    /// </exception>
    /// <example>
    ///     <code><![CDATA[
    ///     await client.RevokeGrantAsync(clientId);
    ///     ]]></code>
    /// </example>
    Task RevokeGrantAsync(Guid clientId, CancellationToken cancellationToken = default);

    #endregion

}
