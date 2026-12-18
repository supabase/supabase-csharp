using System;
using System.Net.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Supabase.AspNetCore.Authentication;

/// <summary>
/// Secures an ASP.NET Core API with the access tokens Supabase Auth issues to signed-in users.
/// </summary>
public static class SupabaseAuthenticationBuilderExtensions
{
    /// <summary>
    /// Adds the <c>Bearer</c> authentication scheme, validating Supabase Auth access tokens with settings bound from
    /// <paramref name="configuration"/>. Tokens must be signed with one of the project's signing keys, or verified by the
    /// project's Auth server when no fetched key matches them (legacy JWT secret, rotated key), issued by the project's
    /// Auth server, meant for one of <see cref="SupabaseJwtBearerOptions.Audiences"/>, and unexpired. Supabase claim names are kept as
    /// they are (<c>sub</c>, <c>role</c>, <c>aal</c>, ...), and the <see cref="SupabasePolicies"/> are registered.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="configuration">The section holding the <see cref="SupabaseJwtBearerOptions"/>, for example <c>Configuration.GetSection("Supabase")</c>.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the bound <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication()
    ///     .AddSupabaseJwtBearer(builder.Configuration.GetSection("Supabase"));
    /// builder.Services.AddAuthorization();
    ///
    /// var app = builder.Build();
    /// app.MapGet("/me", (ClaimsPrincipal user) => user.GetSupabaseUserId())
    ///     .RequireAuthorization(SupabasePolicies.NonAnonymousUser);
    /// ]]></code>
    /// </example>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, IConfiguration configuration) =>
        builder.AddSupabaseJwtBearer(JwtBearerDefaults.AuthenticationScheme, configuration, KeepJwtBearerDefaults);

