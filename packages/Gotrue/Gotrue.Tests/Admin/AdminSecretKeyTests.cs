#region

using System.Threading.Tasks;
using FluentAssertions;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#endregion

namespace Gotrue.Tests.Admin;

/// <summary>
///     Admin calls made with the local stack's secret key (sb_secret_) through the real API gateway, on a client
///     that also has the anon key configured as <c>apikey</c>.
/// </summary>
[TestClass]
[TestCategory("E2E")]
public class AdminSecretKeyTests
{
    [TestMethod]
    public async Task ListUsers_ShouldReturnTheUsers_GivenSecretKey() =>
        (await TestClients.AdminAgainstCliStack(TestClients.CliSecretKey).ListUsersAsync()).Should().NotBeNull("the gateway grants the service role to a secret key sent as apikey");
}
