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
    private const string StorageRequestSuffix = ".Storage.Request";
    private const string StorageUploadSuffix = ".Storage.Upload";
    private const string StorageDownloadSuffix = ".Storage.Download";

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
    /// Configures the <see cref="SupabaseOptions"/> of each new <see cref="Supabase.Client"/>. It runs for
    /// every scope, and each time <see cref="IHttpClientFactory"/> builds a handler, to read the proxy. The
    /// <see cref="SupabaseOptions.HttpClient"/> and the Storage <c>HttpRequestClient</c>,
    /// <c>HttpUploadClient</c> and <c>HttpDownloadClient</c> set here are replaced with clients from
    /// <see cref="IHttpClientFactory"/>. The <see cref="SupabaseOptions.Proxy"/>, Storage proxy and Storage
    /// timeouts set here are applied to those clients. When <see cref="SupabaseOptions.LoggerFactory"/> is not
    /// set, the <see cref="ILoggerFactory"/> registered in the container is used.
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
        Action<SupabaseOptions>? configureOptions = null) =>
        services.AddSupabase(supabaseUrl, supabaseKey, (_, options) => configureOptions?.Invoke(options));

    /// <summary>
    /// Registers a scoped <see cref="Supabase.Client"/> and each of its sub-clients under its interface
    /// type, like <see cref="AddSupabase(IServiceCollection, string, string, Action{SupabaseOptions})"/>,
    /// and gives <paramref name="configure"/> the container's services, so options such as
    /// <see cref="SupabaseOptions.SessionHandler"/> can be built from registered dependencies.
    /// </summary>
    /// <param name="services">The service collection to add the registrations to.</param>
    /// <param name="supabaseUrl">The project's Supabase URL, for example <c>https://xyz.supabase.co</c>.</param>
    /// <param name="supabaseKey">The project's anon or service-role API key.</param>
    /// <param name="configure">
    /// Configures the <see cref="SupabaseOptions"/> of each new <see cref="Supabase.Client"/> from the
    /// <see cref="IServiceProvider"/> it receives. It runs for every scope with that scope's services, and
    /// each time <see cref="IHttpClientFactory"/> builds a handler, with the handler's own scope, to read the
    /// proxy. Anything built from scoped services therefore lives as long as the scope: a request in
    /// ASP.NET Core, a circuit in Blazor Server, the app in Blazor WebAssembly. The
    /// <see cref="SupabaseOptions.HttpClient"/> and the Storage <c>HttpRequestClient</c>,
    /// <c>HttpUploadClient</c> and <c>HttpDownloadClient</c> set here are replaced with clients from
    /// <see cref="IHttpClientFactory"/>. The <see cref="SupabaseOptions.Proxy"/>, Storage proxy and Storage
    /// timeouts set here are applied to those clients. When <see cref="SupabaseOptions.LoggerFactory"/> is not
    /// set, the <see cref="ILoggerFactory"/> registered in the container is used.
    /// </param>
    /// <returns>The same <paramref name="services"/>, so calls can be chained.</returns>
    /// <example>
    /// <code><![CDATA[
    /// builder.Services.AddScoped<IGotrueSessionPersistence<Session>, LocalStorageSessionPersistence>();
    /// builder.Services.AddSupabase(
    ///     supabaseUrl: "https://xyz.supabase.co",
    ///     supabaseKey: builder.Configuration["Supabase:Key"]!,
    ///     configure: (services, options) =>
    ///         options.SessionHandler = services.GetRequiredService<IGotrueSessionPersistence<Session>>());
    /// ]]></code>
    /// </example>
    public static IServiceCollection AddSupabase(
        this IServiceCollection services,
        string supabaseUrl,
        string supabaseKey,
        Action<IServiceProvider, SupabaseOptions> configure)
    {
        AddHttpClients(services, HttpClientName, configure);
        services.AddScoped(sp => CreateClient(sp, HttpClientName, supabaseUrl, supabaseKey, configure));
        services.AddScoped(sp => sp.GetRequiredService<Client>().Auth);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Postgrest);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Storage);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Functions);
        services.AddScoped(sp => sp.GetRequiredService<Client>().Realtime);
        return services;
    }

    internal static void AddHttpClients(IServiceCollection services, string name, Action<IServiceProvider, SupabaseOptions> configure)
    {
        services.AddHttpClient(name)
            .ConfigurePrimaryHttpMessageHandler(sp => DefaultHttpClientFactory.CreateHandler(ConfiguredOptions(sp, configure).Proxy));
        AddStorageHttpClient(services, name + StorageRequestSuffix, configure);
        AddStorageHttpClient(services, name + StorageUploadSuffix, configure);
        AddStorageHttpClient(services, name + StorageDownloadSuffix, configure);
    }

    internal static Client CreateClient(IServiceProvider services, string name, string supabaseUrl, string supabaseKey, Action<IServiceProvider, SupabaseOptions> configure)
    {
        var factory = services.GetRequiredService<IHttpClientFactory>();
        var options = ConfiguredOptions(services, configure);
        var storage = options.StorageClientOptions;
        options.LoggerFactory ??= services.GetService<ILoggerFactory>();
        options.HttpClient = factory.CreateClient(name);
        storage.HttpRequestClient = CreateClientWithTimeout(factory, name + StorageRequestSuffix, storage.HttpRequestTimeout);
        storage.HttpUploadClient = CreateClientWithTimeout(factory, name + StorageUploadSuffix, storage.HttpUploadTimeout);
        storage.HttpDownloadClient = CreateClientWithTimeout(factory, name + StorageDownloadSuffix, storage.HttpDownloadTimeout);
        return new Client(supabaseUrl, supabaseKey, options);
    }

    private static void AddStorageHttpClient(IServiceCollection services, string name, Action<IServiceProvider, SupabaseOptions> configure) =>
        services.AddHttpClient(name)
            .ConfigurePrimaryHttpMessageHandler(sp =>
            {
                var options = ConfiguredOptions(sp, configure);
                return DefaultHttpClientFactory.CreateHandler(options.StorageClientOptions.Proxy ?? options.Proxy);
            });

    private static SupabaseOptions ConfiguredOptions(IServiceProvider services, Action<IServiceProvider, SupabaseOptions> configure)
    {
        var options = new SupabaseOptions();
        configure(services, options);
        return options;
    }

    private static HttpClient CreateClientWithTimeout(IHttpClientFactory factory, string name, TimeSpan timeout)
    {
        var client = factory.CreateClient(name);
        client.Timeout = timeout;
        return client;
    }
}
