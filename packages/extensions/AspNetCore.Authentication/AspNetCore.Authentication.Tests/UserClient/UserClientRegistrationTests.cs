using System;
using System.Net;
using System.Net.Http;
using AspNetCore.Authentication.Tests.Support;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase;
using Supabase.AspNetCore.Authentication;
using Supabase.Postgrest.Interfaces;

namespace AspNetCore.Authentication.Tests.UserClient;

/// <summary>
/// What <c>AddSupabaseUserClient</c> registers, and where <see cref="IUserSupabaseClient"/> cannot be resolved.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class UserClientRegistrationTests
{
    [TestMethod]
    public void AddSupabaseUserClient_ShouldRegisterNoOtherClient()
    {
        using var services = UserClientServices().BuildServiceProvider();
        using var scope = services.CreateScope();
        using (new AssertionScope())
        {
            scope.ServiceProvider.GetService<Client>().Should().BeNull("a secret-key client must never resolve as the user's");
            scope.ServiceProvider.GetService<IPostgrestClient>().Should().BeNull();
        }
    }

    [TestMethod]
    public void AddSupabaseUserClient_ShouldThrow_GivenNoHttpRequest()
    {
        using var services = UserClientServices().BuildServiceProvider();
        using var scope = services.CreateScope();
        var resolve = () => scope.ServiceProvider.GetRequiredService<IUserSupabaseClient>();
        resolve.Should().Throw<InvalidOperationException>().WithMessage("IUserSupabaseClient can only be resolved while handling an HTTP request.");
    }

    [TestMethod]
    public void AddSupabaseUserClient_ShouldApplyTheConfiguredProxy_GivenSharedAndStorageProxies()
    {
        var proxy = new WebProxy("http://proxy.local:8080");
        var storageProxy = new WebProxy("http://storage-proxy.local:8080");
        HttpMessageHandler? shared = null;
        HttpMessageHandler? storage = null;
        var services = UserClientServices(options =>
        {
            options.Proxy = proxy;
            options.StorageClientOptions.Proxy = storageProxy;
        });
        services.AddHttpClient("Supabase.User").ConfigurePrimaryHttpMessageHandler((handler, _) => shared = handler);
        services.AddHttpClient("Supabase.User.Storage.Request").ConfigurePrimaryHttpMessageHandler((handler, _) => storage = handler);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext();
        _ = scope.ServiceProvider.GetRequiredService<IUserSupabaseClient>();
        using var assertions = new AssertionScope();
        shared.Should().BeAssignableTo<HttpClientHandler>().Which.Proxy.Should().BeSameAs(proxy, "the configured proxy reaches the pooled handler");
        storage.Should().BeAssignableTo<HttpClientHandler>().Which.Proxy.Should().BeSameAs(storageProxy, "Storage keeps its own proxy");
    }

    private static IServiceCollection UserClientServices(Action<SupabaseOptions>? configureOptions = null)
    {
        var services = new ServiceCollection();
        services.AddAuthentication().AddSupabaseJwtBearer(options =>
        {
            options.Url = FakeSupabaseProject.Url;
            options.PublishableKey = FakeSupabaseProject.PublishableKey;
        });
        return services.AddSupabaseUserClient(configureOptions: configureOptions);
    }
}
