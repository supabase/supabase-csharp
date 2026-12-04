using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

internal sealed class InMemoryResumableUploadStore : IResumableUploadStore
{
    private readonly ConcurrentDictionary<string, ResumableUploadRecord> records = new();

    public Task SaveAsync(ResumableUploadRecord record, CancellationToken cancellationToken = default)
    {
        this.records[record.UploadId] = record;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ResumableUploadRecord>>(this.records.Values.ToList());

    public Task RemoveAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        this.records.TryRemove(uploadId, out _);
        return Task.CompletedTask;
    }
}
