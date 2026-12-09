using System;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Supabase.Core.Http;

namespace Supabase.Extensions.DependencyInjection;

/// <summary>
/// Registers a <see cref="Supabase.Client"/> and each of its sub-clients in an
/// <see cref="IServiceCollection"/>. Every client sends its requests through pooled
/// <see cref="HttpClient"/>s from <see cref="IHttpClientFactory"/>, so resolving a client per request
/// does not open a new connection per request.
/// </summary>
public static class SupabaseServiceCollectionExtensions
{
    private const string HttpClientName = "Supabase";
    private const string StorageRequestHttpClientName = "Supabase.Storage.Request";
    private const string StorageUploadHttpClientName = "Supabase.Storage.Upload";
    private const string StorageDownloadHttpClientName = "Supabase.Storage.Download";

    /// <summary>
    /// Registers a scoped <see cref="Supabase.Client"/> and each of its sub-clients under its interface
    /// type (<see cref="Client.Auth"/>, <see cref="Client.Postgrest"/>, <see cref="Client.Storage"/>,
    /// <see cref="Client.Functions"/> and <see cref="Client.Realtime"/>), so a handler can inject only the
    /// one it needs. All of them use <see cref="HttpClient"/>s created by <see cref="IHttpClientFactory"/>.
    /// </summary>
    /// <param name="services">The service collection to add the registrations to.</param>
    /// <param name="supabaseUrl">The project's Supabase URL, for example <c>https://xyz.supabase.co</c>.</param>
    /// <param name="supabaseKey">The project's anon or service-role API key.</param>
    /// <param name="configureOptions">
    /// Configures the <see cref="SupabaseOptions"/> of each new <see cref="Supabase.Client"/>. It runs once
    /// at registration to read the proxy and timeout settings, and again for every scope. The
    /// <see cref="SupabaseOptions.HttpClient"/> and the Storage <c>HttpRequestClient</c>,
    /// <c>HttpUploadClient</c> and <c>HttpDownloadClient</c> set here are replaced with clients from
    /// <see cref="IHttpClientFactory"/>. The <see cref="SupabaseOptions.Proxy"/> and Storage proxy set here
    /// are applied to those clients. When <see cref="SupabaseOptions.LoggerFactory"/> is not set, the
    /// <see cref="ILoggerFactory"/> registered in the container is used.
    /// </param>
    /// <returns>The same <paramref name="services"/>, so calls can be chained.</returns>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddSupabase(
    ///     supabaseUrl: "https://xyz.supabase.co",
    ///     supabaseKey: builder.Configuration["Supabase:Key"]!,
    ///     configureOptions: options => options.AutoConnectRealtime = true);
    ///
    /// app.MapGet("/todos", async (IPostgrestClient postgrest) =>
    ///     await postgrest.Table<Todo>().Get());
    /// ]]></code>
    /// </example>
    public static IServiceCollection AddSupabase(
        this IServiceCollection services,
        string supabaseUrl,
        string supabaseKey,
        Action<SupabaseOptions>? configureOptions = null)
    {
        // Read once, purely for the static (non-per-request) proxy/timeout config below — never handed
        // to a Client instance. The Client actually constructed per scope gets its own fresh
        // SupabaseOptions further down, so concurrent scopes never race over shared mutable options.
        var seed = new SupabaseOptions();
        configureOptions?.Invoke(seed);

        services.AddHttpClient(HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => DefaultHttpClientFactory.CreateHandler(seed.Proxy));

        services.AddHttpClient(StorageRequestHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => DefaultHttpClientFactory.CreateHandler(seed.StorageClientOptions.Proxy))
            .ConfigureHttpClient(c => c.Timeout = seed.StorageClientOptions.HttpRequestTimeout);

        services.AddHttpClient(StorageUploadHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => DefaultHttpClientFactory.CreateHandler(seed.StorageClientOptions.Proxy))
            .ConfigureHttpClient(c => c.Timeout = seed.StorageClientOptions.HttpUploadTimeout);

        services.AddHttpClient(StorageDownloadHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => DefaultHttpClientFactory.CreateHandler(seed.StorageClientOptions.Proxy))
            .ConfigureHttpClient(c => c.Timeout = seed.StorageClientOptions.HttpDownloadTimeout);

        services.AddScoped(sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var options = new SupabaseOptions();
            configureOptions?.Invoke(options);

            options.LoggerFactory ??= sp.GetService<ILoggerFactory>();
            options.HttpClient = factory.CreateClient(HttpClientName);
            options.StorageClientOptions.HttpRequestClient = factory.CreateClient(StorageRequestHttpClientName);
            options.StorageClientOptions.HttpUploadClient = factory.CreateClient(StorageUploadHttpClientName);
            options.StorageClientOptions.HttpDownloadClient = factory.CreateClient(StorageDownloadHttpClientName);

            return new Client(supabaseUrl, supabaseKey, options);
        });

        services.AddScoped(sp => sp.GetRequiredService<Client>().Auth);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Postgrest);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Storage);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Functions);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Realtime);

        return services;
    }
}
