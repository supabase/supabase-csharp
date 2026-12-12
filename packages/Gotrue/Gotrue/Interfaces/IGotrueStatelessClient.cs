using System;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Gotrue.Mfa;
using static Supabase.Gotrue.Constants;
using static Supabase.Gotrue.StatelessClient;

namespace Supabase.Gotrue.Interfaces;

/// <summary>
/// An auth client that keeps no state: it stores no session and refreshes nothing. Every call takes the tokens it
/// needs and the <see cref="StatelessClientOptions" /> of the auth server to call.
/// </summary>
/// <typeparam name="TUser">The type the server's users are read into.</typeparam>
/// <typeparam name="TSession">The type the server's sessions are read into.</typeparam>
/// <example>
/// <code><![CDATA[
/// var client = new StatelessClient();
/// var options = new StatelessClient.StatelessClientOptions { Url = "https://your-project.supabase.co/auth/v1" };
/// options.Headers["apikey"] = anonKey;
/// var session = await client.SignIn("user@example.com", "password", options);
/// ]]></code>
/// </example>
public interface IGotrueStatelessClient<TUser, TSession>
    where TUser : User
    where TSession : Session
{
    /// <summary>
    /// Creates a user. Favor <see cref="CreateUserAsync(string, StatelessClientOptions, AdminUserAttributes, CancellationToken)" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="attributes">The new user's details.</param>
    /// <returns>The created user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor CreateUserAsync instead. This member will be removed in v9.")]
    Task<TUser?> CreateUser(string serviceRoleToken, StatelessClientOptions options, AdminUserAttributes attributes);

#pragma warning disable RS0026 // the overloads differ in their third parameter
    /// <summary>
    /// Creates a user. Call it from a server, never from a client app.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="attributes">The new user's details.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The created user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// var user = await client.CreateUserAsync(serviceRoleKey, options, new AdminUserAttributes
    /// {
    ///     Email = "user@example.com",
    ///     Password = "password",
    ///     EmailConfirm = true,
    /// });
    /// ]]></code>
    /// </example>
    Task<TUser?> CreateUserAsync(string serviceRoleToken, StatelessClientOptions options, AdminUserAttributes attributes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a user who signs in with <paramref name="email" /> and <paramref name="password" />. Favor
    /// <see cref="CreateUserAsync(string, StatelessClientOptions, string, string, AdminUserAttributes, CancellationToken)" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="email">The new user's email.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="attributes">The new user's other details.</param>
    /// <returns>The created user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor CreateUserAsync instead. This member will be removed in v9.")]
    Task<TUser?> CreateUser(string serviceRoleToken, StatelessClientOptions options, string email, string password, AdminUserAttributes? attributes = null);

    /// <summary>
    /// Creates a user who signs in with <paramref name="email" /> and <paramref name="password" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="email">The new user's email.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="attributes">The new user's other details.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The created user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<TUser?> CreateUserAsync(string serviceRoleToken, StatelessClientOptions options, string email, string password, AdminUserAttributes? attributes = null,
        CancellationToken cancellationToken = default);
#pragma warning restore RS0026

    /// <summary>
    /// Deletes the user who has <paramref name="uid" />. Favor <see cref="DeleteUserAsync" />.
    /// </summary>
    /// <param name="uid">The user's id.</param>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="shouldSoftDelete">When true, the user is soft-deleted (identifiable by the hashed user id but not reversible) instead of hard-deleted. Defaults to a hard delete.</param>
    /// <returns>True once the user is deleted.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor DeleteUserAsync instead. This member will be removed in v9.")]
    Task<bool> DeleteUser(string uid, string serviceRoleToken, StatelessClientOptions options, bool shouldSoftDelete = false);

    /// <summary>
    /// Deletes the user who has <paramref name="uid" />.
    /// </summary>
    /// <param name="uid">The user's id.</param>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="shouldSoftDelete">When true, the user is soft-deleted (identifiable by the hashed user id but not reversible) instead of hard-deleted. Defaults to a hard delete.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>A task that completes when the user is deleted.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task DeleteUserAsync(string uid, string serviceRoleToken, StatelessClientOptions options, bool shouldSoftDelete = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges the authorization code of a PKCE sign-in, such as an OAuth sign-in started with
    /// <see cref="SignIn(Provider, StatelessClientOptions, SignInOptions)" />, for a session.
    /// </summary>
    /// <param name="codeVerifier">The <see cref="ProviderAuthState.PKCEVerifier" /> kept when the sign-in started.</param>
    /// <param name="authCode">The <c>code</c> query parameter of the redirect back to the app.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new session.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the code or the verifier.</exception>
    Task<TSession?> ExchangeCodeForSession(string codeVerifier, string authCode, StatelessClientOptions options);

    /// <summary>
    /// Creates the API client that sends this client's requests to the auth server in <paramref name="options" />.
    /// </summary>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>A new API client for <paramref name="options" />.</returns>
    IGotrueApi<TUser, TSession> GetApi(StatelessClientOptions options);

    /// <summary>
    /// Reads the session from the query of the URL the auth server redirected to after an implicit-flow sign-in, and
    /// fetches its user.
    /// </summary>
    /// <param name="uri">
    /// The redirect URL, with <c>access_token</c>, <c>expires_in</c>, <c>refresh_token</c> and <c>token_type</c> in its query.
    /// </param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The session read from the URL.</returns>
    /// <exception cref="Exception">
    /// The query carries an <c>error_description</c>, or lacks one of the four parameters.
    /// </exception>
    /// <exception cref="Exceptions.GotrueException">The server rejected the access token.</exception>
    Task<TSession?> GetSessionFromUrl(Uri uri, StatelessClientOptions options);

    /// <summary>
    /// Gets the user who owns an access token. The auth server validates the token, so this also checks it.
    /// </summary>
    /// <param name="serviceRoleToken">The user's access token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the token.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// options.Headers["apikey"] = anonKey;
    /// var user = await client.GetUser(accessToken, options);
    /// ]]></code>
    /// </example>
    Task<TUser?> GetUser(string serviceRoleToken, StatelessClientOptions options);

    /// <summary>
    /// Gets the user who has <paramref name="userId" />. Favor <see cref="GetUserByIdAsync" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="userId">The user's id.</param>
    /// <returns>The user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor GetUserByIdAsync instead. This member will be removed in v9.")]
    Task<TUser?> GetUserById(string serviceRoleToken, StatelessClientOptions options, string userId);

    /// <summary>
    /// Gets the user who has <paramref name="userId" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="userId">The user's id.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<TUser?> GetUserByIdAsync(string serviceRoleToken, StatelessClientOptions options, string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an invite link to <paramref name="email" />.
    /// </summary>
    /// <param name="email">The email to invite.</param>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="inviteOptions">The URL the link redirects to and the new user's metadata.</param>
    /// <returns>True once the invite is sent.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<bool> InviteUserByEmail(string email, string serviceRoleToken, StatelessClientOptions options, InviteUserByEmailOptions? inviteOptions = null);

    /// <summary>
    /// Lists the project's users. Favor <see cref="ListUsersAsync" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="filter">A string the users must match, for example part of an email.</param>
    /// <param name="sortBy">The snake case name of the column to sort by. Only <c>created_at</c> is supported.</param>
    /// <param name="sortOrder">The direction of the sort.</param>
    /// <param name="page">The page to return.</param>
    /// <param name="perPage">The number of users in a page.</param>
    /// <returns>The users of the page.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor ListUsersAsync instead. This member will be removed in v9.")]
    Task<UserList<User>?> ListUsers(string serviceRoleToken, StatelessClientOptions options, string? filter = null, string? sortBy = null, SortOrder sortOrder = SortOrder.Descending, int? page = null, int? perPage = null);

    /// <summary>
    /// Lists the project's users.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="filter">A string the users must match, for example part of an email.</param>
    /// <param name="sortBy">The snake case name of the column to sort by. Only <c>created_at</c> is supported.</param>
    /// <param name="sortOrder">The direction of the sort.</param>
    /// <param name="page">The page to return.</param>
    /// <param name="perPage">The number of users in a page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The users of the page.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<UserList<User>?> ListUsersAsync(string serviceRoleToken, StatelessClientOptions options, string? filter = null, string? sortBy = null, SortOrder sortOrder = SortOrder.Descending, int? page = null,
        int? perPage = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exchanges a refresh token for a new session, sending the current access token as the bearer token.
    /// </summary>
    /// <param name="accessToken">The session's current access token.</param>
    /// <param name="refreshToken">The session's refresh token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new session.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the refresh token.</exception>
    Task<TSession?> RefreshToken(string accessToken, string refreshToken, StatelessClientOptions options);

    /// <summary>
    /// Exchanges a refresh token for a new session.
    /// </summary>
    /// <param name="refreshToken">The session's refresh token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new session.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the refresh token.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// options.Headers["apikey"] = anonKey;
    /// var refreshed = await client.RefreshToken(session.RefreshToken!, options);
    /// ]]></code>
    /// </example>
    Task<TSession?> RefreshToken(string refreshToken, StatelessClientOptions options);

    /// <summary>
    /// Sends a password reset email to <paramref name="email" />.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>True once the email is sent.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<bool> ResetPasswordForEmail(string email, StatelessClientOptions options);

    /// <summary>
    /// Sends a magic sign-in link to <paramref name="email" />. Same as <see cref="SignIn(string, StatelessClientOptions, SignInOptions)" />.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signInOptions">The URL the link redirects to.</param>
    /// <returns>True once the link is sent.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<bool> SendMagicLink(string email, StatelessClientOptions options, SignInOptions? signInOptions = null);

    /// <summary>
    /// Builds the URL to send the user to for signing in with a third-party <paramref name="provider" />. Nothing is sent
    /// to the server. With the PKCE flow, pass the <c>code</c> of the redirect back to the app to
    /// <see cref="ExchangeCodeForSession" />; with the implicit flow, pass the redirect URL to
    /// <see cref="GetSessionFromUrl(Uri, StatelessClientOptions)" />.
    /// </summary>
    /// <param name="provider">The provider to sign in with.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signInOptions">The redirect URL, scopes, query parameters and flow type.</param>
    /// <returns>The URL to send the user to and, with the PKCE flow, the verifier to keep for the exchange.</returns>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// var state = client.SignIn(Provider.Github, options, new SignInOptions { FlowType = OAuthFlowType.PKCE, RedirectTo = "myapp://callback" });
    /// OpenBrowser(state.Uri);
    /// var session = await client.ExchangeCodeForSession(state.PKCEVerifier!, codeFromCallback, options);
    /// ]]></code>
    /// </example>
    ProviderAuthState SignIn(Provider provider, StatelessClientOptions options, SignInOptions? signInOptions = null);

    /// <summary>
    /// Signs in a user with an email or a phone number and a password. A phone number without a password sends the
    /// user a one-time password by SMS instead, and returns null.
    /// </summary>
    /// <param name="type">Whether <paramref name="identifierOrToken" /> is an email or a phone number.</param>
    /// <param name="identifierOrToken">The user's email or phone number.</param>
    /// <param name="password">The user's password. Optional for <see cref="SignInType.Phone" />.</param>
    /// <param name="options">The auth server to call and how to reach it. Defaults to a new <see cref="StatelessClientOptions" />.</param>
    /// <returns>
    /// The new session, or null when a one-time password was sent, or when the user is not confirmed and
    /// <see cref="StatelessClientOptions.AllowUnconfirmedUserSessions" /> is false.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type" /> is not <see cref="SignInType.Email" /> or <see cref="SignInType.Phone" />. Nothing is sent.</exception>
    /// <exception cref="Exceptions.GotrueException">The server rejected the credentials.</exception>
    Task<TSession?> SignIn(SignInType type, string identifierOrToken, string? password = null, StatelessClientOptions? options = null);

    /// <summary>
    /// Signs in a user with an email or a phone number and a password, with a captcha token. A phone number without a
    /// password sends the user a one-time password by SMS instead, and returns null.
    /// </summary>
    /// <param name="type">Whether <paramref name="identifierOrToken" /> is an email or a phone number.</param>
    /// <param name="identifierOrToken">The user's email or phone number.</param>
    /// <param name="password">The user's password. Optional for <see cref="SignInType.Phone" />.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signInOptions">The captcha token.</param>
    /// <returns>
    /// The new session, or null when a one-time password was sent, or when the user is not confirmed and
    /// <see cref="StatelessClientOptions.AllowUnconfirmedUserSessions" /> is false.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type" /> is not <see cref="SignInType.Email" /> or <see cref="SignInType.Phone" />. Nothing is sent.</exception>
    /// <exception cref="Exceptions.GotrueException">The server rejected the credentials.</exception>
    Task<TSession?> SignIn(SignInType type, string identifierOrToken, string? password, StatelessClientOptions options, SignInWithPasswordOptions signInOptions);

    /// <summary>
    /// Sends a magic sign-in link to <paramref name="email" />.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signInOptions">The URL the link redirects to.</param>
    /// <returns>True once the link is sent.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<bool> SignIn(string email, StatelessClientOptions options, SignInOptions? signInOptions = null);

    /// <summary>
    /// Signs in a user with an email and a password.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <param name="password">The user's password.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>
    /// The new session, or null when the user is not confirmed and
    /// <see cref="StatelessClientOptions.AllowUnconfirmedUserSessions" /> is false.
    /// </returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the credentials.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// options.Headers["apikey"] = anonKey;
    /// var session = await client.SignIn("user@example.com", "password", options);
    /// ]]></code>
    /// </example>
    Task<TSession?> SignIn(string email, string password, StatelessClientOptions options);

    /// <summary>
    /// Signs out the user who owns <paramref name="accessToken" /> from all of their sessions, revoking their refresh
    /// tokens. Access tokens already issued stay valid until they expire.
    /// </summary>
    /// <param name="accessToken">The user's access token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>True once the sessions are revoked.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<bool> SignOut(string accessToken, StatelessClientOptions options);

    /// <summary>
    /// Signs out the user who owns <paramref name="accessToken" /> from the sessions in <paramref name="scope" />,
    /// revoking their refresh tokens. Access tokens already issued stay valid until they expire.
    /// </summary>
    /// <param name="accessToken">The user's access token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="scope">Which of the user's sessions to revoke.</param>
    /// <returns>A task that completes when the sessions are revoked.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task SignOut(string accessToken, StatelessClientOptions options, SignOutScope scope);

    /// <summary>
    /// Signs up a user with an email or a phone number and a password.
    /// </summary>
    /// <param name="type">Whether <paramref name="identifier" /> is an email or a phone number.</param>
    /// <param name="identifier">The new user's email or phone number.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signUpOptions">The redirect URL, user metadata and captcha token.</param>
    /// <returns>
    /// The new session. While the user awaits confirmation, a session without tokens whose <see cref="Session.User" />
    /// is the pending user. Null when the server returns no body, or when <paramref name="type" /> is neither email nor phone.
    /// </returns>
    /// <exception cref="Exceptions.GotrueException">
    /// The server rejected the sign-up, or <paramref name="type" /> is <see cref="SignUpType.Phone" /> and
    /// <paramref name="identifier" /> is empty.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// options.Headers["apikey"] = anonKey;
    /// var session = await client.SignUp(SignUpType.Phone, "+15555550100", "password", options);
    /// ]]></code>
    /// </example>
    Task<TSession?> SignUp(SignUpType type, string identifier, string password, StatelessClientOptions options, SignUpOptions? signUpOptions = null);

    /// <summary>
    /// Signs up a user with an email and a password.
    /// </summary>
    /// <param name="email">The new user's email.</param>
    /// <param name="password">The new user's password.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="signUpOptions">The redirect URL, user metadata and captcha token.</param>
    /// <returns>
    /// The new session. While the user awaits confirmation, a session without tokens whose <see cref="Session.User" />
    /// is the pending user. Null when the server returns no body.
    /// </returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the sign-up.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var client = new StatelessClient();
    /// var options = new StatelessClient.StatelessClientOptions { Url = authUrl };
    /// options.Headers["apikey"] = anonKey;
    /// var session = await client.SignUp("user@example.com", "password", options);
    /// ]]></code>
    /// </example>
    Task<TSession?> SignUp(string email, string password, StatelessClientOptions options, SignUpOptions? signUpOptions = null);

    /// <summary>
    /// Updates the user who owns <paramref name="accessToken" />.
    /// </summary>
    /// <param name="accessToken">The user's access token.</param>
    /// <param name="attributes">The details to change, such as the email, the password or the metadata.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The updated user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<TUser?> Update(string accessToken, UserAttributes attributes, StatelessClientOptions options);

    /// <summary>
    /// Updates the user who has <paramref name="userId" />. Favor <see cref="UpdateUserByIdAsync" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="userId">The user's id.</param>
    /// <param name="userData">The details to change, such as the email or the password.</param>
    /// <returns>The updated user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor UpdateUserByIdAsync instead. This member will be removed in v9.")]
    Task<TUser?> UpdateUserById(string serviceRoleToken, StatelessClientOptions options, string userId, AdminUserAttributes userData);

    /// <summary>
    /// Updates the user who has <paramref name="userId" />.
    /// </summary>
    /// <param name="serviceRoleToken">A full-access API key, such as the service role key.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="userId">The user's id.</param>
    /// <param name="userData">The details to change, such as the email or the password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The updated user.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<TUser?> UpdateUserByIdAsync(string serviceRoleToken, StatelessClientOptions options, string userId, AdminUserAttributes userData, CancellationToken cancellationToken = default);

    /// <summary>
    /// Signs in a user with the one-time password sent to their phone.
    /// </summary>
    /// <param name="phone">The user's phone number.</param>
    /// <param name="otpToken">The one-time password sent to the phone.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="type">What the one-time password was sent for.</param>
    /// <returns>The new session, or null when the server returned no access token.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the one-time password.</exception>
    Task<TSession?> VerifyOTP(string phone, string otpToken, StatelessClientOptions options, MobileOtpType type = MobileOtpType.SMS);

    /// <summary>
    /// Signs in a user with the one-time password sent to their email.
    /// </summary>
    /// <param name="email">The user's email.</param>
    /// <param name="otpToken">The one-time password sent to the email.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="type">What the one-time password was sent for.</param>
    /// <returns>The new session, or null when the server returned no access token.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the one-time password.</exception>
    Task<TSession?> VerifyOTP(string email, string otpToken, StatelessClientOptions options, EmailOtpType type = EmailOtpType.MagicLink);

    /// <summary>
    /// Signs in a user with the token hash of an email confirmation link.
    /// </summary>
    /// <param name="tokenHash">The token hash from the link.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="type">What the link was sent for.</param>
    /// <returns>The new session, or null when the server returned no access token.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the token hash.</exception>
    Task<TSession?> VerifyTokenHash(string tokenHash, StatelessClientOptions options, EmailOtpType type = EmailOtpType.Email);

    /// <summary>
    /// Gets the settings of the auth server. Favor <see cref="SettingsAsync" />.
    /// </summary>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The server's settings.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    [Obsolete("Favor SettingsAsync instead. This member will be removed in v9.")]
    Task<Settings?> Settings(StatelessClientOptions options);

    /// <summary>
    /// Gets the settings of the auth server.
    /// </summary>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The server's settings.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<Settings?> SettingsAsync(StatelessClientOptions options, CancellationToken cancellationToken = default);


    /// <summary>
    /// Starts enrolling a new MFA factor for the user. The factor stays unverified until the user enters a code from
    /// their authenticator app, checked with <see cref="Verify" /> or <see cref="ChallengeAndVerify" />. Verifying a
    /// factor signs the user out of their other sessions and raises the current session to <c>aal2</c>.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="mfaEnrollParams">The factor type, issuer and friendly name.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new factor, with the QR code and secret to show the user for a TOTP factor.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<MfaEnrollResponse?> Enroll(string jwt, MfaEnrollParams mfaEnrollParams, StatelessClientOptions options);

    /// <summary>
    /// Creates a challenge that a code from one of the user's MFA factors can answer.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="mfaChallengeParams">The factor's id.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The challenge's id and expiry.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<MfaChallengeResponse?> Challenge(string jwt, MfaChallengeParams mfaChallengeParams, StatelessClientOptions options);

    /// <summary>
    /// Checks a code from the user's authenticator app against a challenge.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="mfaVerifyParams">The factor's id, the challenge's id and the code.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new tokens, at the <c>aal2</c> level.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the code.</exception>
    Task<MfaVerifyResponse?> Verify(string jwt, MfaVerifyParams mfaVerifyParams, StatelessClientOptions options);

    /// <summary>
    /// Creates a challenge for an MFA factor and checks a code from the user's authenticator app against it, in one call.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="mfaChallengeAndVerifyParams">The factor's id and the code.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The new tokens, at the <c>aal2</c> level, or null when the server returned no challenge.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the challenge or the code.</exception>
    Task<MfaVerifyResponse?> ChallengeAndVerify(string jwt, MfaChallengeAndVerifyParams mfaChallengeAndVerifyParams, StatelessClientOptions options);

    /// <summary>
    /// Removes one of the user's MFA factors. Removing a verified factor needs a session at the <c>aal2</c> level.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="mfaUnenrollParams">The factor's id.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>The id of the removed factor.</returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the request.</exception>
    Task<MfaUnenrollResponse?> Unenroll(string jwt, MfaUnenrollParams mfaUnenrollParams, StatelessClientOptions options);

    /// <summary>
    /// Lists the user's MFA factors, read from the user the server returns for <paramref name="jwt" />.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>
    /// All of the user's factors, the verified TOTP ones and the verified WebAuthn ones, or null when the server returned
    /// no user.
    /// </returns>
    /// <exception cref="Exceptions.GotrueException">The server rejected the token.</exception>
    Task<MfaListFactorsResponse?> ListFactors(string jwt, StatelessClientOptions options);

    /// <summary>
    /// Gets the authenticator assurance level (AAL) of the session that <paramref name="jwt" /> belongs to, and the level
    /// it can reach. <c>aal1</c> means the user signed in with a conventional method (password, one-time password,
    /// magic link, social sign-in); <c>aal2</c> means they also verified an MFA factor. The current level is read from
    /// the token; the next level comes from the user's verified factors, which this call fetches from the server.
    /// </summary>
    /// <param name="jwt">The user's access token.</param>
    /// <param name="options">The auth server to call and how to reach it.</param>
    /// <returns>
    /// The current level, the next level and the methods the user authenticated with, or null when the server returned
    /// no user.
    /// </returns>
    /// <exception cref="Exception">The token has no <c>exp</c> claim.</exception>
    /// <exception cref="Exceptions.GotrueException">The server rejected the token.</exception>
    Task<MfaGetAuthenticatorAssuranceLevelResponse?> GetAuthenticatorAssuranceLevel(string jwt, StatelessClientOptions options);
}
