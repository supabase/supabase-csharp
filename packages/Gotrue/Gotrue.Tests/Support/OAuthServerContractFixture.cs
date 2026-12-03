#region

using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Gotrue;
using Supabase.Gotrue.Interfaces;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

#endregion

namespace Gotrue.Tests.Support;

/// <summary>
///     Base fixture for contract tests of the signed-in user's OAuth server operations: a signed-in client pointed at a
///     stubbed auth server, with helpers to answer a route and to sign the user out.
/// </summary>
public abstract class OAuthServerContractFixture
{
    internal MockGotrueServer Server { get; private set; } = null!;
    protected IGotrueClient<User, Session> Client { get; private set; } = null!;

    [TestInitialize]
    public async Task InitializeSignedInClient()
    {
        this.Server = new MockGotrueServer();
        this.Client = await SignedInClients.Create(this.Server);
    }

    [TestCleanup]
    public void DisposeServer() => this.Server.Dispose();

    protected IGotrueClient<User, Session> SignedOutClient => TestClients.Against(this.Server);

    protected static string BearerOfSignedInUser => $"Bearer {SignedInClients.AccessToken}";

    internal void Answer(IRequestBuilder request, HttpStatusCode status, string body) =>
        this.Server.Given(request).RespondWith(Response.Create().WithStatusCode((int) status).WithHeader("Content-Type", "application/json").WithBody(body));
}
