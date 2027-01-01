using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Remy;

/// <summary>Read runs. Reversible runs when the target is valid. Persistent and Destructive always ask.</summary>
public enum Risk { Read = 1, Reversible, Persistent, Destructive }

/// <summary>A request for one tool, from a simple rule or from the model. Nothing in it is trusted yet.</summary>
public sealed record Call(string Tool, IReadOnlyDictionary<string, string> Args)
{
    public Call(string tool, params (string Name, string Value)[] args) : this(tool, args.ToDictionary(a => a.Name, a => a.Value)) { }

    /// <summary>Reads what the model asked for. Every argument must be text.</summary>
    public static Call Read(JsonElement function)
    {
        if (function.ValueKind == JsonValueKind.Object && function.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
            && function.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object && args.EnumerateObject().All(a => a.Value.ValueKind == JsonValueKind.String))
        {
            var read = new Dictionary<string, string>();
            if (args.EnumerateObject().All(a => read.TryAdd(a.Name, a.Value.GetString()!))) return new(name.GetString()!, read);
        }
        throw new AssistantException("I got mixed up and did nothing. Please say it in another way, like \"open Chrome\" or \"find budget.xlsx\".");
    }
}

/// <summary>One checked action, ready to run.</summary>
/// <param name="What">For the log: what it is about, without the contents of files.</param>
/// <param name="Run">Does it and says what really happened.</param>
/// <param name="Title">The question for the user, for actions that need approval.</param>
/// <param name="Details">Exactly what will change.</param>
/// <param name="Yes">What the button to approve says.</param>
public sealed record Deed(Risk Risk, string What, Func<CancellationToken, string> Run, string Title = "", string Details = "", string Yes = "");

/// <summary>Everything Remy can do on this PC. The model only names a tool; this code checks it, sets its risk and asks the user.</summary>
/// <param name="folders">The folders Remy may change, as the user chose them.</param>
/// <param name="limit">Longest time for one action.</param>
/// <param name="answer">Longest wait for the user's approval. No answer means no.</param>
public sealed class Tools(Computer computer, Func<IReadOnlyList<string>> folders, ActionLog log, TimeSpan? limit = null, TimeSpan? answer = null)
{
    public delegate Task<bool> Approval(Deed deed, CancellationToken cancel);

    sealed record Arg(string Name, string About, bool Optional = false, int Max = 260);
    sealed record Tool(string Name, string Label, string About, params Arg[] Args);

    static readonly Tool[] All =
    [
        new("open", "Open", "Open an app, a file or a folder.", new("name", "Its name, in the user's words"), new("kind", "app, file or folder", true), new("place", "Drive or folder it is in, if the user named one", true)),
        new("switch_window", "Switch window", "Bring an app that is already open to the front.", new Arg("name", "App or window title")),
        new("search_files", "Search files", "Only when the user asks where a file is or wants a list of files.", new("words", "Words from the file name"), new("place", "Drive or folder, if the user named one", true)),
        new("search_web", "Search web", "Search the internet in the user's browser.", new("words", "What to search for"), new("site", "youtube, if the user wants a video", true)),
        new("open_website", "Open website", "Open a website whose address the user gave.", new Arg("address", "Its address, such as youtube.com", Max: 2000)),
        new("create_file", "Create file", "Create a new text file.", new("file", "File name"), new("folder", "Folder, if the user named one", true), new("text", "What to write in it", true, 4000)),
        new("rename_file", "Rename file", "Give a file a new name.", new("file", "File name now"), new("new_name", "New file name")),
        new("move_file", "Move file", "Move or put a file into another folder.", new("file", "File name"), new("folder", "Folder to move it to")),
        new("add_to_file", "Add to file", "Write more text at the end of a file.", new("file", "File name"), new("text", "Text to add", Max: 4000)),
        new("replace_in_file", "Replace in file", "Change words inside a file.", new("file", "File name"), new("old", "Words in the file now", Max: 2000), new("new", "Words to put there instead", Max: 2000)),
        new("delete_file", "Delete file", "Delete a file or get rid of it.", new Arg("file", "File name")),
    ];

