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
    /// The initialized client options.
    /// </summary>
    public ClientOptions Options { get; }

    /// <summary>
    /// Initialize the client with a service key. 
    /// </summary>
    /// <param name="serviceKey">
    /// A secret key (<c>sb_secret_</c>) or the legacy <c>service_role</c> JWT. A secret key is sent as the
    /// <c>apikey</c> header, in place of any <c>apikey</c> or <c>Authorization</c> header set in
    /// <paramref name="options" />. A legacy key is sent as the bearer token.
    /// </param>
    /// <param name="options"></param>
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
    [ImplementedCapability("auth.admin.get_user")]
    public Task<User?> GetUserById(string userId) => this.api.GetUserById(this.serviceKey, userId);

    /// <inheritdoc />
    public Task<User?> GetUser(string jwt) => this.api.GetUser(jwt);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.sign_out")]
    public Task SignOutAsync(string accessToken, Constants.SignOutScope scope = Constants.SignOutScope.Global, CancellationToken cancellationToken = default) =>
        this.api.SignOutAsync(RequireAccessToken(accessToken), scope, cancellationToken);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.invite_user")]
    public async Task<bool> InviteUserByEmail(string email, InviteUserByEmailOptions? options = null)
    {
        var response = await this.api.InviteUserByEmail(email, this.serviceKey, options).ConfigureAwait(false);
        response.ResponseMessage?.EnsureSuccessStatusCode();
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.delete_user")]
    public async Task<bool> DeleteUser(string uid, bool shouldSoftDelete = false)
    {
        var result = await this.api.DeleteUser(uid, this.serviceKey, shouldSoftDelete).ConfigureAwait(false);
        result.ResponseMessage?.EnsureSuccessStatusCode();
        return true;
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.create_user")]
    public Task<User?> CreateUser(string email, string password, AdminUserAttributes? attributes = null)
    {
        attributes ??= new AdminUserAttributes();
        attributes.Email = email;
        attributes.Password = password;

        return this.CreateUser(attributes);
    }

    /// <inheritdoc />
    public Task<User?> CreateUser(AdminUserAttributes attributes) => this.api.CreateUser(this.serviceKey, attributes);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.list_users")]
    public Task<UserList<User>?> ListUsers(string? filter = null, string? sortBy = null, Constants.SortOrder sortOrder = Constants.SortOrder.Descending, int? page = null, int? perPage = null) => this.api.ListUsers(this.serviceKey, filter, sortBy, sortOrder, page, perPage);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.update_user")]
    public Task<User?> UpdateUserById(string userId, AdminUserAttributes userData) => this.api.UpdateUserById(this.serviceKey, userId, userData);

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.generate_link")]
    public async Task<GenerateLinkResponse?> GenerateLink(GenerateLinkOptions options)
    {
        var response = await this.api.GenerateLink(this.serviceKey, options).ConfigureAwait(false);
        response.ResponseMessage?.EnsureSuccessStatusCode();

        if (response.Content is null)
            return null;

        return Helpers.DeserializeBody<GenerateLinkResponse>(response);
    }

    /// <inheritdoc />
    [ImplementedCapability("auth.admin.list_mfa_factors")]
    public async Task<MfaAdminListFactorsResponse?> ListFactors(MfaAdminListFactorsParams listFactorsParams)
    {
        var response = await this.api.ListFactors(this.serviceKey, listFactorsParams).ConfigureAwait(false);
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

    [ImplementedCapability("auth.admin.delete_mfa_factor")]
    public async Task<MfaAdminDeleteFactorResponse?> DeleteFactor(MfaAdminDeleteFactorParams deleteFactorParams) => await this.api.DeleteFactor(this.serviceKey, deleteFactorParams).ConfigureAwait(false);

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
