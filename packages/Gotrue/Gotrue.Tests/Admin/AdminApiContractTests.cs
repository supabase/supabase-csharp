#region

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Mfa;
using WireRequest = WireMock.RequestBuilders.Request;

#endregion

namespace Gotrue.Tests.Admin;

/// <summary>
///     Contract tests for the <see cref="Api" /> admin members that take no token, which still send their request.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class AdminApiContractTests
{
    private const string ServiceKey = "service-role-jwt";
    private const string UserId = "user-1";
    private const string FactorId = "factor-1";

    private delegate Task Request(Api api);

    private static IEnumerable<object[]> Requests() =>
        new (string Name, string Body, Request Send)[]
        {
            ("ListFactors", "[]", api => api.ListFactors(ServiceKey, new MfaAdminListFactorsParams { UserId = UserId })),
            ("DeleteFactor", "{}", api => api.DeleteFactor(ServiceKey, new MfaAdminDeleteFactorParams { UserId = UserId, Id = FactorId })),
        }.Select(request => new object[] { request.Name, request.Body, request.Send });

    [TestMethod]
    [DynamicData(nameof(Requests))]
    public async Task Requests_ShouldReachTheServer(string name, string body, object request)
    {
        using var server = new MockGotrueServer();
        server.StubJson(WireRequest.Create(), body);
        await ((Request) request)(new Api(server.Url));
        server.VerifySingleReceivedRequest();
    }
}
