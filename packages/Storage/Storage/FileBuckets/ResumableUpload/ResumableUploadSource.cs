using System;
using System.IO;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// What a resumable upload sends: a local file, bytes or a stream. A <see cref="string"/> converts to a file path,
/// so a call can pass a path, a <c>byte[]</c> or a <see cref="Stream"/> directly.
/// </summary>
public sealed class ResumableUploadSource
{
    private readonly Func<Stream> open;

    private ResumableUploadSource(Func<Stream> open, bool ownsStream)
    {
        this.open = open;
        this.OwnsStream = ownsStream;
    }

    internal bool OwnsStream { get; }

    /// <summary>A local file, opened for reading when the upload starts and closed when it ends.</summary>
    /// <param name="localFilePath">The path of the local file.</param>
    /// <returns>A source that reads the file.</returns>
    public static ResumableUploadSource FromFile(string localFilePath) => new(() => File.OpenRead(localFilePath), true);

    /// <summary>Bytes in memory.</summary>
    /// <param name="data">The bytes to send.</param>
    /// <returns>A source that reads the bytes.</returns>
    public static ResumableUploadSource FromBytes(byte[] data) => FromStream(new MemoryStream(data));

    /// <summary>A stream that supports reading and seeking. It stays open: the caller disposes it once the upload has ended.</summary>
    /// <param name="data">The stream to send.</param>
    /// <returns>A source that reads the stream.</returns>
    public static ResumableUploadSource FromStream(Stream data) => new(() => data, false);

    /// <summary>Converts a local file path to a source.</summary>
    /// <param name="localFilePath">The path of the local file.</param>
    /// <returns>A source that reads the file, as <see cref="FromFile"/> returns it.</returns>
    public static implicit operator ResumableUploadSource(string localFilePath) => FromFile(localFilePath);

    /// <summary>Converts bytes to a source.</summary>
    /// <param name="data">The bytes to send.</param>
    /// <returns>A source that reads the bytes, as <see cref="FromBytes"/> returns it.</returns>
    public static implicit operator ResumableUploadSource(byte[] data) => FromBytes(data);

    /// <summary>Converts a stream to a source.</summary>
    /// <param name="data">The stream to send.</param>
    /// <returns>A source that reads the stream, as <see cref="FromStream"/> returns it.</returns>
    public static implicit operator ResumableUploadSource(Stream data) => FromStream(data);

    internal Stream Open()
    {
        var stream = this.open();
        if (stream.CanSeek && stream.CanRead)
            return stream;

        throw new ArgumentException("The source must be a stream that can be read and repositioned.", "source");
    }
}
