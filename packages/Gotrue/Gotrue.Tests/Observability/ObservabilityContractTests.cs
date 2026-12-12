#region

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using FluentAssertions.Execution;
using Gotrue.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Supabase.Core.Http;
using Supabase.Gotrue;
using Supabase.Gotrue.ChallengeWebAuthnFactor;
using Supabase.Gotrue.SignInWithWeb3;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

#endregion

namespace Gotrue.Tests.Observability;

/// <summary>
///     Pins the diagnostics the SDK emits through System.Diagnostics (the "supabase.gotrue" ActivitySource
///     and Meter) and the sanitization rule that telemetry and debug output must never contain a token, JWT,
///     query string, or other secret. Exercised against a stubbed server.
/// </summary>
[TestClass]
[TestCategory("Contract")]
public class ObservabilityContractTests
{
    private const string AccessToken = "an-access-token";
    private const string RefreshTokenValue = "a-refresh-token";
    private static readonly Guid PasskeyId = Guid.Parse("5f0b6c1e-8a43-4d1f-9c7e-2b8f3e6a1d24");
    private const string FactorId = "eb505b28-b3b5-4db1-b611-12e845eeaf43";

    private readonly List<Activity> activities = new();
    private readonly List<RecordedMeasurement> measurements = new();
    private ActivityListener activityListener = null!;
    private Client client = null!;
    private MeterListener meterListener = null!;
    private MockGotrueServer server = null!;

