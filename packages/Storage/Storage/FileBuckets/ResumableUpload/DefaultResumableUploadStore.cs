using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed class DefaultResumableUploadStore : IResumableUploadStore
{
    private readonly InMemoryResumableUploadStore memory = new();
    private IResumableUploadStore current;

    public DefaultResumableUploadStore(string userDataDirectory) =>
        this.current = string.IsNullOrEmpty(userDataDirectory)
            ? this.memory
            : new FileResumableUploadStore(Path.Combine(userDataDirectory, "Supabase", "Storage", "ResumableUploads"));

    public Task SaveAsync(ResumableUploadRecord record, CancellationToken cancellationToken = default) =>
        this.RunAsync(store => store.SaveAsync(record, cancellationToken));

    public Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken = default) =>
        this.RunAsync(store => store.ListAsync(cancellationToken));

    public Task RemoveAsync(string uploadId, CancellationToken cancellationToken = default) =>
        this.RunAsync(store => store.RemoveAsync(uploadId, cancellationToken));

    private async Task RunAsync(Func<IResumableUploadStore, Task> operation) =>
        await this.RunAsync(async store =>
        {
            await operation(store).ConfigureAwait(false);
            return 0;
        }).ConfigureAwait(false);

    private async Task<T> RunAsync<T>(Func<IResumableUploadStore, Task<T>> operation)
    {
        try
        {
            return await operation(this.current).ConfigureAwait(false);
        }
        catch (Exception e) when (this.current != this.memory && e is IOException or UnauthorizedAccessException)
        {
            this.current = this.memory;
            // Stryker disable once Boolean : the memory store completes synchronously
            return await operation(this.memory).ConfigureAwait(false);
        }
    }
}
