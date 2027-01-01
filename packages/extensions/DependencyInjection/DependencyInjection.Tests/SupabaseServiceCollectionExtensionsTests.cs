using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using Supabase;
using Supabase.Extensions.DependencyInjection;
using Supabase.Gotrue.Interfaces;
using Supabase.Postgrest.RetryTransientFailures;
using Session = Supabase.Gotrue.Session;

namespace DependencyInjection.Tests;

/// <summary>
/// <see cref="SupabaseServiceCollectionExtensions"/>.<c>AddSupabase</c> adds no new injection seams of its own —
/// every knob it touches (<c>ClientOptions.HttpClient</c> per package, Storage's three named clients,
/// <see cref="SupabaseOptions"/>' passthrough) already exists and is covered elsewhere. These tests instead
/// pin the two things that are actually new: that the wiring reaches every sub-client correctly, and — the
/// entire point of this package — that <see cref="IHttpClientFactory"/> genuinely pools the underlying
/// transport across resolutions instead of the SDK building a fresh one per <c>Client</c>.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SupabaseServiceCollectionExtensionsTests
{
    private const string SupabaseUrl = "http://localhost:54321";
    private const string SupabaseKey = "test-key";

    [TestMethod]
    public void AddSupabase_ShouldResolveAClientAndEverySubClient()
    {
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;

        sp.GetRequiredService<Client>().Should().NotBeNull();
        sp.GetRequiredService<Client>().Auth.Should().NotBeNull();
        sp.GetRequiredService<Client>().Postgrest.Should().NotBeNull();
        sp.GetRequiredService<Client>().Storage.Should().NotBeNull();
        sp.GetRequiredService<Client>().Functions.Should().NotBeNull();
        sp.GetRequiredService<Client>().Realtime.Should().NotBeNull();
    }

    [TestMethod]
    public void AddSupabase_ShouldWireFactoryCreatedHttpClients_IntoAuthPostgrestFunctionsAndStorage()
    {
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<Client>();

        client.Auth.Options.HttpClient.Should().NotBeNull("Auth must send through the factory-pooled client, not build its own");
        client.Postgrest.Options.HttpClient.Should().NotBeNull("Postgrest must send through the factory-pooled client, not build its own");
        ((Supabase.Functions.Client) client.Functions).Options.HttpClient.Should().NotBeNull("Functions must send through the factory-pooled client, not build its own");
        client.Auth.Options.HttpClient.Should().BeSameAs(client.Postgrest.Options.HttpClient,
            "Auth, Postgrest and Functions share one named client, not one each");

        client.Storage.Options.HttpRequestClient.Should().NotBeNull();
        client.Storage.Options.HttpUploadClient.Should().NotBeNull();
        client.Storage.Options.HttpDownloadClient.Should().NotBeNull();
        client.Storage.Options.HttpRequestClient.Should().NotBeSameAs(client.Storage.Options.HttpUploadClient,
            "Storage's request/upload/download clients are independently named — a shared instance would collapse their independent timeout profiles");
    }

    [TestMethod]
    public void AddSupabase_ShouldKeepStorageOnItsOwnNamedClients_NotTheSharedOne()
    {
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<Client>();

        new[] { client.Storage.Options.HttpRequestClient, client.Storage.Options.HttpUploadClient, client.Storage.Options.HttpDownloadClient }
            .Should().NotContain(client.Auth.Options.HttpClient,
                "explicit Storage clients win over the shared client, keeping their independent timeout profiles");
    }

    [TestMethod]
    public void AddSupabase_ShouldApplyConfigureOptions_ButOverwriteAnyHttpClientItSets()
    {
        var callerSuppliedClient = new HttpClient();
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey, options =>
        {
            options.PostgrestAutoRetry = AutoRetry.Disabled;
            options.HttpClient = callerSuppliedClient;
        });
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<Client>();

        client.Postgrest.Options.AutoRetry.Should().Be(AutoRetry.Disabled, "plain configuration must reach the sub-clients unchanged");
        client.Postgrest.Options.HttpClient.Should().NotBeSameAs(callerSuppliedClient,
            "AddSupabase must supply the factory-pooled client even if configureOptions set one directly — that overwrite is documented on the method");
    }

    [TestMethod]
    public void AddSupabase_ShouldReuseThePooledHandler_AcrossMultipleScopes()
    {
        CountingHandler.ConstructedCount = 0;
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey);
        services.AddHttpClient("Supabase").AddHttpMessageHandler(() => new CountingHandler());

        using var provider = services.BuildServiceProvider();

        using (var scope1 = provider.CreateScope())
            _ = scope1.ServiceProvider.GetRequiredService<Client>();

        using (var scope2 = provider.CreateScope())
            _ = scope2.ServiceProvider.GetRequiredService<Client>();

        CountingHandler.ConstructedCount.Should().Be(1,
            "the handler pipeline must be pooled across scope disposal, not rebuilt per Client resolution — " +
            "that pooling is the actual socket-exhaustion fix this package exists for");
    }

    [TestMethod]
    public void AddSupabase_ShouldKeepTheDefaultUseProxy_GivenNoProxy()
    {
        HttpMessageHandler? primary = null;
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey);
        services.AddHttpClient("Supabase").ConfigurePrimaryHttpMessageHandler((handler, _) => primary = handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<Client>();

        primary.Should().BeAssignableTo<HttpClientHandler>().Which.UseProxy.Should().BeTrue(
            "UseProxy must stay at its default without a proxy, setting it throws on Blazor WebAssembly and iOS (#484)");
    }

    [TestMethod]
    public async Task AddSupabase_ShouldUseTheSessionHandlerResolvedFromTheScope_GivenConfigureOptionsWithServices()
    {
        var persistence = Substitute.For<IGotrueSessionPersistence<Session>>();
        var services = new ServiceCollection();
        services.AddScoped(_ => persistence);
        services.AddSupabase(SupabaseUrl, SupabaseKey, (sp, options) => options.SessionHandler = sp.GetRequiredService<IGotrueSessionPersistence<Session>>());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<Client>().Auth.LoadSessionAsync();
        await persistence.Received(1).LoadSessionAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public void AddSupabase_ShouldApplyTheConfiguredProxy_ToTheSharedAndStorageHandlers()
    {
        var proxy = new WebProxy("http://proxy.local:8080");
        var storageProxy = new WebProxy("http://storage-proxy.local:8080");
        HttpMessageHandler? shared = null;
        HttpMessageHandler? storage = null;
        HttpMessageHandler? upload = null;
        HttpMessageHandler? download = null;
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey, (_, options) =>
        {
            options.Proxy = proxy;
            options.StorageClientOptions.Proxy = storageProxy;
        });
        services.AddHttpClient("Supabase").ConfigurePrimaryHttpMessageHandler((handler, _) => shared = handler);
        services.AddHttpClient("Supabase.Storage.Request").ConfigurePrimaryHttpMessageHandler((handler, _) => storage = handler);
        services.AddHttpClient("Supabase.Storage.Upload").ConfigurePrimaryHttpMessageHandler((handler, _) => upload = handler);
        services.AddHttpClient("Supabase.Storage.Download").ConfigurePrimaryHttpMessageHandler((handler, _) => download = handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<Client>();
        using var assertions = new AssertionScope();
        shared.Should().BeAssignableTo<HttpClientHandler>().Which.Proxy.Should().BeSameAs(proxy, "the configured proxy reaches the pooled handler");
        new[] { storage, upload, download }.Should().AllSatisfy(handler =>
            handler.Should().BeAssignableTo<HttpClientHandler>().Which.Proxy.Should().BeSameAs(storageProxy, "Storage keeps its own proxy"));
    }

    [TestMethod]
    public void AddSupabase_ShouldApplyTheSharedProxyToTheStorageRequestHandler_GivenNoStorageProxy()
    {
        var proxy = new WebProxy("http://proxy.local:8080");
        HttpMessageHandler? storage = null;
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey, (_, options) => options.Proxy = proxy);
        services.AddHttpClient("Supabase.Storage.Request").ConfigurePrimaryHttpMessageHandler((handler, _) => storage = handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        _ = scope.ServiceProvider.GetRequiredService<Client>();
        storage.Should().BeAssignableTo<HttpClientHandler>().Which.Proxy.Should().BeSameAs(proxy);
    }

    [TestMethod]
    public void AddSupabase_ShouldApplyTheConfiguredStorageTimeouts_ToTheirClients()
    {
        var requestTimeout = TimeSpan.FromSeconds(11);
        var uploadTimeout = TimeSpan.FromSeconds(22);
        var downloadTimeout = TimeSpan.FromSeconds(33);
        var services = new ServiceCollection();
        services.AddSupabase(SupabaseUrl, SupabaseKey, options =>
        {
            options.StorageClientOptions.HttpRequestTimeout = requestTimeout;
            options.StorageClientOptions.HttpUploadTimeout = uploadTimeout;
            options.StorageClientOptions.HttpDownloadTimeout = downloadTimeout;
        });
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<Client>().Storage.Options;
        new[] { storage.HttpRequestClient!.Timeout, storage.HttpUploadClient!.Timeout, storage.HttpDownloadClient!.Timeout }
            .Should().Equal(new[] { requestTimeout, uploadTimeout, downloadTimeout },
                "each Storage client keeps the timeout profile configured for it");
    }

    private sealed class CountingHandler : DelegatingHandler
    {
        public static int ConstructedCount;

        public CountingHandler() => Interlocked.Increment(ref ConstructedCount);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
