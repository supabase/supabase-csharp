using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Core.Attributes;
using Supabase.Gotrue.Common;
using Supabase.Gotrue.CreateCustomProvider;
using Supabase.Gotrue.CreateOAuthClient;
using Supabase.Gotrue.CreateSsoProvider;
using Supabase.Gotrue.Interfaces;
using Supabase.Gotrue.ListSsoProviders;
using Supabase.Gotrue.Mfa;
using Supabase.Gotrue.Responses;
using Supabase.Gotrue.UpdateCustomProvider;
using Supabase.Gotrue.UpdateFactor;
using Supabase.Gotrue.UpdateOAuthClient;
using Supabase.Gotrue.UpdateSsoProvider;

namespace Supabase.Gotrue;

/// <summary>
/// Admin client for interacting with the Gotrue API. Intended for use on
/// servers or other secure environments.
///
/// This client does NOT manage user sessions or track any other state.
/// </summary>
public class AdminClient : IGotrueAdminClient<User>
{
    /// <summary>
    /// The options the client was created with.
    /// </summary>
    public ClientOptions Options { get; }

    /// <summary>
    /// Creates an admin client that authenticates with a service key. Use it on a server, never in a client app.
    /// </summary>
    /// <param name="serviceKey">
    /// A secret key (<c>sb_secret_</c>) or the legacy <c>service_role</c> JWT. A secret key is sent as the
    /// <c>apikey</c> header, in place of any <c>apikey</c> or <c>Authorization</c> header set in
    /// <paramref name="options" />. A legacy key is sent as the bearer token.
    /// </param>
    /// <param name="options">The auth server's URL, headers, HTTP client and retry policy. Defaults to a new <see cref="ClientOptions" />.</param>
    public AdminClient(string serviceKey, ClientOptions? options = null)
    {
        this.serviceKey = serviceKey;

        options ??= new ClientOptions();
        this.Options = options;
        this.api = new Api(options.Url, options.Headers, Helpers.ResolveHttpClient(options.HttpClient, options.Proxy), options.Retry)
        {
            TracePropagation = options.TracePropagation,
            Logger = options.Logger,
            TimeProvider = options.TimeProvider
        };
    }

    /// <summary>
    /// Headers sent to the API on every request.
    /// </summary>
    public Func<Dictionary<string, string>>? GetHeaders
    {
        get => this.api.GetHeaders;
        set => this.api.GetHeaders = value;
    }

    /// <summary>
    /// The underlying API requests object that sends the requests
    /// </summary>
    private readonly IGotrueApi<User, Session> api;

    /// <summary>
    /// The service key used to authenticate with the API.
    /// </summary>
    private readonly string serviceKey;

