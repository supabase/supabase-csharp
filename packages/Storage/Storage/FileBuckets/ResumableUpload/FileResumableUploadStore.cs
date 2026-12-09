using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Supabase.Storage.FileBuckets.ResumableUpload;

/// <summary>
/// Keeps each record as a JSON file in a directory, so unfinished uploads survive a restart of the process.
/// </summary>
public sealed class FileResumableUploadStore : IResumableUploadStore
{
    private const string Extension = ".json";

    private readonly string directory;

    /// <summary>Creates a store that keeps its files in <paramref name="directory"/>, creating it when the first record is saved.</summary>
    /// <param name="directory">The directory that holds the records.</param>
    /// <exception cref="ArgumentException"><paramref name="directory"/> is null, empty or whitespace.</exception>
    public FileResumableUploadStore(string directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("The directory is required.", nameof(directory));

        this.directory = directory;
    }

    /// <inheritdoc />
    public async Task SaveAsync(ResumableUploadRecord record, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(this.directory);
        await File.WriteAllBytesAsync(this.PathOf(record.UploadId), JsonSerializer.SerializeToUtf8Bytes(record), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResumableUploadRecord>> ListAsync(CancellationToken cancellationToken = default)
    {
        var records = new List<ResumableUploadRecord>();
        foreach (var file in this.Files())
        {
            var bytes = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
            records.Add(JsonSerializer.Deserialize<ResumableUploadRecord>(bytes)!);
        }

        return records;
    }

    /// <inheritdoc />
    public Task RemoveAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        var path = this.PathOf(uploadId);
        if (File.Exists(path))
            File.Delete(path);

        return Task.CompletedTask;
    }

    private IEnumerable<string> Files() =>
        Directory.Exists(this.directory) ? Directory.EnumerateFiles(this.directory, $"*{Extension}") : Enumerable.Empty<string>();

    private string PathOf(string uploadId) => Path.Combine(this.directory, Uri.EscapeDataString(uploadId) + Extension);
}
