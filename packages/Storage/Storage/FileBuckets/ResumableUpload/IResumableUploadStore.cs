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
    /// <param name="record">The record to store.</param>
    /// <param name="cancellationToken">Token used to cancel the write.</param>
    Task SaveAsync(ResumableUploadRecord record, CancellationToken cancellationToken = default);

    /// <summary>Lists every stored record.</summary>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>The stored records. Empty when there are none.</returns>
    Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Removes a record. Nothing happens when there is none with that id.</summary>
    /// <param name="uploadId">The <see cref="ResumableUploadRecord.UploadId"/> of the record to remove.</param>
    /// <param name="cancellationToken">Token used to cancel the removal.</param>
    Task RemoveAsync(string uploadId, CancellationToken cancellationToken = default);
}