    /// <summary>
    /// Adds the <c>Bearer</c> authentication scheme like <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, IConfiguration)"/>,
    /// then lets <paramref name="configureJwtBearer"/> change the underlying <see cref="JwtBearerOptions"/>, events included.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="configuration">The section holding the <see cref="SupabaseJwtBearerOptions"/>, for example <c>Configuration.GetSection("Supabase")</c>.</param>
    /// <param name="configureJwtBearer">Changes the <see cref="JwtBearerOptions"/>. It runs after the Supabase defaults are applied, so what it sets wins.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the bound <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication()
    ///     .AddSupabaseJwtBearer(builder.Configuration.GetSection("Supabase"),
    ///         jwtBearer => jwtBearer.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30));
    /// ]]></code>
    /// </example>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, IConfiguration configuration,
        Action<JwtBearerOptions> configureJwtBearer) =>
        builder.AddSupabaseJwtBearer(JwtBearerDefaults.AuthenticationScheme, configuration, configureJwtBearer);

    /// <summary>
    /// Adds an authentication scheme named <paramref name="authenticationScheme"/> like
    /// <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, IConfiguration)"/>, for an API that already uses the
    /// <c>Bearer</c> scheme for another issuer.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="authenticationScheme">The scheme's name, for example <c>"Supabase"</c>.</param>
    /// <param name="configuration">The section holding the <see cref="SupabaseJwtBearerOptions"/>, for example <c>Configuration.GetSection("Supabase")</c>.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the bound <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication()
    ///     .AddJwtBearer(options => options.Authority = "https://login.example.com")
    ///     .AddSupabaseJwtBearer("Supabase", builder.Configuration.GetSection("Supabase"));
    ///
    /// app.MapGet("/me", (ClaimsPrincipal user) => user.GetSupabaseUserId())
    ///     .RequireAuthorization(policy => policy.AddAuthenticationSchemes("Supabase").RequireAuthenticatedUser());
    /// ]]></code>
    /// </example>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, string authenticationScheme, IConfiguration configuration) =>
        builder.AddSupabaseJwtBearer(authenticationScheme, configuration, KeepJwtBearerDefaults);

    /// <summary>
    /// Adds an authentication scheme named <paramref name="authenticationScheme"/> like
    /// <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, IConfiguration, Action{JwtBearerOptions})"/>, for an API that
    /// already uses the <c>Bearer</c> scheme for another issuer.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="authenticationScheme">The scheme's name, for example <c>"Supabase"</c>.</param>
    /// <param name="configuration">The section holding the <see cref="SupabaseJwtBearerOptions"/>, for example <c>Configuration.GetSection("Supabase")</c>.</param>
    /// <param name="configureJwtBearer">Changes the <see cref="JwtBearerOptions"/>. It runs after the Supabase defaults are applied, so what it sets wins.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the bound <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, string authenticationScheme, IConfiguration configuration,
        Action<JwtBearerOptions> configureJwtBearer)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(authenticationScheme);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(configureJwtBearer);
        return builder.AddSupabaseScheme(authenticationScheme,
            builder.Services.AddOptions<SupabaseJwtBearerOptions>(authenticationScheme).Bind(configuration), configureJwtBearer);
    }

    /// <summary>
    /// Adds the <c>Bearer</c> authentication scheme, validating Supabase Auth access tokens with the settings
    /// <paramref name="configureOptions"/> sets. Tokens must be signed with one of the project's signing keys, or verified
    /// by the project's Auth server when no fetched key matches them (legacy JWT secret, rotated key), issued by the
    /// project's Auth server, meant for one of <see cref="SupabaseJwtBearerOptions.Audiences"/>, and unexpired. Supabase claim names
    /// are kept as they are (<c>sub</c>, <c>role</c>, <c>aal</c>, ...), and the <see cref="SupabasePolicies"/> are registered.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="configureOptions">Sets the <see cref="SupabaseJwtBearerOptions"/>.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the resulting <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication()
    ///     .AddSupabaseJwtBearer(options =>
    ///     {
    ///         options.Url = "https://xyz.supabase.co";
    ///         options.PublishableKey = builder.Configuration["Supabase:PublishableKey"]!;
    ///     });
    /// ]]></code>
    /// </example>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, Action<SupabaseJwtBearerOptions> configureOptions) =>
        builder.AddSupabaseJwtBearer(JwtBearerDefaults.AuthenticationScheme, configureOptions, KeepJwtBearerDefaults);

    /// <summary>
    /// Adds the <c>Bearer</c> authentication scheme like <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, Action{SupabaseJwtBearerOptions})"/>,
    /// then lets <paramref name="configureJwtBearer"/> change the underlying <see cref="JwtBearerOptions"/>, events included.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="configureOptions">Sets the <see cref="SupabaseJwtBearerOptions"/>.</param>
    /// <param name="configureJwtBearer">Changes the <see cref="JwtBearerOptions"/>. It runs after the Supabase defaults are applied, so what it sets wins.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the resulting <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddAuthentication()
    ///     .AddSupabaseJwtBearer(options =>
    ///         {
    ///             options.Url = "https://xyz.supabase.co";
    ///             options.PublishableKey = builder.Configuration["Supabase:PublishableKey"]!;
    ///         },
    ///         jwtBearer => jwtBearer.Events = new JwtBearerEvents { OnTokenValidated = context => Task.CompletedTask });
    /// ]]></code>
    /// </example>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, Action<SupabaseJwtBearerOptions> configureOptions,
        Action<JwtBearerOptions> configureJwtBearer) =>
        builder.AddSupabaseJwtBearer(JwtBearerDefaults.AuthenticationScheme, configureOptions, configureJwtBearer);

    /// <summary>
    /// Adds an authentication scheme named <paramref name="authenticationScheme"/> like
    /// <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, Action{SupabaseJwtBearerOptions})"/>, for an API that already
    /// uses the <c>Bearer</c> scheme for another issuer.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="authenticationScheme">The scheme's name, for example <c>"Supabase"</c>.</param>
    /// <param name="configureOptions">Sets the <see cref="SupabaseJwtBearerOptions"/>.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the resulting <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, string authenticationScheme,
        Action<SupabaseJwtBearerOptions> configureOptions) =>
        builder.AddSupabaseJwtBearer(authenticationScheme, configureOptions, KeepJwtBearerDefaults);

    /// <summary>
    /// Adds an authentication scheme named <paramref name="authenticationScheme"/> like
    /// <see cref="AddSupabaseJwtBearer(AuthenticationBuilder, Action{SupabaseJwtBearerOptions}, Action{JwtBearerOptions})"/>,
    /// for an API that already uses the <c>Bearer</c> scheme for another issuer.
    /// </summary>
    /// <param name="builder">The authentication builder from <c>AddAuthentication()</c>.</param>
    /// <param name="authenticationScheme">The scheme's name, for example <c>"Supabase"</c>.</param>
    /// <param name="configureOptions">Sets the <see cref="SupabaseJwtBearerOptions"/>.</param>
    /// <param name="configureJwtBearer">Changes the <see cref="JwtBearerOptions"/>. It runs after the Supabase defaults are applied, so what it sets wins.</param>
    /// <returns>The same <paramref name="builder"/>, so calls can be chained.</returns>
    /// <exception cref="OptionsValidationException">At startup, when the resulting <see cref="SupabaseJwtBearerOptions"/> are invalid.</exception>
    public static AuthenticationBuilder AddSupabaseJwtBearer(this AuthenticationBuilder builder, string authenticationScheme,
        Action<SupabaseJwtBearerOptions> configureOptions, Action<JwtBearerOptions> configureJwtBearer)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrEmpty(authenticationScheme);
        ArgumentNullException.ThrowIfNull(configureJwtBearer);
        return builder.AddSupabaseScheme(authenticationScheme,
            builder.Services.AddOptions<SupabaseJwtBearerOptions>(authenticationScheme).Configure(configureOptions), configureJwtBearer);
    }

    private static AuthenticationBuilder AddSupabaseScheme(this AuthenticationBuilder builder, string authenticationScheme,
        OptionsBuilder<SupabaseJwtBearerOptions> supabaseOptions, Action<JwtBearerOptions> configureJwtBearer)
    {
        supabaseOptions.ValidateOnStartup();
        var jwtBearerOptions = builder.Services.AddOptions<JwtBearerOptions>(authenticationScheme)
            .Configure<IOptionsMonitor<SupabaseJwtBearerOptions>>((jwtBearer, supabase) =>
                SupabaseJwtBearerDefaults.Apply(jwtBearer, supabase.Get(authenticationScheme)));
        builder.Services.Configure<AuthorizationOptions>(SupabasePolicies.AddTo);
        builder.Services.AddHttpClient(SupabaseJwtBearerEvents.AuthServerClientName);
        builder.AddJwtBearer(authenticationScheme, configureJwtBearer);
        jwtBearerOptions.PostConfigure<IOptionsMonitor<SupabaseJwtBearerOptions>, ILoggerFactory, IHttpClientFactory>((jwtBearer, supabase, loggerFactory, httpClients) =>
            SupabaseJwtBearerEvents.Attach(jwtBearer, supabase.Get(authenticationScheme), loggerFactory, httpClients));
        return builder;
    }

    private static void KeepJwtBearerDefaults(JwtBearerOptions jwtBearer)
    {
    }
}
