using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Remy;

/// <summary>What was said since Remy started, and what the model gets to see of it. Nothing here is saved.</summary>
public sealed class Conversation(Ollama ollama, Memory memory, Tools tools, Tools.Approval approve)
{
    // Characters; about half of the model's context, which must also hold the memory and the reply.
    const int Recent = 6000;
    // Each one is checked and approved on its own.
    const int MostCalls = 3;
    const string DidNothing = "I did not do anything on your PC.";
    const string Abilities = """
        We can chat, and on this PC I can:
        - open apps, files and folders, and switch windows: "open Chrome", "switch to Word"
        - open websites in your default browser: "open youtube.com"
        - find files and search the web: "find budget.xlsx on E:", "search the web for otters"
        - create, rename, move, edit and delete files: "rename a.txt to b.txt". I ask you first, and only in the folders you chose in Settings.
        I also keep facts: "remember that I like tea".
        """;

    readonly List<Message> _said = [];

    /// <summary>Hands over the reply piece by piece. Throws an AssistantException when it fails.</summary>
    public async Task Ask(string question, Action<string> onWords, CancellationToken cancel)
    {
        var reply = new StringBuilder();
        bool acted = false;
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
            async Task Act(IReadOnlyList<Call> requests, string? asked)
            {
                foreach (var request in requests)
                {
                    string before = acted ? "\n" : "";
                    acted = true;
                    try { Hear(before + await tools.Use(request, asked, approve, cancel)); }
                    // The others can still work.
                    catch (AssistantException e) when (requests.Count > 1) { Hear(before + e.Message); }
                    // The next one would replace the list that the user has to pick from.
                    if (tools.IsWaiting) return;
                }
            }
            var picked = tools.Answer(question);
            if (picked is null && Requests.InsideApp(question) is { } cannot)
            {
                Hear(cannot);
                return;
            }
            Call[] clear = picked is not null ? [picked] : Requests.ReadAll(question);
            if (clear.Length > 0)
            {
                await Act(clear, null);
                return;
            }
            if (Requests.IsAboutAbilities(question))
            {
                Hear(Abilities);
                return;
            }
            bool mayAct = Requests.MayBeAction(question);
            var held = new StringBuilder();
            var calls = new List<JsonElement>();
            // What the model says around an action is not shown: it says so before anything happened.
            await ollama.Chat([new("system", Introduction(mayAct)), .. Latest(), new("user", question)], mayAct ? w => held.Append(w) : Hear, cancel, mayAct ? Tools.Offer : null, calls.Add);
            await Act([.. calls.DistinctBy(c => c.GetRawText()).Take(MostCalls).Select(Call.Read)], question);
            // It often forgets the second half.
            if (calls.Count == 1 && !tools.IsWaiting && question.Contains(" and ", StringComparison.OrdinalIgnoreCase)) Hear("\nThat is one thing. If you asked for more, please tell me the rest again.");
            if (acted) return;
            string words = mayAct ? held.ToString() : reply.ToString();
            if (words == "" && !mayAct) throw new AssistantException("I could not think of an answer. Please ask in another way.");
            // Ollama sends nothing at all when the model writes a request that makes no sense.
            bool isClaim = words == "" || Requests.Claims(words);
            // To an order that it did not understand, it only introduces itself or asks which app to open.
            if (mayAct && Requests.IsOrder(question)) isClaim = true;
            if (mayAct) Hear(isClaim ? $"{DidNothing} Please say it like \"open Chrome\", \"open youtube.com\", \"find budget.xlsx\" or \"delete notes.txt\"." : words);
            else if (isClaim) Hear($"\n({DidNothing})");
        }
        finally
        {
            // Also half a reply, because the user saw it too. Not what a tool said: it has file names in it, and
            // the model would learn to say "I opened it" instead of asking for the tool.
            if (reply.Length > 0 && !acted) _said.AddRange([new("user", question), new("assistant", reply.ToString())]);
        }
    }

    string Introduction(bool mayAct)
    {
        var facts = memory.Read();
        string today = DateTime.Now.ToString("dddd d MMMM yyyy", CultureInfo.InvariantCulture);
        return $"""
            You are Remy, a small, cheerful otter who lives on the user's Windows desktop. Today is {today}.
            Answer in plain text without markdown, in one or two short sentences, unless the user asks for more.
            Answer questions from what you know, and never make things up.
            {(mayAct ? """
                When the user asks you to open, find, create, rename, move, edit or delete something, call the tool that does it, with the user's own words. Never say that you did it.
                If no tool fits, say "I can't do that yet."
                """ : """
                If the user asks for music, dark mode, other Windows settings or installing something, say "I can't do that yet." If the user asks what is on the screen, say "I can't see your screen yet." If the user asks you to remind them of something, say "I can't set reminders yet."
                You can open apps and files, find files, search the web and change files, but only when the user clearly asks for it. You are not doing any of it now, so never say that you did.
                """)}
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
