using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Supabase.Storage.Exceptions;
using Supabase.Storage.Extensions;
using Supabase.Storage.FileBuckets.Common;

namespace Supabase.Storage.FileBuckets.DownloadStream;

/// <summary>
/// A file download whose body is read as it arrives.
/// </summary>
public sealed class FileDownload : IDisposable
{
    private readonly HttpResponseMessage response;

    internal FileDownload(HttpResponseMessage response, Stream body, IProgress<TransferProgress>? progress = null)
    {
        this.response = response;
        this.Content = new DownloadBodyStream(body, response, TransferReporter.ForDownload(progress, response));
    }

    /// <summary>
    /// Gets the HTTP status code.
    /// </summary>
    public HttpStatusCode StatusCode => this.response.StatusCode;

    /// <summary>
    /// Gets the response headers, such as <c>ETag</c>.
    /// </summary>
    public HttpResponseHeaders Headers => this.response.Headers;

    /// <summary>
    /// Gets the content headers, such as <c>Content-Length</c> and <c>Content-Range</c>.
    /// </summary>
    public HttpContentHeaders ContentHeaders => this.response.Content.Headers;

    /// <summary>
    /// Gets the body, which can be read once.
    /// </summary>
    public Stream Content { get; }

    /// <summary>
    /// Reads the body into memory, up to <paramref name="maxBytes"/> bytes when given.
    /// </summary>
    public async Task<byte[]> ReadAsBytesAsync(long? maxBytes = null, CancellationToken cancellationToken = default)
    {
        using (this)
        {
            using var collected = new MemoryStream();
            var buffer = new byte[HttpClientProgress.CopyBufferSize];
            int read;
            while ((read = await this.Content.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (collected.Length + read > maxBytes)
                    throw new SupabaseStorageException($"The download exceeds {maxBytes} bytes.");
                collected.Write(buffer, 0, read);
            }

            return collected.ToArray();
        }
    }

    /// <summary>
    /// Saves the body to <paramref name="path"/>, replacing it only once the whole body has arrived.
    /// </summary>
    public async Task SaveAsync(string path, CancellationToken cancellationToken = default)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.download");
        using (this)
        {
            try
            {
                using (var file = File.Create(temporaryPath))
                    await this.Content.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
                MoveOver(temporaryPath, path);
            }
            catch
            {
                File.Delete(temporaryPath);
                throw;
            }
        }
    }

    /// <summary>
    /// Closes the connection.
    /// </summary>
    public void Dispose() => this.Content.Dispose();

    private static void MoveOver(string temporaryPath, string path)
    {
        if (File.Exists(path))
            File.Replace(temporaryPath, path, null);
        else
            File.Move(temporaryPath, path);
    }
}
