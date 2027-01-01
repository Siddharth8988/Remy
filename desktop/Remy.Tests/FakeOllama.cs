using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

/// <summary>A pretend Ollama on a free port. It hangs up as soon as Answer returns.</summary>
sealed class FakeOllama : IDisposable
{
    readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    /// <summary>Gets the connection, and a way to send one line.</summary>
    public Func<Stream, Func<string, Task>, Task> Answer { get; set; } = (_, _) => Task.CompletedTask;
    public int Status { get; set; } = 200;
    /// <summary>The last request.</summary>
    public JsonElement Asked { get; private set; }
    public string Address { get; }

    public const string End = """{"message":{"role":"assistant","content":""},"done":true}""";
    public static string Words(string words) => JsonSerializer.Serialize(new { message = new { role = "assistant", content = words }, done = false });

    public FakeOllama()
    {
        _listener.Start();
        Address = $"http://{_listener.LocalEndpoint}";
        _ = Listen();
    }

    async Task Listen()
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync();
                _ = Task.Run(() => Serve(client));
            }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    }

    async Task Serve(TcpClient client)
    {
        using var _ = client;
        var stream = client.GetStream();
        var request = new MemoryStream();
        var buffer = new byte[65536];
        // The app sends its JSON in chunks or with a length; either way it is complete once it parses. The end of
        // the chunks must be read too, or hanging up looks like a lost connection.
        while (true)
        {
            int read = await stream.ReadAsync(buffer);
            if (read == 0) return;
            request.Write(buffer, 0, read);
            string text = Encoding.UTF8.GetString(request.ToArray());
            if (text.Contains("Transfer-Encoding: chunked"))
            {
                if (!text.EndsWith("\r\n0\r\n\r\n")) continue;
                // JSON has no line breaks of its own here, so these are the sizes between the chunks.
                text = System.Text.RegularExpressions.Regex.Replace(text, @"\r\n[0-9A-Fa-f]+\r\n", "");
            }
            int from = text.IndexOf('{'), to = text.LastIndexOf('}');
            if (from < 0 || to < from) continue;
            try { Asked = JsonDocument.Parse(text[from..(to + 1)]).RootElement; break; }
            catch (JsonException) { }
        }
        async Task Send(string text) => await stream.WriteAsync(Encoding.UTF8.GetBytes($"{Encoding.UTF8.GetByteCount(text) + 1:x}\r\n{text}\n\r\n"));
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {Status} X\r\nContent-Type: application/x-ndjson\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n"));
        await Answer(stream, Send);
    }

    public void Dispose() => _listener.Dispose();
}
