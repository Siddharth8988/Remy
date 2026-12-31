using System.Globalization;
using System.Text;

namespace Remy;

/// <summary>What was said since Remy started, and what the model gets to see of it. Nothing here is saved.</summary>
public sealed class Conversation(Ollama ollama, Memory memory)
{
    // Characters; about half of the model's context, which must also hold the memory and the reply.
    const int Recent = 6000;

    readonly List<Message> _said = [];

    /// <summary>Hands over the reply piece by piece. Throws an AssistantException when it fails.</summary>
    public async Task Ask(string question, Action<string> onWords, CancellationToken cancel)
    {
        var reply = new StringBuilder();
        void Hear(string words)
        {
            reply.Append(words);
            onWords(words);
        }
        try
        {
            if (Memory.Request(question) is { } fact)
            {
                memory.Add(fact);
                Hear($"Got it! I'll remember: {fact}");
                return;
            }
            await ollama.Chat([new("system", Introduction()), .. Latest(), new("user", question)], Hear, cancel);
            if (reply.Length == 0) throw new AssistantException("I could not think of an answer. Please ask in another way.");
        }
        finally
        {
            // Also half a reply, because the user saw it too.
            if (reply.Length > 0) _said.AddRange([new("user", question), new("assistant", reply.ToString())]);
        }
    }

    string Introduction()
    {
        var facts = memory.Read();
        string today = DateTime.Now.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture);
        return $"""
            You are Remy, a small, cheerful otter who lives on the user's Windows desktop. Today is {today}.
            Answer in plain text without markdown, in one or two short sentences, unless the user asks for more.
            Answer questions from what you know, and never make things up.
            You can only chat. If the user asks what is on the screen, say "I can't see your screen yet." If the user asks you to remind them of something, say "I can't set reminders yet." If the user asks you to open, find or change something or to use the internet, say "I can't do that yet."
            {(facts.Length == 0 ? "" : "The user asked you to remember these facts about them:\n- " + string.Join("\n- ", facts))}
            """.TrimEnd();
    }

    /// <summary>The newest messages that fit, starting with a question.</summary>
    IEnumerable<Message> Latest()
    {
        int from = _said.Count;
        for (int length = 0; from > 0; from -= 2)
            if ((length += _said[from - 1].Content.Length + _said[from - 2].Content.Length) > Recent) break;
        return _said.Skip(from);
    }
}
