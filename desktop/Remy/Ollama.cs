using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Remy;

/// <summary>Something went wrong; the message is for the user, in plain words.</summary>
public sealed class AssistantException(string message) : Exception(message);

public sealed record Message(string Role, string Content);

/// <summary>Talks to the Ollama service on this PC, and only to that one.</summary>
/// <param name="firstWords">Longest wait for a reply to begin. Loading the model takes about 6 seconds, more on a busy PC.</param>
/// <param name="nextWords">Longest pause in the middle of a reply.</param>
public sealed class Ollama(string address = "http://127.0.0.1:11434", TimeSpan? firstWords = null, TimeSpan? nextWords = null) : IDisposable
{
    public const string Model = "qwen3.5:2b";
    /// <summary>In tokens. Every request must ask for the same size, or Ollama loads the model again.</summary>
    const int Context = 4096;
    // The model's own setting is 1, and then it makes up what is on the screen and gets 6 x 7 wrong.
    const double Temperature = 0.2;
    // Stops a small model that keeps repeating itself.
    const int LongestReply = 800;

    // A proxy has no business between two programs on one PC.
    readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Loads the model, so that the first reply starts quickly.</summary>
    public Task Load(CancellationToken cancel) => Chat([], _ => { }, cancel);

    /// <summary>Hands over the reply piece by piece. Throws an AssistantException when it fails.</summary>
    /// <param name="tools">What the model may ask for. It makes every reply about 6 seconds slower.</param>
    /// <param name="onCall">Gets each request for a tool, unchecked.</param>
    public async Task Chat(IReadOnlyList<Message> messages, Action<string> onWords, CancellationToken cancel, object? tools = null, Action<JsonElement>? onCall = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(firstWords ?? TimeSpan.FromMinutes(2));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, address + "/api/chat")
            {
                // keep_alive: the model leaves memory after this much idle time.
                Content = JsonContent.Create(new
                {
                    model = Model, messages = messages.Select(m => new { role = m.Role, content = m.Content }), stream = true, think = false, tools,
                    keep_alive = "5m", options = new { num_ctx = Context, num_predict = LongestReply, temperature = Temperature },
                }),
            };
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new AssistantException($"The model {Model} is not installed. Open a terminal, run \"ollama pull {Model}\", then try again.");
            using var lines = new StreamReader(await response.Content.ReadAsStreamAsync(limit.Token));
            while (await lines.ReadLineAsync(limit.Token) is { } line)
            {
                if (line == "") continue;
                var part = JsonDocument.Parse(line).RootElement;
                if (part.TryGetProperty("error", out var error)) throw new AssistantException($"Ollama reported a problem: {error}");
                response.EnsureSuccessStatusCode();
                var message = part.GetProperty("message");
                if (onCall is not null && message.TryGetProperty("tool_calls", out var calls))
                    foreach (var call in calls.EnumerateArray()) onCall(call.GetProperty("function"));
                string words = message.GetProperty("content").GetString() ?? "";
                if (words != "") onWords(words);
                if (part.GetProperty("done").GetBoolean()) return;
                limit.CancelAfter(nextWords ?? TimeSpan.FromSeconds(30));
            }
            throw new IOException("The reply has no end.");
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new AssistantException("Ollama took too long, so I stopped waiting. The PC may be busy. Please try again.");
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.ConnectionError)
        {
            throw new AssistantException("Ollama is not running. Start Ollama from the Start menu, then try again.");
        }
        catch (Exception e) when (e is IOException or HttpRequestException { StatusCode: null })
        {
            throw new AssistantException("I lost the connection to Ollama. It may have stopped. Start it again, then try once more.");
        }
        catch (Exception e) when (e is JsonException or HttpRequestException or KeyNotFoundException or InvalidOperationException)
        {
            throw new AssistantException("Ollama sent an answer I could not read. Restarting Ollama may help.");
        }
    }

    public void Dispose() => _http.Dispose();
}
