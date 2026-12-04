using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// Keeps the records of unfinished resumable uploads. Set one on <see cref="ClientOptions.ResumableUploadStore"/> to choose where they live.
/// </summary>
public interface IResumableUploadStore
{
    /// <summary>Stores a record, replacing the one with the same <see cref="ResumableUploadRecord.UploadId"/>.</summary>
    Task SaveAsync(ResumableUploadRecord record, CancellationToken cancellationToken = default);

    /// <summary>Lists every stored record.</summary>
    Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Removes a record. Nothing happens when there is none with that id.</summary>
    Task RemoveAsync(string uploadId, CancellationToken cancellationToken = default);
}
