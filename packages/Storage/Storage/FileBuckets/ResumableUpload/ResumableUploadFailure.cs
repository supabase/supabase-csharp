using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using BirdMessenger.Infrastructure;
using Supabase.Storage.Exceptions;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal enum FailureKind
{
    Retry,
    Gone,
    Fatal,
}

internal sealed record ClassifiedFailure(FailureKind Kind, Exception Error)
{
    internal static async Task<ClassifiedFailure> ClassifyAsync(Exception failure, bool signed)
    {
        if (failure is TusException { OriginHttpResponse: { } response })
        {
            // Stryker disable once Boolean : an earlier await left the caller's context
            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return new ClassifiedFailure(KindOf((int) response.StatusCode, body), StorageError(response, body, signed));
        }

        if (failure is TusException tus)
            return new ClassifiedFailure(FailureKind.Fatal, new SupabaseStorageException($"The resumable upload failed: {tus.Message}.", tus));

        return new ClassifiedFailure(IsTransport(failure) ? FailureKind.Retry : FailureKind.Fatal, failure);
    }

    private static FailureKind KindOf(int status, string body) => status switch
    {
        404 or 410 => FailureKind.Gone,
        409 when !body.Contains("already exists") => FailureKind.Retry,
        408 or 429 or >= 500 => FailureKind.Retry,
        _ => FailureKind.Fatal,
    };

    private static bool IsTransport(Exception failure) => failure is HttpRequestException or IOException or OperationCanceledException;

    private static SupabaseStorageException StorageError(HttpResponseMessage response, string body, bool signed)
    {
        var error = new SupabaseStorageException(body)
        {
            Content = body,
            Response = response,
            StatusCode = (int) response.StatusCode,
        };
        error.AddReason();
        if (signed && error.StatusCode == 400 && error.Reason == FailureHint.Reason.Unknown)
            error.AddReason(FailureHint.Reason.NotAuthorized);

        return error;
    }
}