    // Plain text that Windows opens and never runs.
    static readonly HashSet<string> TextTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".csv", ".tsv", ".log", ".json", ".xml", ".yml", ".yaml", ".toml", ".ini", ".html", ".htm", ".css", ".cs", ".java", ".c", ".h", ".cpp", ".tex", ".srt",
    };

    // Everything else counts as a program, so a type that nobody thought of asks first.
    static readonly HashSet<string> SafeTypes = new(TextTypes, StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".doc", ".odt", ".rtf", ".xlsx", ".xls", ".ods", ".pptx", ".ppt", ".odp", ".epub", ".zip", ".7z", ".rar",
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".heic", ".tif", ".tiff", ".svg", ".ico", ".psd",
        ".mp3", ".wav", ".flac", ".m4a", ".ogg", ".mp4", ".mkv", ".mov", ".avi", ".webm", ".ipynb",
    };

    const int Shown = 8;
    const string Busy = "That took too long, so I stopped. Nothing was changed.";

    // What Remy listed or used last, for "open 2" and "delete it": paths, apps and windows.
    List<object> _listed = [];
    // The request that waits for the user to pick from that list, and which argument is missing.
    (Call Call, string Arg)? _waiting;

    /// <summary>True after a question that a number answers.</summary>
    public bool IsWaiting => _waiting is not null;

    /// <summary>True while something is being changed, which must not be stopped halfway.</summary>
    public bool IsChanging { get; private set; }

    /// <summary>The tools as the model gets to see them. The risk is not its business.</summary>
    public static object Offer { get; } = All.Select(t => new
    {
        type = "function",
        function = new
        {
            name = t.Name, description = t.About,
            parameters = new { type = "object", properties = t.Args.ToDictionary(a => a.Name, a => new { type = "string", description = a.About }), required = t.Args.Where(a => !a.Optional).Select(a => a.Name) },
        },
    }).ToArray();

    /// <summary>The request that this short answer completes, such as "2" after a list, or null.</summary>
    public Call? Answer(string text)
    {
        var waiting = _waiting;
        _waiting = null;
        return waiting is var (call, arg) && Number(text) is { } n ? call with { Args = new Dictionary<string, string>(call.Args) { [arg] = $"{n}" } } : null;
    }

    /// <summary>Checks the request, asks for approval where needed, does it, and returns what really happened. Throws an AssistantException when it can't.</summary>
    /// <param name="asked">The user's own words when the model made the request, or null for a simple rule.</param>
    public async Task<string> Use(Call call, string? asked, Approval approve, CancellationToken cancel)
    {
        Deed? deed = null;
        string label = All.FirstOrDefault(t => t.Name == call.Tool)?.Label ?? "Unknown tool";
        string? Log(string result) => log.Write(label, deed?.Risk, deed?.What ?? string.Join(", ", call.Args.Where(a => a.Key is not ("text" or "old" or "new")).Select(a => a.Value).Prepend(label == "Unknown tool" ? call.Tool : "").Where(a => a != "")), result);
        string Done(string result, string words) => Log(result) is { } problem ? $"{words}\n(I could not write this in the action log. {problem})" : words;
        try
        {
            Validate(call);
            if (asked is not null) call = Ground(call, asked);
            deed = await InTime(stop => Check(call, stop), Busy, cancel);
            if (deed.Risk >= Risk.Persistent && !await IsApproved(deed, approve, cancel)) return Done("not approved", "Okay, I left everything as it was.");
            IsChanging = deed.Risk >= Risk.Persistent;
            string words = await InTime(deed.Run, IsChanging ? "That took too long, so I stopped waiting. It may still finish, so please check." : Busy, IsChanging ? default : cancel);
            return Done(words.Split('\n')[0], words);
        }
        catch (AssistantException e) { Log("not done: " + e.Message); throw; }
        catch (OperationCanceledException) { Log("stopped by you"); throw; }
        finally { IsChanging = false; }
    }

    async Task<bool> IsApproved(Deed deed, Approval approve, CancellationToken cancel)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        wait.CancelAfter(answer ?? TimeSpan.FromMinutes(2));
        try
        {
            bool yes = await approve(deed, wait.Token);
            cancel.ThrowIfCancellationRequested();
            // An answer that comes too late is a no.
            return yes && !wait.IsCancellationRequested;
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return false; }
    }

    /// <summary>Works on a thread of its own, so Remy keeps moving, and gives up after the limit.</summary>
    async Task<T> InTime<T>(Func<CancellationToken, T> work, string late, CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = stop.Token;
        var thread = new Thread(() =>
        {
            try { done.TrySetResult(work(token)); }
            catch (Exception e) { done.TrySetException(e); }
        }) { IsBackground = true };
        // The Start menu and the Recycle Bin need it.
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try { return await done.Task.WaitAsync(limit ?? TimeSpan.FromSeconds(20), cancel); }
        catch (TimeoutException) when (!done.Task.IsCompleted) { throw new AssistantException(late); }
        // Windows has hundreds of ways to say no.
        catch (Exception e) when (e is not (AssistantException or OperationCanceledException)) { throw new AssistantException($"That did not work. {e.Message}"); }
        finally { stop.Cancel(); }
    }

    static void Validate(Call call)
    {
        var tool = All.FirstOrDefault(t => t.Name == call.Tool) ?? throw new AssistantException("I don't have a tool for that, so I did nothing.");
        if (call.Args.Keys.FirstOrDefault(k => tool.Args.All(a => a.Name != k)) is not null) throw new AssistantException("I got mixed up about that and did nothing. Please say it in another way.");
        foreach (var arg in tool.Args)
        {
            bool isEmpty = !call.Args.TryGetValue(arg.Name, out var value) || value.Trim() == "";
            // Replacing words with nothing is a way to remove them.
            if (isEmpty && !arg.Optional && !(arg.Name == "new" && value is not null)) throw new AssistantException("I did not catch everything I need for that. Please say it again with the full name, like \"delete notes.txt\".");
            if (value?.Length > arg.Max) throw new AssistantException("That is too long for me, so I did nothing.");
        }
    }

    /// <summary>The model may only point at things that the user named, because it fills in the rest itself.</summary>
    static Call Ground(Call call, string asked)
    {
        var args = new Dictionary<string, string>(call.Args);
        // The model forgets it, or shortens it to the last folder.
        if (call.Tool is "open" or "search_files" && Requests.PlaceIn(asked) is { } place) args["place"] = place;
        foreach (var name in args.Keys.Where(k => k is "name" or "file" or "folder" or "place" or "new_name" or "address").ToArray())
        {
            string value = args[name].Trim(), last = value.TrimEnd('\\', '/').Split('\\', '/')[^1];
            bool IsSaid(string words) => words != "" && Regex.IsMatch(asked, $@"(?<!\w){Regex.Escape(words)}(?!\w)", RegexOptions.IgnoreCase);
            // "The invoice from March" is not in a folder.
            if (name == "place" && !Paths.IsFull(value) && Paths.Known(value) is null && !asked.Contains("folder", StringComparison.OrdinalIgnoreCase)) args.Remove(name);
            else if (IsSaid(value)) continue;
            // It likes to add a folder or an ending of its own.
            else if ((IsSaid(last) ? last : IsSaid(Path.GetFileNameWithoutExtension(last)) ? Path.GetFileNameWithoutExtension(last) : null) is { } said) args[name] = said;
            // The user sees the name of a new file before it is made.
            else if (name == "file" && call.Tool == "create_file") args[name] = last;
            else if (name == "place" || (name == "folder" && call.Tool == "create_file")) args.Remove(name);
            else throw new AssistantException("I am not sure which one you mean, so I did nothing. Please tell me its name, like \"open notes.txt\".");
        }
        return call with { Args = args };
    }

    /// <summary>Checks every argument, finds what it points to, and sets the risk. Changes nothing.</summary>
    Deed Check(Call call, CancellationToken stop)
    {
        string? Get(string name) => call.Args.TryGetValue(name, out var value) && value.Trim() != "" ? value.Trim() : null;
        // Asks the user to pick one, and remembers what for.
        Deed Which(string arg, string question, IReadOnlyList<object> options) => new(Risk.Read, call.Args.GetValueOrDefault(arg, ""), _ =>
        {
            string list = Listed(options);
            _waiting = (call, arg);
            return $"{question}{(options.Count > Shown ? $" These are the first {Shown}." : "")}\n{list}\nTell me its number.";
        });

        switch (call.Tool)
        {
            case "open":
            {
                string name = Get("name")!, kind = Get("kind")?.ToLowerInvariant() ?? "";
                if (kind is not ("" or "app" or "file" or "folder")) throw new AssistantException("I can only open apps, files and folders.");
                if (Referred(name) is { } known) return known is App one ? Open(one) : known is string item ? Open(item) : Show((OpenWindow)known);
                if (Paths.IsFull(name)) return Open(name);
                string? place = Get("place") is { } p ? Place(p, computer.Drives, stop) : null;
                if (kind == "app" || (kind == "" && place is null))
                {
                    var apps = Match(computer.Apps(), a => a.Name, name.ToLowerInvariant() is "vs code" or "vscode" ? "Visual Studio Code" : name);
                    if (apps.Count == 1) return Open(apps[0]);
                    if (apps.Count > 1) return Which("name", $"I know {apps.Count} apps like that. Which one?", apps);
                    if (kind == "app") throw new AssistantException($"I could not find an app called \"{name}\" in the Start menu.");
                }
                // The model names the folder twice: open Art, in the Art folder.
                if (place is not null && kind != "file" && Path.GetFileName(place).Equals(name, StringComparison.OrdinalIgnoreCase)) return Open(place);
                IReadOnlyList<string> places = place is null ? computer.Drives : [place];
                // "An image from the Art folder" is any image in there, unless a folder has that name.
                var named = Search(name, places, stop);
                if (place is not null && FileSearch.TypeOf(name) is { } endings && !named.Any(f => f.IsFolder && FileSearch.IsNamed(f, name))) named = FileSearch.Find("", places, stop, endings);
                var files = named.Where(f => kind != "folder" || f.IsFolder).Where(f => kind != "file" || !f.IsFolder).Select(f => f.Path).ToList();
                return files.Count switch
                {
                    0 => throw new AssistantException($"I could not find {(kind == "" ? "an app, file or folder" : $"a {kind}")} called \"{name}\"{(place is null ? "" : $" in {place}")}.{(kind == "" && place is null && !name.Contains(' ') && !name.Contains('.') ? $" For a website, say \"open {name}.com\"." : "")}"),
                    1 => Open(files[0]),
                    _ => Which("name", $"I found {files.Count} like that. Which one?", files),
                };
            }
            case "switch_window":
            {
                string name = Get("name")!;
                if (Referred(name) is OpenWindow known) return Show(known);
                var windows = computer.Windows().Where(w => w.Title.Contains(name, StringComparison.OrdinalIgnoreCase) || w.App.Equals(name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)).ToList();
                return windows.Count switch
                {
                    0 => throw new AssistantException($"I see no open window called \"{name}\". Say \"open {name}\" to start it."),
                    1 => Show(windows[0]),
                    _ => Which("name", $"I see {windows.Count} windows like that. Which one?", windows),
                };
            }
            case "search_files":
            {
                string words = Get("words")!;
                string? place = Get("place") is { } p ? Place(p, computer.Drives, stop) : null;
                return new(Risk.Read, $"\"{words}\"{(place is null ? "" : $" in {place}")}", stop =>
                {
                    IReadOnlyList<string> places = place is null ? computer.Drives : [place];
                    var found = (place is not null && FileSearch.TypeOf(words) is { } type ? FileSearch.Find("", places, stop, type) : FileSearch.Find(words, places, stop)).Select(f => f.Path).ToList();
                    if (found.Count == 0) return $"I found nothing called \"{words}\"{(place is null ? "" : $" in {place}")}.";
                    string list = Listed(found);
                    return $"I found {found.Count}{(found.Count > Shown ? $". These are the first {Shown}" : "")}:\n{list}\nSay \"open 1\" to open one.";
                });
            }
            case "search_web":
            {
                string words = Get("words")!;
                var (start, where) = Get("site")?.ToLowerInvariant() switch
                {
                    null or "google" => ("https://www.google.com/search?q=", "the web"),
                    "youtube" => ("https://www.youtube.com/results?search_query=", "YouTube"),
                    _ => throw new AssistantException("I can only search the web and YouTube."),
                };
                return new(Risk.Reversible, $"{where}: \"{words}\"", stop => computer.Open(start + Uri.EscapeDataString(words), stop)
                    ? $"I searched {where} for \"{words}\" in your browser.{(where == "YouTube" ? " Please click the video you want, I can't play it myself." : "")}" : $"I sent \"{words}\" to your browser. Its window may be behind the others.");
            }
            case "open_website":
            {
                string address = Get("address")!;
                // Only ordinary websites: no other kinds of links, names hidden in front of an @, or addresses on this network.
                if (!Uri.TryCreate(address.Contains("://") ? address : "https://" + address, UriKind.Absolute, out var site) || site.Scheme is not ("https" or "http")
                    || site.UserInfo != "" || site.HostNameType != UriHostNameType.Dns || !site.Host.Contains('.') || address.Any(c => char.IsWhiteSpace(c) || c == '\\'))
                    throw new AssistantException($"\"{address}\" is not a website address I can open.");
                return new(Risk.Reversible, site.AbsoluteUri, stop => computer.Open(site.AbsoluteUri, stop)
                    ? $"I opened {site.Host} in your default browser." : $"I sent {site.Host} to your default browser. Its window may be behind the others.");
            }
            case "create_file":
            {
                string file = Get("file")!, text = Get("text") ?? "";
                // A number is the answer to the question below.
                string? folder = Get("folder") is { } f ? Number(f) is null ? f : Referred(f) as string : null;
                if (Paths.IsFull(file)) (file, folder) = (Path.GetFileName(file.Replace('/', '\\')), Path.GetDirectoryName(Paths.Full(file)));
                if (Path.GetExtension(Paths.Name(file)) == "") file += ".txt";
                if (!TextTypes.Contains(Path.GetExtension(file))) throw new AssistantException("I can only create plain text files, such as .txt and .md.");
                var allowed = folders();
                if (folder is null && allowed.Count > 1) return Which("folder", $"In which folder shall I put {file}?", allowed);
                string path = New(Path.Combine(folder is null ? allowed.FirstOrDefault() ?? "C:" : Place(folder, allowed, stop), file));
                return new(Risk.Persistent, path, _ =>
                {
                    New(path);
                    // Fails when the file exists, even if it appeared just now.
                    using (var made = new StreamWriter(new FileStream(path, FileMode.CreateNew))) made.Write(text);
                    _listed = [path];
                    return $"I created {file} in {Path.GetDirectoryName(path)}.";
                }, "Create this file?", $"{path}\n\n{(text == "" ? "It will be empty." : $"With this text:\n{text}")}", "Yes, create");
            }
        }

        // The rest changes a file that exists.
        var hits = Target(Get("file")!, stop);
        if (hits.Count > 1) return Which("file", $"I found {hits.Count} files like that. Which one?", hits);
        string target = Existing(hits[0]), was = Path.GetFileName(target), type = Path.GetExtension(target);
        var seen = State(target);
        // Checked again after the approval, because the user can take two minutes to answer.
        void Again()
        {
            Existing(target);
            if (State(target) != seen) throw new AssistantException($"{was} changed while I was waiting for your answer, so I did nothing. Please ask again.");
        }

        switch (call.Tool)
        {
            case "delete_file":
                return new(Risk.Destructive, target, _ =>
                {
                    Again();
                    computer.Recycle(target);
                    if (File.Exists(target)) throw new AssistantException($"Windows did not delete {was}. It is still there.");
                    _listed = [];
                    return $"I moved {was} to the Recycle Bin.";
                }, "Move this file to the Recycle Bin?", $"{target}\n\n{Size(seen.Length)}, last changed {seen.Changed.ToLocalTime():d MMMM yyyy, HH:mm}", "Yes, delete");
            case "rename_file" or "move_file":
            {
                bool isMove = call.Tool == "move_file";
                string to;
                if (isMove) to = Path.Combine(Place(Get("folder")!, folders(), stop), was);
                else
                {
                    string name = Get("new_name")!;
                    to = Path.Combine(Path.GetDirectoryName(target)!, Paths.Name(Path.GetExtension(name) == "" ? name + type : name));
                }
                // Only other capitals is a new name too.
                to = !isMove && Paths.Same(to, target) && to != target ? Paths.Changeable(to, folders()) : New(to);
                string note = Path.GetExtension(to).Equals(type, StringComparison.OrdinalIgnoreCase) ? "" : $"\n\nThis also changes its type from {(type == "" ? "none" : type)} to {Path.GetExtension(to)}.";
                return new(Risk.Persistent, $"{target} to {to}", _ =>
                {
                    Again();
                    if (!Paths.Same(to, target)) New(to);
                    // Fails when there is a file with that name.
                    File.Move(target, to, false);
                    _listed = [to];
                    return isMove ? $"I moved {was} to {Path.GetDirectoryName(to)}." : $"I renamed {was} to {Path.GetFileName(to)}.";
                }, isMove ? "Move this file?" : "Rename this file?", $"From: {target}\nTo: {to}{note}", isMove ? "Yes, move" : "Yes, rename");
            }
            case "add_to_file" or "replace_in_file":
            {
                bool isAdd = call.Tool == "add_to_file";
                string text = Get("text") ?? "", old = call.Args.GetValueOrDefault("old", ""), with = call.Args.GetValueOrDefault("new", "");
                string after = isAdd ? TextFile.Added(target, text) : TextFile.Replaced(target, old, with);
                return new(Risk.Persistent, target, _ =>
                {
                    Again();
                    TextFile.Write(target, after);
                    _listed = [target];
                    return isAdd ? $"I added it at the end of {was}." : $"I changed it in {was}.";
                }, isAdd ? "Add this at the end of the file?" : "Change this in the file?", $"{target}\n\n{(isAdd ? $"New text:\n{text}" : $"Now:\n{old}\n\nNew:\n{(with == "" ? "(nothing, the words go away)" : with)}")}", isAdd ? "Yes, add" : "Yes, change");
            }
        }
        throw new AssistantException("I don't have a tool for that, so I did nothing.");
    }

    Deed Open(App app) => new(Risk.Reversible, app.Name, stop => computer.Open("shell:AppsFolder\\" + app.Id, stop)
        ? $"I opened {app.Name}." : $"I asked Windows to open {app.Name}, but I see no new window yet.");

    Deed Show(OpenWindow window) => new(Risk.Reversible, window.Title, stop => computer.Focus(window.Id, stop)
        ? $"Here is {window.Title}." : $"Windows did not let me bring {window.Title} to the front. Please click it on the taskbar.");

    Deed Open(string text)
    {
        string path = Paths.Full(text), name = Path.GetFileName(path), type = Path.GetExtension(path);
        if (!Directory.Exists(path) && !File.Exists(path)) throw new AssistantException($"There is no file or folder {path}.");
        string Start(string target, CancellationToken stop)
        {
            _listed = [path];
            return computer.Open(target, stop) ? $"I opened {(name == "" ? path : name)}." : $"I asked Windows to open {(name == "" ? path : name)}, but I see no new window yet.";
        }
        // The \ at the end matters: next to a folder "tool", Windows could otherwise start "tool.exe".
        if (Directory.Exists(path)) return new(Risk.Reversible, path, stop => Start(path.TrimEnd('\\') + "\\", stop));
        if (SafeTypes.Contains(type)) return new(Risk.Reversible, path, stop => Start(path, stop));
        if (type == "") throw new AssistantException($"{name} has no type at the end of its name, so I don't know how to open it.");
        var seen = State(path);
        return new(Risk.Destructive, path, stop => State(path) == seen ? Start(path, stop) : throw new AssistantException($"{name} changed while I was waiting for your answer, so I did not open it."), "Open this file? It may be a program.", $"{path}\n\nA {type} file can run and change things on this PC. Only open it if you trust it.", "Yes, open");
    }

    /// <summary>A place for a file that is not there yet.</summary>
    string New(string path)
    {
        path = Paths.Changeable(path, folders());
        if (File.Exists(path) || Directory.Exists(path)) throw new AssistantException($"There is already something called {Path.GetFileName(path)} in {Path.GetDirectoryName(path)}. I never replace files, so I did nothing.");
        return Directory.Exists(Path.GetDirectoryName(path)) ? path : throw new AssistantException($"There is no folder {Path.GetDirectoryName(path)}.");
    }

    string Existing(string path)
    {
        path = Paths.Changeable(path, folders());
        if (Directory.Exists(path)) throw new AssistantException($"{path} is a folder. I only change files, one at a time.");
        return File.Exists(path) ? path : throw new AssistantException($"There is no file {path}.");
    }

    /// <summary>The files that the user could mean, never folders.</summary>
    List<string> Target(string file, CancellationToken stop)
    {
        if (Referred(file) is { } known) return known is string path ? [path] : throw new AssistantException("That is not a file, so I can't change it.");
        if (Paths.IsFull(file)) return [file];
        if (file.Contains('*') || Regex.IsMatch(file, @"^(all|every|everything)\b", RegexOptions.IgnoreCase)) throw new AssistantException("I only change one file at a time. Please tell me its name.");
        var allowed = folders();
        // Says so when there are none.
        if (allowed.Count == 0) Paths.Changeable("C:\\", allowed);
        var found = Search(file, allowed, stop).Where(f => !f.IsFolder).Select(f => f.Path).ToList();
        return found.Count > 0 ? found : throw new AssistantException($"I found no file called \"{file}\" in the folders I may change.");
    }

    /// <summary>Exact names if there are any, otherwise names that have the words in them.</summary>
    List<Found> Search(string name, IReadOnlyList<string> places, CancellationToken stop)
    {
        // "notes.txt in documents"
        if (Regex.Match(name, @"^(?<file>.+\.\w+) (in|from|on|inside) (?<place>.+)$", RegexOptions.IgnoreCase) is { Success: true } both)
            (name, places) = (both.Groups["file"].Value, [Place(both.Groups["place"].Value, places, stop)]);
        Paths.Name(name);
        var found = FileSearch.Find(name, places.Where(Directory.Exists), stop);
        var exact = found.Where(f => FileSearch.IsNamed(f, name)).ToList();
        return exact.Count > 0 ? exact : found;
    }

    /// <summary>The folder that the user named: a drive, a path, "downloads", or the name of a folder in these places.</summary>
    static string Place(string text, IReadOnlyList<string> places, CancellationToken stop)
    {
        string name = Regex.Replace(text.Trim(), @"^((the|my) )?(drive (?=[a-z]$))?| (folder|drive)$", "", RegexOptions.IgnoreCase);
        if (Regex.IsMatch(name, "^[A-Za-z]$")) name += ":";
        if (Paths.IsFull(name) || Paths.Known(name) is not null)
        {
            string path = Paths.Full(Paths.Known(name) ?? name);
            return Directory.Exists(path) ? path : throw new AssistantException($"There is no folder {path}.");
        }
        var here = places.Where(Directory.Exists).ToList();
        string[] found = name.Contains('\\') ? [] : [.. here.Where(p => Path.GetFileName(Path.TrimEndingDirectorySeparator(p)).Equals(name, StringComparison.OrdinalIgnoreCase))
            .Concat(FileSearch.Find(name, here, stop).Where(f => f.IsFolder && Path.GetFileName(f.Path).Equals(name, StringComparison.OrdinalIgnoreCase)).Select(f => f.Path)).Distinct(StringComparer.OrdinalIgnoreCase)];
        // "Art folder from K3 folder in D drive": the last one first, then what is inside it.
        if (found.Length == 0 && Regex.Match(name, @"^(?<inner>.+) (in|from|on|inside) (?<outer>.+)$", RegexOptions.IgnoreCase) is { Success: true } nested)
            return Place(nested.Groups["inner"].Value, [Place(nested.Groups["outer"].Value, places, stop)], stop);
        Paths.Name(name);
        // The one right there is meant, rather than one deep inside.
        if (found.Where(f => here.Any(p => Paths.Same(Path.GetDirectoryName(f) ?? "", p))).ToArray() is [var near]) return near;
        return found.Length switch
        {
            0 => throw new AssistantException($"I could not find a folder called \"{name}\" there."),
            1 => found[0],
            _ => throw new AssistantException($"There are {found.Length} folders called \"{name}\", such as {found[0]} and {found[1]}. Please give me the full path."),
        };
    }

    /// <summary>The exact name if there is one, otherwise every name that has these words in it as whole words.</summary>
    static List<App> Match(List<App> all, Func<App, string> name, string wanted)
    {
        var exact = all.Where(a => name(a).Equals(wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        return exact.Count > 0 ? exact[..1] : [.. all.Where(a => Regex.IsMatch(name(a), $@"(?<!\w){Regex.Escape(wanted)}(?!\w)", RegexOptions.IgnoreCase))];
    }

    /// <summary>What "2", "the second one" or "it" points to in the last list, or null when the text is a name.</summary>
    object? Referred(string text)
    {
        if (Regex.IsMatch(text, @"^(it|that|this|that file|this file|the file|that one|this one)$", RegexOptions.IgnoreCase))
            return _listed.Count == 1 ? _listed[0] : throw new AssistantException("I am not sure which one you mean. Please tell me its name.");
        if (Number(text) is not { } n) return null;
        return n >= 1 && n <= _listed.Count ? _listed[n - 1] : throw new AssistantException(_listed.Count == 0 ? "I have no list to pick from. Please tell me its name." : $"My list goes from 1 to {_listed.Count}.");
    }

    static int? Number(string text)
    {
        string[] words = ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth"];
        var match = Regex.Match(text.Trim(), $@"^(the )?(number )?(?<n>\d{{1,2}}|{string.Join('|', words)})( one| file)?[.!]?$", RegexOptions.IgnoreCase);
        if (!match.Success) return null;
        return int.TryParse(match.Groups["n"].Value, out int n) ? n : Array.IndexOf(words, match.Groups["n"].Value.ToLowerInvariant()) + 1;
    }

    /// <summary>Remembers these for "open 2", and writes them as a list.</summary>
    string Listed(IReadOnlyList<object> items)
    {
        _listed = [.. items.Take(Shown)];
        return string.Join("\n", _listed.Select((item, i) => $"{i + 1}. " + item switch { App app => app.Name, OpenWindow window => window.Title, _ => item }));
    }

    /// <summary>Tells whether a file is still the one the user saw. Read at once, unlike FileInfo itself.</summary>
    static (long Length, DateTime Changed) State(string file) => new FileInfo(file) is var info ? (info.Length, info.LastWriteTimeUtc) : default;

    static string Size(long bytes) => bytes < 1024 ? $"{bytes} bytes" : bytes < 1024 * 1024 ? $"{bytes / 1024} KB" : $"{bytes / 1024.0 / 1024:F1} MB";
}
