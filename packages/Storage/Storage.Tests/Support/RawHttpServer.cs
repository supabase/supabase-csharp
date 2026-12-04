using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Storage.Tests.Support;

/// <summary>
/// A server that answers every request with the same bytes, headers exactly as given, then closes the
/// connection. WireMock chooses the framing of a body itself, so a test that needs a precise
/// <c>Content-Length</c>, or a body cut short, writes the response here.
/// </summary>
public sealed class RawHttpServer : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentQueue<string> requests = new();
    private readonly byte[] response;

    public RawHttpServer(byte[] response)
    {
        this.response = response;
        this.listener.Start();
        _ = Task.Run(this.AcceptAsync);
    }

    public string Url => $"http://127.0.0.1:{((IPEndPoint) this.listener.LocalEndpoint).Port}";

    public IReadOnlyList<string> Requests => this.requests.ToList();

    public static RawHttpServer Serving(byte[] body, params string[] headers) =>
        new(Concat(Head(body.Length, headers), body));

    public static RawHttpServer Answering(string rawResponse) => new(Encoding.ASCII.GetBytes(rawResponse));

    public static RawHttpServer ServingWithoutLength(byte[] body) =>
        new(Concat(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n"), body));

    public static RawHttpServer CutShort(int declaredLength, byte[] body) =>
        new(Concat(Head(declaredLength), body));

    public void Dispose() => this.listener.Stop();

    private static byte[] Head(int length, params string[] headers) =>
        Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {length}\r\n{string.Concat(headers.Select(header => header + "\r\n"))}\r\n");

    private static byte[] Concat(byte[] first, byte[] second) => first.Concat(second).ToArray();

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
                _ = this.AnswerAsync(await this.listener.AcceptTcpClientAsync());
        }
        catch (ObjectDisposedException)
        {
        }
        catch (SocketException)
        {
        }
    }

    private async Task AnswerAsync(TcpClient connection)
    {
        using (connection)
        {
            var stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
            this.requests.Enqueue((await reader.ReadLineAsync())!);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync()))
            {
            }

            await stream.WriteAsync(this.response);
        }
    }
}
