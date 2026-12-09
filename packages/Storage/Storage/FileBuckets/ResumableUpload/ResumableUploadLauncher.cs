using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed class ResumableUploadLauncher(
    HttpClient client,
    ClientOptions options,
    Func<Dictionary<string, string>> storageHeaders,
    string storageUrl,
    string bucketId)
{
    private static readonly Lazy<IResumableUploadStore> DefaultStore =
        new(() => new DefaultResumableUploadStore(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));

    private IResumableUploadStore Store => options.ResumableUploadStore ?? DefaultStore.Value;

    public IResumableUpload Start(
        ResumableUploadSource source,
        string objectPath,
        FileOptions? fileOptions,
        ResumableUploadOptions? resumableOptions,
        CancellationToken cancellationToken)
    {
        fileOptions ??= new FileOptions();
        resumableOptions ??= new ResumableUploadOptions();
        Validate(resumableOptions);
        var plan = new ResumableUploadPlan
        {
            UploadId = Guid.NewGuid().ToString(),
            Source = source.Open(),
            OwnsSource = source.OwnsStream,
            BucketId = bucketId,
            ObjectPath = objectPath,
            Upsert = fileOptions.Upsert,
            Metadata = this.MetadataOf(objectPath, fileOptions),
            Options = resumableOptions,
        };
        return this.Launch(plan, fileOptions, cancellationToken);
    }

    public async Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken) =>
        (await this.Store.ListAsync(cancellationToken).ConfigureAwait(false)).Where(record => record.BucketId == bucketId).ToList();

    public async Task<IResumableUpload> ResumeAsync(
        string uploadId,
        ResumableUploadSource source,
        FileOptions? fileOptions,
        ResumableUploadOptions? resumableOptions,
        CancellationToken cancellationToken)
    {
        resumableOptions ??= new ResumableUploadOptions();
        Validate(resumableOptions);
        var record = (await this.ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(known => known.UploadId == uploadId)
            ?? throw new ArgumentException($"No unfinished upload has the id {uploadId} in this bucket.", nameof(uploadId));
        var stream = source.Open();
        var length = stream.Length;
        if (length != record.Size)
        {
            if (source.OwnsStream)
                stream.Dispose();

            throw new ArgumentException($"The upload expects {record.Size} bytes, but the source has {length}.", nameof(source));
        }

        var plan = new ResumableUploadPlan
        {
            UploadId = record.UploadId,
            Source = stream,
            OwnsSource = source.OwnsStream,
            BucketId = record.BucketId,
            ObjectPath = record.ObjectPath,
            Upsert = record.Upsert,
            Metadata = record.Metadata,
            UploadUrl = record.UploadUrl,
            Options = resumableOptions,
        };
        return this.Launch(plan, fileOptions ?? new FileOptions(), cancellationToken);
    }

    private static void Validate(ResumableUploadOptions resumableOptions)
    {
        if (resumableOptions.ChunkSize <= 0)
            throw new ArgumentException("The chunk size must be positive.", nameof(resumableOptions));

        if (resumableOptions.RetryDelays is null || resumableOptions.RetryDelays.Any(delay => delay < TimeSpan.Zero))
            throw new ArgumentException("The retry delays must be a list of delays that are not negative.", nameof(resumableOptions));

        if (resumableOptions.RetryBudget < TimeSpan.Zero)
            throw new ArgumentException("The retry budget must not be negative.", nameof(resumableOptions));
    }

    private Dictionary<string, string> MetadataOf(string objectPath, FileOptions fileOptions)
    {
        var metadata = new Dictionary<string, string>
        {
            ["bucketName"] = bucketId,
            ["objectName"] = objectPath,
            ["contentType"] = MimeMapping.MimeUtility.GetMimeMapping(objectPath),
            ["cacheControl"] = fileOptions.CacheControl,
        };
        if (fileOptions.Metadata is not null)
            metadata["metadata"] = JsonSerializer.Serialize(fileOptions.Metadata, Helpers.SerializerOptions);

        return metadata;
    }

    private ResumableUploadSession Launch(ResumableUploadPlan plan, FileOptions fileOptions, CancellationToken cancellationToken)
    {
        var signedUrl = plan.Options.SignedUrl;
        var endpoint = new Uri($"{storageUrl}/upload/resumable{(signedUrl is null ? "" : "/sign")}");
        var wire = new ResumableUploadWire(client, endpoint, ct => this.HeadersAsync(plan, fileOptions, ct), options.TracePropagation);
        var session = new ResumableUploadSession(
            plan,
            wire,
            this.Store,
            options.TimeProvider,
            new TransferReporter(fileOptions.Progress, plan.Source.Length),
            endpoint,
            signedUrl is not null,
            cancellationToken);
        return session.StartOnTheCallersThread();
    }

    // Stryker disable Boolean : where an await resumes only differs under a synchronization context, and the upload clears it before completing what it awaits (InlineCompletion)
    private async Task<IReadOnlyDictionary<string, string>> HeadersAsync(ResumableUploadPlan plan, FileOptions fileOptions, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>(await Helpers.AuthorizeAsync(options, storageHeaders(), cancellationToken).ConfigureAwait(false));
        foreach (var custom in fileOptions.Headers ?? new Dictionary<string, string>())
            headers[custom.Key] = custom.Value;

        if (plan.Options.SignedUrl is { } signedUrl)
            headers["x-signature"] = signedUrl.Token;
        else if (plan.Upsert)
            headers["x-upsert"] = "true";

        return headers;
    }
}
