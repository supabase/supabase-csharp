using System;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Supabase.Core.Diagnostics;
using Supabase.Core.Logging;

namespace Supabase.Core.Http;

/// <summary>Sends a request, retrying with backoff per <see cref="RetryOptions"/>. Default options send once, un-retried.</summary>
public static class RetryExecutor
{
    private const string RetryCountHeader = "X-Retry-Count";

    /// <summary>Sends via <paramref name="requestFactory"/>, called fresh per attempt since a sent <see cref="HttpRequestMessage"/> can't be reused.</summary>
    /// <param name="client">The client that sends each attempt.</param>
    /// <param name="requestFactory">Builds a new request for each attempt.</param>
    /// <param name="options">Which failures to retry and how long to wait between attempts.</param>
    /// <param name="cancellationToken">Cancels the request and any wait between attempts.</param>
    /// <returns>
    /// The response of the last attempt: a successful one, one whose status is not retryable, or the last retryable one
    /// once <see cref="RetryOptions.MaxRetries"/> is used up.
    /// </returns>
    /// <exception cref="HttpRequestException">The last attempt failed before a response arrived.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled, or <paramref name="client"/> timed out.</exception>
    /// <example>
    /// <code><![CDATA[
    /// var options = new RetryOptions { MaxRetries = 3 };
    /// using var response = await RetryExecutor.SendAsync(
    ///     httpClient,
    ///     () => new HttpRequestMessage(HttpMethod.Get, "https://example.supabase.co/rest/v1/todos"),
    ///     options);
    /// ]]></code>
    /// </example>
    public static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryOptions options, CancellationToken cancellationToken = default) =>
        SendAsync(client, requestFactory, options, HttpCompletionOption.ResponseContentRead, cancellationToken);

    internal static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryOptions options, TracePropagation tracePropagation, ILogger? logger, TimeProvider timeProvider, CancellationToken cancellationToken) =>
        SendAsync(client, requestFactory, options, tracePropagation, logger, timeProvider, HttpCompletionOption.ResponseContentRead, cancellationToken);

    /// <summary>
    /// Sends via <paramref name="requestFactory"/> like the overload without <paramref name="completionOption"/>, completing
    /// as soon as the response is available or after reading its whole content.
    /// </summary>
    /// <param name="client">The client that sends each attempt.</param>
    /// <param name="requestFactory">Builds a new request for each attempt.</param>
    /// <param name="options">Which failures to retry and how long to wait between attempts.</param>
    /// <param name="completionOption">Whether each attempt completes once the headers arrive or after the content is read.</param>
    /// <param name="cancellationToken">Cancels the request and any wait between attempts.</param>
    /// <returns>
    /// The response of the last attempt: a successful one, one whose status is not retryable, or the last retryable one
    /// once <see cref="RetryOptions.MaxRetries"/> is used up.
    /// </returns>
    /// <exception cref="HttpRequestException">The last attempt failed before a response arrived.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled, or <paramref name="client"/> timed out.</exception>
    public static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryOptions options, HttpCompletionOption completionOption, CancellationToken cancellationToken) =>
        SendAsync(client, requestFactory, options, TracePropagation.Enabled, null, TimeProvider.System, completionOption, cancellationToken);

    internal static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryOptions options, TracePropagation tracePropagation, ILogger? logger, TimeProvider timeProvider, HttpCompletionOption completionOption, CancellationToken cancellationToken) =>
        SendAsync(client, requestFactory, RetryRule.Of(options), tracePropagation, logger, timeProvider, completionOption, cancellationToken);

    internal static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryRule rule, TracePropagation tracePropagation, ILogger? logger, TimeProvider timeProvider, HttpCompletionOption completionOption, CancellationToken cancellationToken) =>
        SendAsync(client, requestFactory, rule, null, tracePropagation, logger, timeProvider, completionOption, cancellationToken);

    internal static Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryRule rule, CredentialRenewal? renewal, TracePropagation tracePropagation, ILogger? logger, TimeProvider timeProvider, HttpCompletionOption completionOption, CancellationToken cancellationToken) =>
        SendAsync(client, requestFactory, rule, renewal, null, tracePropagation, logger, timeProvider, completionOption, cancellationToken);

    internal static async Task<HttpResponseMessage> SendAsync(HttpClient client, Func<HttpRequestMessage> requestFactory,
        RetryRule rule, CredentialRenewal? renewal, HttpAttemptTelemetry? telemetry, TracePropagation tracePropagation, ILogger? logger, TimeProvider timeProvider, HttpCompletionOption completionOption, CancellationToken cancellationToken)
    {
        var retries = 0;
        var traceId = OriginatedTraceIds.NewTraceId();
        while (true)
        {
            var attempt = new AttemptContext(rule, retries, telemetry, tracePropagation, traceId, logger, completionOption);
            var outcome = await Attempt(client, requestFactory, attempt, cancellationToken).ConfigureAwait(false);
            if (await RenewsCredential(outcome, rule, renewal, retries, cancellationToken).ConfigureAwait(false))
            {
                retries++;
                logger.RetryScheduled(outcome.Sent.Method, outcome.Sent.Uri, retries, RetryReason(outcome), TimeSpan.Zero);
                outcome.Response!.Dispose();
                continue;
            }

            var delay = rule.DelayBeforeRetry(outcome.Sent.Method, outcome.Response, retries, timeProvider);
            if (delay is null)
                return ResponseOrThrow(outcome);

            retries++;
            var wait = timeProvider.Delay(delay.Value, cancellationToken);
            logger.RetryScheduled(outcome.Sent.Method, outcome.Sent.Uri, retries, RetryReason(outcome), delay.Value);
            outcome.Response?.Dispose();
            await wait.ConfigureAwait(false);
        }
    }

    private static async Task<AttemptOutcome> Attempt(HttpClient client, Func<HttpRequestMessage> requestFactory, AttemptContext attempt, CancellationToken cancellationToken)
    {
        using var request = requestFactory();
        var sent = new SentRequest(request.Method, request.RequestUri!);
        using var span = attempt.Telemetry?.StartAttempt(sent.Method, sent.Uri, attempt.Retries);
        TraceContext.Inject(request.Headers, attempt.TracePropagation, attempt.TraceId);
        CountRetry(request, attempt.Rule, attempt.Retries);
        var startTimestamp = Stopwatch.GetTimestamp();
        try
        {
            var response = await client.SendAsync(request, attempt.CompletionOption, cancellationToken).ConfigureAwait(false);
            attempt.Logger.RequestCompleted(sent.Method, sent.Uri, (int) response.StatusCode, ElapsedSince(startTimestamp));
            attempt.Telemetry?.EndAttempt(span, sent.Method, sent.Uri, response, startTimestamp);
            return new AttemptOutcome(sent, KeepSentRequest(response, request), null);
        }
        catch (Exception e) when (e is HttpRequestException || IsTimedOutAttempt(e, attempt.Rule, cancellationToken))
        {
            attempt.Logger.RequestFailed(sent.Method, sent.Uri, e, ElapsedSince(startTimestamp));
            attempt.Telemetry?.EndAttempt(span, sent.Method, sent.Uri, e, startTimestamp);
            return new AttemptOutcome(sent, null, e.WithTraceIdOf(request));
        }
        catch (Exception e)
        {
            attempt.Telemetry?.EndAttempt(span, sent.Method, sent.Uri, e, startTimestamp);
            e.WithTraceIdOf(request);
            throw;
        }
    }

    private static HttpResponseMessage ResponseOrThrow(AttemptOutcome outcome)
    {
        if (outcome.Exception is not null)
            ExceptionDispatchInfo.Throw(outcome.Exception);

        return outcome.Response!;
    }

    private static HttpResponseMessage KeepSentRequest(HttpResponseMessage response, HttpRequestMessage request)
    {
        response.RequestMessage ??= request;
        return response;
    }

    private static async Task<bool> RenewsCredential(AttemptOutcome outcome, RetryRule rule, CredentialRenewal? renewal, int retries, CancellationToken cancellationToken)
    {
        if (renewal is null || !IsCredentialRejection(outcome) || retries >= RenewalLimit(rule, renewal))
            return false;

        try
        {
            return await renewal.RenewAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            outcome.Response!.Dispose();
            throw;
        }
    }

    private static bool IsCredentialRejection(AttemptOutcome outcome) => outcome.Response?.StatusCode == HttpStatusCode.Unauthorized;

    private static int RenewalLimit(RetryRule rule, CredentialRenewal renewal) => Math.Min(renewal.MaxRenewals, rule.MaxRetries);

    private static void CountRetry(HttpRequestMessage request, RetryRule rule, int retries)
    {
        if (rule.CountsRetries && retries > 0)
            request.Headers.TryAddWithoutValidation(RetryCountHeader, retries.ToString(CultureInfo.InvariantCulture));
    }

    private static bool IsTimedOutAttempt(Exception exception, RetryRule rule, CancellationToken cancellationToken) =>
        rule.RetriesTimedOutAttempts && exception is OperationCanceledException && !cancellationToken.IsCancellationRequested;

    private static TimeSpan ElapsedSince(long startTimestamp) =>
        TimeSpan.FromSeconds((Stopwatch.GetTimestamp() - startTimestamp) / (double) Stopwatch.Frequency);

    private static string RetryReason(AttemptOutcome outcome) =>
        outcome.Exception is null ? ((int) outcome.Response!.StatusCode).ToString(CultureInfo.InvariantCulture) : outcome.Exception.GetType().Name;

    private sealed record SentRequest(HttpMethod Method, Uri Uri);

    private sealed record AttemptContext(RetryRule Rule, int Retries, HttpAttemptTelemetry? Telemetry, TracePropagation TracePropagation,
        ActivityTraceId TraceId, ILogger? Logger, HttpCompletionOption CompletionOption);

    private sealed record AttemptOutcome(SentRequest Sent, HttpResponseMessage? Response, Exception? Exception);
}
