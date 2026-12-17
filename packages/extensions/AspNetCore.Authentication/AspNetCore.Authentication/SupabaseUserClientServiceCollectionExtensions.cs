using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Supabase.Extensions.DependencyInjection;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Registers <see cref="IUserSupabaseClient"/>, which calls Supabase as the user of the current HTTP request.
/// </summary>
public static class SupabaseUserClientServiceCollectionExtensions
{
    private const string HttpClientName = "Supabase.User";
    private const string AccessTokenName = "access_token";

    /// <summary>
    /// Registers a scoped <see cref="IUserSupabaseClient"/> for the project of a scheme added with
    /// <see cref="SupabaseAuthenticationBuilderExtensions.AddSupabaseJwtBearer(AuthenticationBuilder, Action{SupabaseJwtBearerOptions})"/>.
    /// It uses the scheme's <see cref="SupabaseJwtBearerOptions.Url"/> and
    /// <see cref="SupabaseJwtBearerOptions.PublishableKey"/>, and sends the access token the scheme authenticated the
    /// request with. A request the scheme did not authenticate calls Supabase with the publishable key only, as the
    /// anon role. It is registered under no other type, so it never resolves as a client registered with
    /// <c>AddSupabase</c>.
    /// </summary>
    /// <param name="services">The service collection to add the registration to.</param>
    /// <param name="authenticationScheme">The name of the Supabase authentication scheme.</param>
    /// <param name="configureOptions">
    /// Configures the <see cref="SupabaseOptions"/> of each client. Its <see cref="SupabaseOptions.HttpClient"/> and
    /// Storage HTTP clients are replaced with clients from <c>IHttpClientFactory</c>, and its
    /// <see cref="SupabaseOptions.ThirdPartyAccessToken"/> with the request's access token.
    /// </param>
    /// <returns>The same <paramref name="services"/>, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// <see cref="IUserSupabaseClient"/> is resolved outside an HTTP request, or no Supabase scheme is named
    /// <paramref name="authenticationScheme"/>.
    /// </exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication().AddSupabaseJwtBearer(builder.Configuration.GetSection("Supabase"));
    /// builder.Services.AddSupabaseUserClient();
    ///
    /// app.MapGet("/todos", async (IUserSupabaseClient supabase) =>
    ///     (await supabase.From<Todo>().Get()).Models)
    ///     .RequireAuthorization();
    /// ]]></code>
    /// </example>
    public static IServiceCollection AddSupabaseUserClient(
        this IServiceCollection services,
        string authenticationScheme = JwtBearerDefaults.AuthenticationScheme,
        Action<SupabaseOptions>? configureOptions = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(authenticationScheme);
        void Configure(IServiceProvider _, SupabaseOptions options) => configureOptions?.Invoke(options);
        services.AddHttpContextAccessor();
        services.PostConfigure<JwtBearerOptions>(authenticationScheme, jwtBearer => jwtBearer.SaveToken = true);
        SupabaseServiceCollectionExtensions.AddHttpClients(services, HttpClientName, Configure);
        services.AddScoped<IUserSupabaseClient>(sp => CreateClient(sp, authenticationScheme, Configure));
        return services;
    }

    private static UserSupabaseClient CreateClient(IServiceProvider services, string authenticationScheme, Action<IServiceProvider, SupabaseOptions> configure)
    {
        var httpContext = services.GetRequiredService<IHttpContextAccessor>().HttpContext
            ?? throw new InvalidOperationException($"{nameof(IUserSupabaseClient)} can only be resolved while handling an HTTP request.");
        var project = services.GetRequiredService<IOptionsMonitor<SupabaseJwtBearerOptions>>().Get(authenticationScheme);
        if (string.IsNullOrEmpty(project.Url))
            throw new InvalidOperationException(
                $"{nameof(AddSupabaseUserClient)} found no Supabase authentication scheme named '{authenticationScheme}'. Register it with AddSupabaseJwtBearer.");
        var client = SupabaseServiceCollectionExtensions.CreateClient(services, HttpClientName, project.Url, project.PublishableKey, (sp, options) =>
        {
            configure(sp, options);
            options.ThirdPartyAccessToken = _ => AccessTokenAsync(httpContext, authenticationScheme);
        });
        return new UserSupabaseClient(client);
    }

    private static Task<string?> AccessTokenAsync(HttpContext httpContext, string authenticationScheme) =>
        httpContext.GetTokenAsync(authenticationScheme, AccessTokenName);
}
