using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Postgrest.Tests.Models;
using Postgrest.Tests.Support;
using Supabase.Postgrest;
using Supabase.Postgrest.Exceptions;
using Supabase.Postgrest.RetryTransientFailures;
using Supabase.TestSupport;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Postgrest.Tests.RetryTransientFailures;

/// <summary>
///     The settings of the default retry rule (database.configuration.auto_retry): <see cref="ClientOptions.AutoRetry" />,
///     enabled by default, switches retries for every request, and <c>Retry</c> replaces that switch for the next request in
///     either direction.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class RetryOverrideTests
{
    private const int AttemptsOfARetriedRequest = 2;

    private readonly FakeTimeProvider clock = new();
    private readonly LogCapture logs = new();
    private WireMockServer server = null!;
    private ScheduledRetries retries = null!;

    [TestInitialize]
    public void SetUp()
    {
        this.server = WireMockServer.Start();
        this.retries = new ScheduledRetries(this.clock, this.logs);
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().UsingGet()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
    }

    [TestCleanup]
    public void TearDown() => this.server.Stop();

    [TestMethod]
    public void AutoRetry_ShouldBeEnabled_GivenDefaultOptions() =>
        new ClientOptions().AutoRetry.Should().Be(AutoRetry.Enabled, "the per-client switch is on by default");

    [TestMethod]
    public async Task Get_ShouldSendOnce_GivenTheClientDisabledRetries()
    {
        var act = () => this.Client(AutoRetry.Disabled).Table<Todo>().Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("the per-client switch turns retries off for every request");
    }

    [TestMethod]
    public async Task Get_ShouldRetry_GivenTheRequestEnabledRetriesOnADisabledClient()
    {
        await this.retries.RunUntilCompleted(this.Client(AutoRetry.Disabled).Table<Todo>().Retry(AutoRetry.Enabled).Get());
        this.server.LogEntries.Should().HaveCount(AttemptsOfARetriedRequest, "the per-request override turns retries on for one request");
    }

    [TestMethod]
    public async Task Get_ShouldSendOnce_GivenTheRequestDisabledRetries()
    {
        var act = () => this.Client(AutoRetry.Enabled).Table<Todo>().Retry(AutoRetry.Disabled).Get();
        await act.Should().ThrowAsync<PostgrestException>();
        this.server.LogEntries.Should().ContainSingle("the per-request override turns retries off for one request");
    }

    [TestMethod]
    public async Task Get_ShouldFollowTheClient_GivenTheOverrideServedThePreviousRequest()
    {
        this.RespondUnavailableTwiceThenRows();
        var table = this.Client(AutoRetry.Enabled).Table<Todo>();
        var once = () => table.Retry(AutoRetry.Disabled).Get();
        await once.Should().ThrowAsync<PostgrestException>();
        await this.retries.RunUntilCompleted(table.Get());
        this.server.LogEntries.Should().HaveCount(1 + AttemptsOfARetriedRequest, "an override applies only to the next request");
    }

    private void RespondUnavailableTwiceThenRows()
    {
        this.server.Reset();
        this.server.Given(Request.Create().UsingGet()).InScenario("twice").WillSetStateTo("once")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().UsingGet()).InScenario("twice").WhenStateIs("once").WillSetStateTo("recovered")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().UsingGet()).InScenario("twice").WhenStateIs("recovered")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("[]"));
    }

    private Client Client(AutoRetry autoRetry) =>
        new(this.server.Url!, new ClientOptions { AutoRetry = autoRetry, TimeProvider = this.clock, Logger = this.logs.Logger });
}
