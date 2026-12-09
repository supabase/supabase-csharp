using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// A resumable upload that is running. Wait for <see cref="Completion"/> to know how it ended.
/// </summary>
/// <remarks>
/// The upload runs on the thread that drives it, never on the thread pool, so it also runs on hosts without one
/// (Unity WebGL). It starts on the thread that calls <c>StartResumableUpload</c>, and <see cref="Resume"/>,
/// <see cref="PauseAsync"/> and <see cref="CancelAsync"/> carry it on, on their own thread, until it next waits for
/// the network. Progress can therefore be reported, and <see cref="Completion"/> can finish, before those calls return.
/// </remarks>
/// <example>
/// <code><![CDATA[
/// var upload = storage.From("videos").StartResumableUpload("trailer.mp4", "movies/trailer.mp4");
/// await upload.PauseAsync();
/// upload.Resume();
/// var result = await upload.Completion;
/// Console.WriteLine($"{result.Path} {result.VersionId}");
/// ]]></code>
/// </example>
public interface IResumableUpload
{
    /// <summary>The id of the upload. Keep it to pick the upload up again with <c>ResumeResumableUploadAsync</c> after a restart.</summary>
    string UploadId { get; }

    /// <summary>Where the upload is now.</summary>
    ResumableUploadState State { get; }

    /// <summary>
    /// Completes with the stored object. It faults with a <see cref="Exceptions.SupabaseStorageException"/> when the server rejects the
    /// upload or the retries run out, and is cancelled when the upload is cancelled.
    /// </summary>
    Task<ResumableUploadResult> Completion { get; }

    /// <summary>Stops sending, aborting the chunk in flight, and returns once nothing is in flight. The upload and its record are kept.</summary>
    Task PauseAsync();

    /// <summary>Continues a paused upload from the offset the server confirms.</summary>
    void Resume();

    /// <summary>Stops the upload, terminates it on the server and removes its record. <see cref="Completion"/> is then cancelled.</summary>
    Task CancelAsync();
}