    /// <inheritdoc />
    [Obsolete("Favor GetUserByIdAsync instead. This member will be removed in v9.")]
    public Task<User?> GetUserById(string userId) => this.GetUserByIdAsync(userId);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.get_user")]
    public Task<User?> GetUserByIdAsync(string userId, CancellationToken cancellationToken = default) =>
        this.api.GetUserByIdAsync(this.serviceKey, userId, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor GetUserAsync instead. This member will be removed in v9.")]
    public Task<User?> GetUser(string jwt) => this.GetUserAsync(jwt);

    /// <inheritdoc />
    public Task<User?> GetUserAsync(string jwt, CancellationToken cancellationToken = default) => this.api.GetUserAsync(jwt, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.sign_out")]
    public Task SignOutAsync(string accessToken, Constants.SignOutScope scope = Constants.SignOutScope.Global, CancellationToken cancellationToken = default) =>
        this.api.SignOutAsync(RequireAccessToken(accessToken), scope, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor InviteUserByEmailAsync instead. This member will be removed in v9.")]
    public async Task<bool> InviteUserByEmail(string email, InviteUserByEmailOptions? options = null)
    {
        await this.InviteUserByEmailAsync(email, options).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.invite_user")]
    public Task<User?> InviteUserByEmailAsync(string email, InviteUserByEmailOptions? options = null, CancellationToken cancellationToken = default) =>
        this.api.InviteUserByEmailAsync(email, this.serviceKey, options, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor DeleteUserAsync instead. This member will be removed in v9.")]
    public async Task<bool> DeleteUser(string uid, bool shouldSoftDelete = false)
    {
        await this.DeleteUserAsync(uid, shouldSoftDelete).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.delete_user")]
    public Task DeleteUserAsync(string uid, bool shouldSoftDelete = false, CancellationToken cancellationToken = default) =>
        this.api.DeleteUserAsync(uid, this.serviceKey, shouldSoftDelete, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor CreateUserAsync instead. This member will be removed in v9.")]
    public Task<User?> CreateUser(string email, string password, AdminUserAttributes? attributes = null) => this.CreateUserAsync(email, password, attributes);

    /// <inheritdoc />
    [Obsolete("Favor CreateUserAsync instead. This member will be removed in v9.")]
    public Task<User?> CreateUser(AdminUserAttributes attributes) => this.CreateUserAsync(attributes);

#pragma warning disable RS0026 // the overloads differ in their first parameter
    /// <inheritdoc />
    [ImplementedCapability("auth.admin.create_user")]
    public Task<User?> CreateUserAsync(string email, string password, AdminUserAttributes? attributes = null, CancellationToken cancellationToken = default)
    {
        attributes ??= new AdminUserAttributes();
        attributes.Email = email;
        attributes.Password = password;

        return this.CreateUserAsync(attributes, cancellationToken);
    }

    /// <inheritdoc />
    public Task<User?> CreateUserAsync(AdminUserAttributes attributes, CancellationToken cancellationToken = default) =>
        this.api.CreateUserAsync(this.serviceKey, attributes, cancellationToken);
#pragma warning restore RS0026

    /// <inheritdoc />
    [Obsolete("Favor ListUsersAsync instead. This member will be removed in v9.")]
    public Task<UserList<User>?> ListUsers(string? filter = null, string? sortBy = null, Constants.SortOrder sortOrder = Constants.SortOrder.Descending, int? page = null, int? perPage = null) =>
        this.ListUsersAsync(filter, sortBy, sortOrder, page, perPage);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.list_users")]
    public Task<UserList<User>?> ListUsersAsync(string? filter = null, string? sortBy = null, Constants.SortOrder sortOrder = Constants.SortOrder.Descending, int? page = null, int? perPage = null,
        CancellationToken cancellationToken = default) =>
        this.api.ListUsersAsync(this.serviceKey, filter, sortBy, sortOrder, page, perPage, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor UpdateUserByIdAsync instead. This member will be removed in v9.")]
    public Task<User?> UpdateUserById(string userId, AdminUserAttributes userData) => this.UpdateUserByIdAsync(userId, userData);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.update_user")]
    public Task<User?> UpdateUserByIdAsync(string userId, AdminUserAttributes userData, CancellationToken cancellationToken = default) =>
        this.api.UpdateUserByIdAsync(this.serviceKey, userId, userData, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Favor GenerateLinkAsync instead. This member will be removed in v9.")]
    public Task<GenerateLinkResponse?> GenerateLink(GenerateLinkOptions options) => this.GenerateLinkAsync(options);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.generate_link")]
    public async Task<GenerateLinkResponse?> GenerateLinkAsync(GenerateLinkOptions options, CancellationToken cancellationToken = default)
    {
        var response = await this.api.GenerateLinkAsync(this.serviceKey, options, cancellationToken).ConfigureAwait(false);
        response.ResponseMessage?.EnsureSuccessStatusCode();

        if (response.Content is null)
            return null;

        return Helpers.DeserializeBody<GenerateLinkResponse>(response);
    }

    /// <inheritdoc />
    [Obsolete("Favor ListFactorsAsync instead. This member will be removed in v9.")]
    public Task<MfaAdminListFactorsResponse?> ListFactors(MfaAdminListFactorsParams listFactorsParams) => this.ListFactorsAsync(listFactorsParams);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.list_mfa_factors")]
    public async Task<MfaAdminListFactorsResponse?> ListFactorsAsync(MfaAdminListFactorsParams listFactorsParams, CancellationToken cancellationToken = default)
    {
        var response = await this.api.ListFactorsAsync(this.serviceKey, listFactorsParams, cancellationToken).ConfigureAwait(false);
        response.ResponseMessage?.EnsureSuccessStatusCode();

        if (response.Content is null)
            return null;

        var result = Helpers.DeserializeBody<List<Factor>>(response);
        var listFactorsResponse = new MfaAdminListFactorsResponse
        {
            Factors = result
        };

        return listFactorsResponse;
    }

    /// <inheritdoc />
    [Obsolete("Favor DeleteFactorAsync instead. This member will be removed in v9.")]
    public async Task<MfaAdminDeleteFactorResponse?> DeleteFactor(MfaAdminDeleteFactorParams deleteFactorParams) =>
        await this.DeleteFactorAsync(deleteFactorParams).ConfigureAwait(false);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.delete_mfa_factor")]
    public Task<MfaAdminDeleteFactorResponse?> DeleteFactorAsync(MfaAdminDeleteFactorParams deleteFactorParams, CancellationToken cancellationToken = default) =>
        this.api.DeleteFactorAsync(this.serviceKey, deleteFactorParams, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.update_mfa_factor")]
    public Task<Factor> UpdateFactorAsync(string userId, string factorId, FactorChanges changes, CancellationToken cancellationToken = default) =>
        this.api.UpdateFactorAsync(this.serviceKey, userId, factorId, changes, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey_admin.list_passkeys")]
    public Task<IReadOnlyList<Passkey>> ListPasskeysAsync(Guid userId, CancellationToken cancellationToken = default) =>
        this.api.AdminListPasskeysAsync(this.serviceKey, userId, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.passkey_admin.delete_passkey")]
    public Task DeletePasskeyAsync(Guid userId, Guid passkeyId, CancellationToken cancellationToken = default) =>
        this.api.AdminDeletePasskeyAsync(this.serviceKey, userId, passkeyId, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.delete_provider")]
    public Task DeleteCustomProviderAsync(string identifier, CancellationToken cancellationToken = default) =>
        this.api.DeleteCustomProviderAsync(this.serviceKey, identifier, cancellationToken);

    private static string RequireAccessToken(string accessToken) =>
        string.IsNullOrWhiteSpace(accessToken)
            ? throw new ArgumentException("A user's access token is required to sign them out.", nameof(accessToken))
            : accessToken;

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.create_provider")]
    public Task<CustomProvider> CreateCustomProviderAsync(NewCustomProvider provider, CustomProviderOptions? options = null, CancellationToken cancellationToken = default) =>
        this.api.CreateCustomProviderAsync(this.serviceKey, provider, options, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.update_provider")]
    public Task<CustomProvider> UpdateCustomProviderAsync(string identifier, CustomProviderChanges changes, CancellationToken cancellationToken = default) =>
        this.api.UpdateCustomProviderAsync(this.serviceKey, identifier, changes, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.get_provider")]
    public Task<CustomProvider> GetCustomProviderAsync(string identifier, CancellationToken cancellationToken = default) =>
        this.api.GetCustomProviderAsync(this.serviceKey, identifier, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.list_providers")]
    public Task<IReadOnlyList<CustomProvider>> ListCustomProvidersAsync(CustomProviderType? type = null, CancellationToken cancellationToken = default) =>
        this.api.ListCustomProvidersAsync(this.serviceKey, type, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.sso_admin.get_provider")]
    public Task<SsoProvider> GetSsoProviderAsync(SsoProviderReference provider, CancellationToken cancellationToken = default) =>
        this.api.GetSsoProviderAsync(this.serviceKey, provider, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.sso_admin.list_providers")]
    public Task<IReadOnlyList<SsoProvider>> ListSsoProvidersAsync(SsoProviderFilter? filter = null, CancellationToken cancellationToken = default) =>
        this.api.ListSsoProvidersAsync(this.serviceKey, filter, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.sso_admin.delete_provider")]
    public Task DeleteSsoProviderAsync(SsoProviderReference provider, CancellationToken cancellationToken = default) =>
        this.api.DeleteSsoProviderAsync(this.serviceKey, provider, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.sso_admin.create_provider")]
    public Task<SsoProvider> CreateSsoProviderAsync(SamlMetadata metadata, SsoProviderOptions? options = null, CancellationToken cancellationToken = default) =>
        this.api.CreateSsoProviderAsync(this.serviceKey, metadata, options, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.sso_admin.update_provider")]
    public Task<SsoProvider> UpdateSsoProviderAsync(SsoProviderReference provider, SsoProviderChanges changes, CancellationToken cancellationToken = default) =>
        this.api.UpdateSsoProviderAsync(this.serviceKey, provider, changes, cancellationToken);

    /// <inheritdoc />
    [Obsolete("Auth rejects it: a service key owns no user to update. Favor UpdateUserByIdAsync instead. This member will be removed in v9.")]
    public async Task<User?> Update(UserAttributes attributes)
    {
        var result = await this.api.UpdateUser(this.serviceKey, attributes).ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.create_client")]
    public Task<OAuthClientCredentials> CreateOAuthClientAsync(NewOAuthClient client, OAuthClientOptions? options = null, CancellationToken cancellationToken = default) =>
        this.api.CreateOAuthClientAsync(this.serviceKey, client, options, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.delete_client")]
    public Task DeleteOAuthClientAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        this.api.DeleteOAuthClientAsync(this.serviceKey, clientId, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.regenerate_client_secret")]
    public Task<OAuthClientCredentials> RegenerateOAuthClientSecretAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        this.api.RegenerateOAuthClientSecretAsync(this.serviceKey, clientId, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.get_client")]
    public Task<OAuthClient> GetOAuthClientAsync(Guid clientId, CancellationToken cancellationToken = default) =>
        this.api.GetOAuthClientAsync(this.serviceKey, clientId, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.list_clients")]
    public Task<IReadOnlyList<OAuthClient>> ListOAuthClientsAsync(CancellationToken cancellationToken = default) =>
        this.api.ListOAuthClientsAsync(this.serviceKey, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.oauth_admin.update_client")]
    public Task<OAuthClient> UpdateOAuthClientAsync(Guid clientId, OAuthClientChanges changes, CancellationToken cancellationToken = default) =>
        this.api.UpdateOAuthClientAsync(this.serviceKey, clientId, changes, cancellationToken);
}
