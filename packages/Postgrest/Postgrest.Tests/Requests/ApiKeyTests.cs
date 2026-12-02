using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;

namespace Postgrest.Tests.Requests;

/// <summary>
///     A client given the project API key in <see cref="ClientOptions.Headers" /> queries the local stack: the key travels
///     as the <c>apikey</c> header only, so PostgREST never reads it as a filter.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class ApiKeyTests
{
    [TestMethod]
    public async Task Get_ShouldReturnRows_GivenTheApiKeyInTheHeaders()
    {
        var client = LocalStack.Client(new ClientOptions { Headers = new Dictionary<string, string> { { "apikey", LocalStack.AnonKey } } });
        var response = await client.Table<User>().Get();
        response.Models.Should().NotBeEmpty("an apikey query parameter would reach PostgREST as a malformed filter (PGRST100)");
    }
}