    [TestInitialize]
    public void TestInitializer()
    {
        this.server = new MockGotrueServer();
        this.client = new Client(new ClientOptions
        {
            Url = this.server.Url,
            AutoRefreshToken = true,
            AllowUnconfirmedUserSessions = false,
            Headers = new Dictionary<string, string> { { "apikey", MockGotrueServer.ApiKey } },
        });
        this.activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == GotrueDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => this.activities.Add(activity),
        };
        ActivitySource.AddActivityListener(this.activityListener);
        this.meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == GotrueDiagnostics.SourceName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        this.meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            var tagValues = new Dictionary<string, object?>();
            foreach (var tag in tags)
            {
                tagValues[tag.Key] = tag.Value;
            }
            lock (this.measurements)
            {
                this.measurements.Add(new RecordedMeasurement(instrument.Name, instrument.Unit, value, tagValues));
            }
        });
        this.meterListener.Start();
    }

    [TestCleanup]
    public void TestCleanup()
    {
        this.client.Shutdown();
        this.activityListener.Dispose();
        this.meterListener.Dispose();
        this.server.Dispose();
    }

    [TestMethod]
    public async Task HttpSpan_ShouldRecordUrlWithoutQueryString()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.HttpTokenSpan().GetTagItem("url.full").Should().Be($"{this.server.Url}/token",
            "the query string carries grant types and credentials and must never be recorded");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldFollowOpenTelemetryHttpClientConventions()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        var httpSpan = this.HttpTokenSpan();
        httpSpan.Kind.Should().Be(ActivityKind.Client);
        httpSpan.GetTagItem("http.request.method").Should().Be("POST");
        httpSpan.GetTagItem("http.response.status_code").Should().Be(200);
    }

    [TestMethod]
    public async Task SignUpSpan_ShouldRecordTheSignUpType()
    {
        this.server.Given(Request.Create().WithPath("/signup").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody("{}"));
        await this.client.SignUpAsync(Constants.SignUpType.Phone, "+15555550123", "a-password");
        this.activities.Single(activity => activity.OperationName == "gotrue.sign_up").GetTagItem("gotrue.sign_up.type")
            .Should().Be("Phone", "the sign-up span says which credential registered");
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.refresh_token").Which;
        this.CallSpan("POST /token").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenUserIdentitiesListing()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockUserSuccess();
        await this.client.GetUserIdentitiesAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.get_user_identities").Which;
        this.CallSpan("GET /user").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeysListing()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockPasskeysSuccess();
        await this.client.ListPasskeysAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.list_passkeys").Which;
        this.CallSpan("GET /passkeys").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeyDeletion()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockPasskeyDeletionSuccess();
        await this.client.DeletePasskeyAsync(PasskeyId);
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.delete_passkey").Which;
        this.CallSpan($"DELETE /passkeys/{PasskeyId}").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeyRename()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockPasskeyRenameSuccess();
        await this.client.RenamePasskeyAsync(PasskeyId, "Work laptop");
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.rename_passkey").Which;
        this.CallSpan($"PATCH /passkeys/{PasskeyId}").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeySignInStart()
    {
        this.MockPasskeySignInSuccess("options", "sign_in_challenge.json");
        await this.client.StartPasskeySignInAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.start_passkey_sign_in").Which;
        this.CallSpan("POST /passkeys/authentication/options").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeySignIn()
    {
        this.MockPasskeySignInSuccess("verify", "signed_in_session.json");
        await this.client.SignInWithPasskeyAsync(Guid.NewGuid(), JsonDocument.Parse("{}").RootElement);
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.sign_in.passkey").Which;
        this.CallSpan("POST /passkeys/authentication/verify").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenWeb3SignIn()
    {
        this.MockWeb3SignInSuccess();
        await this.client.SignInWithWeb3Async(Web3Credentials.ForSolana("a-sign-in-message", new byte[64]));
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.sign_in.web3").Which;
        this.CallSpan("POST /token").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    [DataRow("solana")]
    [DataRow("ethereum")]
    public async Task DomainSpan_ShouldTagTheChain_GivenWeb3SignIn(string chain)
    {
        this.MockWeb3SignInSuccess();
        await this.client.SignInWithWeb3Async(chain == "solana"
            ? Web3Credentials.ForSolana("a-sign-in-message", new byte[64])
            : Web3Credentials.ForEthereum("a-sign-in-message", new string('a', 130)));
        this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.sign_in.web3").Which.GetTagItem("gotrue.web3.chain").Should().Be(chain,
            "a trace tells which chain's wallet signed in");
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeyRegistrationStart()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockPasskeyRegistrationSuccess("options", "registration_challenge.json");
        await this.client.StartPasskeyRegistrationAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.start_passkey_registration").Which;
        this.CallSpan("POST /passkeys/registration/options").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenPasskeyRegistration()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockPasskeyRegistrationSuccess("verify", "registered_passkey.json");
        await this.client.RegisterPasskeyAsync(Guid.NewGuid(), JsonDocument.Parse("{}").RootElement);
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.register_passkey").Which;
        this.CallSpan("POST /passkeys/registration/verify").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenRecoveryCodesStatusReading()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockRecoveryCodesStatusSuccess();
        await this.client.GetRecoveryCodesStatusAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.get_recovery_codes_status").Which;
        this.CallSpan("GET /factors/recovery-codes").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenRecoveryCodesGeneration()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockRecoveryCodesGenerationSuccess();
        await this.client.GenerateRecoveryCodesAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.generate_recovery_codes").Which;
        this.CallSpan("POST /factors/recovery-codes").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenRecoveryCodesUnenrollment()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockRecoveryCodesUnenrollmentSuccess();
        await this.client.UnenrollRecoveryCodesAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.unenroll_recovery_codes").Which;
        this.CallSpan("DELETE /factors/recovery-codes").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenRecoveryCodesRegeneration()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockRecoveryCodesRegenerationSuccess();
        await this.client.RegenerateRecoveryCodesAsync();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.regenerate_recovery_codes").Which;
        this.CallSpan("POST /factors/recovery-codes/regenerate").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenRecoveryCodeVerification()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockRecoveryCodeVerificationSuccess();
        await this.client.VerifyRecoveryCodeAsync("K4M9-X7QP-2AB8-HT3Z");
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.verify_recovery_code").Which;
        this.CallSpan("POST /factors/recovery-codes/verify").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenWebAuthnFactorChallenge()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockWebAuthnFactorSuccess("challenge", "ChallengeWebAuthnFactor", "creation_challenge.json");
        await this.client.ChallengeWebAuthnFactorAsync(FactorId);
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.challenge_webauthn_factor").Which;
        this.CallSpan($"POST /factors/{FactorId}/challenge").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldParentTheHttpSpan_GivenWebAuthnFactorVerification()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.MockWebAuthnFactorSuccess("verify", "VerifyWebAuthnFactor", "verified_session.json");
        await this.client.VerifyWebAuthnFactorAsync(FactorId, new WebAuthnFactorChallenge { Type = "create" }, JsonDocument.Parse("{}").RootElement);
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.verify_webauthn_factor").Which;
        this.CallSpan($"POST /factors/{FactorId}/verify").ParentSpanId.Should().Be(domainSpan.SpanId);
    }

    [TestMethod]
    public async Task HttpSpan_ShouldBeMarkedError_GivenFailedRequest()
    {
        this.MockTokenFailure();
        await FluentActions.Awaiting(this.Refresh).Should().ThrowAsync<Exception>();
        var httpSpan = this.HttpTokenSpan();
        httpSpan.Status.Should().Be(ActivityStatusCode.Error);
        httpSpan.GetTagItem("http.response.status_code").Should().Be(500);
    }

    [TestMethod]
    public async Task DomainSpan_ShouldBeMarkedError_GivenFailedRefresh()
    {
        this.MockTokenFailure();
        await FluentActions.Awaiting(this.Refresh).Should().ThrowAsync<Exception>();
        var domainSpan = this.activities.Should().ContainSingle(a => a.OperationName == "gotrue.refresh_token").Which;
        domainSpan.Status.Should().Be(ActivityStatusCode.Error,
            "a failed refresh must mark its domain span as error so a silently-swallowed background auto-refresh failure is still visible in traces (issue #91)");
    }

    [TestMethod]
    public async Task RequestDurationHistogram_ShouldRecordOncePerRequest()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.meterListener.RecordObservableInstruments();
        var measurement = this.measurements.Should().ContainSingle().Which;
        using (new AssertionScope())
        {
            measurement.Unit.Should().Be("s", "the histogram records a duration in seconds");
            measurement.Value.Should().BeGreaterThan(0);
        }
    }

    [TestMethod]
    public async Task RequestDurationHistogram_ShouldBeTheStandardHttpClientInstrument()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        this.measurements.Should().ContainSingle().Which.Instrument.Should().Be("http.client.request.duration",
            "every Supabase client records the OpenTelemetry HTTP client metric on its own meter, as Postgrest does");
    }

    [TestMethod]
    public async Task RequestDurationHistogram_ShouldCarryTheHttpClientAttributes()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        var serverUri = new Uri(this.server.Url);
        this.measurements.Should().ContainSingle().Which.Tags.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["http.request.method"] = "POST",
            ["server.address"] = serverUri.Host,
            ["server.port"] = serverUri.Port,
            ["url.scheme"] = serverUri.Scheme,
            ["http.response.status_code"] = 200,
        }, "the metric carries the OpenTelemetry HTTP client attributes and no URL path, which holds user and factor ids");
    }

    [TestMethod]
    public async Task RequestDurationHistogram_ShouldTagErrorType_GivenFailedRequest()
    {
        this.MockTokenFailure();
        await FluentActions.Awaiting(this.Refresh).Should().ThrowAsync<Exception>();
        this.meterListener.RecordObservableInstruments();
        var measurement = this.measurements.Should().ContainSingle().Which;
        measurement.Tags.Should().Contain("http.response.status_code", 500);
        measurement.Tags.Should().Contain("error.type", "500");
    }

    [TestMethod]
    public async Task Telemetry_ShouldNotContainSessionTokens()
    {
        this.MockTokenSuccess();
        await this.Refresh();
        var tagValues = this.activities
            .SelectMany(a => a.TagObjects)
            .Select(tag => tag.Value?.ToString() ?? "")
            .Concat(this.measurements.SelectMany(m => m.Tags.Values).Select(v => v?.ToString() ?? ""))
            .Concat(this.activities.Select(a => a.DisplayName));
        tagValues.Should().OnlyContain(value =>
            !value.Contains(AccessToken) && !value.Contains(RefreshTokenValue) &&
            !value.Contains("new-access-token") && !value.Contains("new-refresh-token"));
    }

    [TestMethod]
    public async Task DebugLog_ShouldNotContainSessionTokens_GivenFailedRefresh()
    {
        var messages = new List<string>();
#pragma warning disable CS0618 // the obsolete debug surface stays leak-free until it is removed in v8
        this.client.AddDebugListener((message, _) => messages.Add(message));
#pragma warning restore CS0618
        this.MockTokenSuccess();
        await this.Refresh();
        this.server.Reset();
        this.MockTokenFailure();
        var session = await this.client.RetrieveSessionAsync();
        session.Should().NotBeNull("a 5xx is transient, so the session is kept");
        messages.Should().NotBeEmpty("the failed refresh should be reported to debug listeners");
        messages.Should().OnlyContain(message =>
                !message.Contains("new-access-token") && !message.Contains("new-refresh-token"),
            "debug output must never contain the session's access or refresh token");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldBeEmittedPerAttempt_GivenARetriedRequest()
    {
        await this.RefreshRetriedOnce();
        this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.GetTagItem("http.response.status_code"))
            .Should().Equal([503, 200], "OpenTelemetry describes each physical HTTP request with a client span of its own");
    }

    [TestMethod]
    public async Task HttpSpan_ShouldCountTheResend_GivenARetriedRequest()
    {
        await this.RefreshRetriedOnce();
        this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.GetTagItem("http.request.resend_count"))
            .Should().Equal([null, 1], "OpenTelemetry sets http.request.resend_count on a resend only");
    }

    [TestMethod]
    public async Task CallSpan_ShouldParentTheAttemptsWithTheFinalStatus_GivenARetriedRequest()
    {
        await this.RefreshRetriedOnce();
        var call = this.CallSpan("POST /token");
        using (new AssertionScope())
        {
            call.GetTagItem("http.response.status_code").Should().Be(200, "the call span carries the outcome the caller sees");
            this.activities.Where(a => a.Kind == ActivityKind.Client).Select(a => a.ParentSpanId).Should().AllBeEquivalentTo(call.SpanId);
        }
    }

    [TestMethod]
    public async Task RequestDuration_ShouldRecordEachAttempt_GivenARetriedRequest()
    {
        await this.RefreshRetriedOnce();
        this.measurements.Where(m => m.Instrument == "http.client.request.duration").Select(m => m.Tags["http.response.status_code"])
            .Should().Equal([503, 200], "http.client.request.duration measures each physical request");
    }

    private async Task RefreshRetriedOnce()
    {
        this.server.Given(Request.Create().WithPath("/token").UsingPost()).InScenario("retry").WillSetStateTo("retried")
            .RespondWith(Response.Create().WithStatusCode(503));
        this.server.Given(Request.Create().WithPath("/token").UsingPost()).InScenario("retry").WhenStateIs("retried")
            .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TokenRefresh", "Fixtures", "token_success.json"))));
        var retrying = new Client(new ClientOptions
        {
            Url = this.server.Url,
            Headers = new Dictionary<string, string> { { "apikey", MockGotrueServer.ApiKey } },
            Retry = new RetryOptions { MaxRetries = 1, BaseDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(1) }
        });
        await retrying.RefreshToken(AccessToken, RefreshTokenValue);
        retrying.Shutdown();
    }

    private Task Refresh() => this.client.RefreshToken(AccessToken, RefreshTokenValue);

    private Activity HttpTokenSpan() =>
        this.activities.Should().ContainSingle(a => a.OperationName == "POST /token" && a.Kind == ActivityKind.Client).Which;

    private Activity CallSpan(string operationName) =>
        this.activities.Should().ContainSingle(a => a.OperationName == operationName && a.Kind == ActivityKind.Internal).Which;

    private void MockTokenSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/token").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TokenRefresh", "Fixtures", "token_success.json"))));

    private void MockUserSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/user").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Identities", "Data", "user_with_identities.json"))));

    private void MockPasskeysSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/passkeys").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ListPasskeys", "Data", "passkeys.json"))));

    private void MockPasskeyDeletionSuccess() =>
        this.server
            .Given(Request.Create().WithPath($"/passkeys/{PasskeyId}").UsingDelete())
            .RespondWith(Response.Create().WithStatusCode(204));

    private void MockPasskeyRenameSuccess() =>
        this.server
            .Given(Request.Create().WithPath($"/passkeys/{PasskeyId}").UsingPatch())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RenamePasskey", "Data", "renamed_passkey.json"))));

    private void MockPasskeySignInSuccess(string step, string fixture) =>
        this.server
            .Given(Request.Create().WithPath($"/passkeys/authentication/{step}").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SignInWithPasskey", "Data", fixture))));

    private void MockWeb3SignInSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/token").WithParam("grant_type", "web3").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SignInWithWeb3", "Data", "signed_in_session.json"))));

    private void MockPasskeyRegistrationSuccess(string step, string fixture) =>
        this.server
            .Given(Request.Create().WithPath($"/passkeys/registration/{step}").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RegisterPasskey", "Data", fixture))));

    private void MockRecoveryCodesStatusSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/factors/recovery-codes").UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GetRecoveryCodesStatus", "Data", "recovery_codes_status.json"))));

    private void MockRecoveryCodesGenerationSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/factors/recovery-codes").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GenerateRecoveryCodes", "Data", "recovery_codes.json"))));

    private void MockRecoveryCodesRegenerationSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/factors/recovery-codes/regenerate").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RegenerateRecoveryCodes", "Data", "regenerated_codes.json"))));

    private void MockRecoveryCodesUnenrollmentSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/factors/recovery-codes").UsingDelete())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UnenrollRecoveryCodes", "Data", "unenrolled.json"))));

    private void MockRecoveryCodeVerificationSuccess() =>
        this.server
            .Given(Request.Create().WithPath("/factors/recovery-codes/verify").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VerifyRecoveryCode", "Data", "verified_session.json"))));

    private void MockWebAuthnFactorSuccess(string step, string useCase, string fixture) =>
        this.server
            .Given(Request.Create().WithPath($"/factors/{FactorId}/{step}").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, useCase, "Data", fixture))));

    private void MockTokenFailure() =>
        this.server
            .Given(Request.Create().WithPath("/token").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(500)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{\"msg\":\"refresh exploded\"}"));

    private sealed record RecordedMeasurement(string Instrument, string? Unit, double Value, Dictionary<string, object?> Tags);
}
