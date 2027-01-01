using System.Text.RegularExpressions;

namespace Remy;

/// <summary>Turns clear requests into a tool call without the model, which is slow and often wrong. Anything else is for the model.</summary>
public static class Requests
{
    const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    // An ending such as ".txt".
    const string Ending = @"\.[A-Za-z]\w{0,9}";
    // Only common endings, because "notes.md" is a file and not a website in Moldova.
    const string Site = @"(https?://\S+|www\.\S+|([a-z0-9-]+\.)+(com|org|net|edu|gov|io|in|co|ai|dev|app|tv|me|uk)([/?#]\S*)?)";

    // Clearly a folder or drive. "Art folder from K3 folder in D drive" is one place too.
    const string PlaceWords = @"(the |my )?([A-Za-z]:\S*|[A-Za-z]:\\.+|drive [A-Za-z]|desktop|documents|downloads|pictures|photos|music|videos|.+ (folder|drive|in (desktop|documents|downloads|pictures|music|videos)|(in|on|from|inside) ([A-Za-z]:\S*|[A-Za-z]:\\.+)))";

    /// <summary>The folder or drive that the user named at the end, or null. The model often forgets it.</summary>
    public static string? PlaceIn(string text) => Match(Core(text), $@"^.*? (in|on|from|inside) (?<place>{PlaceWords})$")?["place"];

    /// <summary>Without the small words around a request, such as "and now" or "please".</summary>
    static string Core(string text) => Regex.Replace(Regex.Replace(text.Trim(), @"^((hey|hi|ok|okay|remy|and|then|now|also|next|so|just|please|can you|could you|would you|will you)[\s,!:]+)*", "", Loose),
        @"([\s,]+please)?[\s.!?]*$", "", Loose);

    /// <summary>Whether this tells Remy to do something, rather than asks or tells it something.</summary>
    public static bool IsOrder(string text) => Regex.IsMatch(Core(text), @"^(open|launch|start|run|go to|visit|find|search|locate|look (for|up)|google|create|make|rename|move|put|copy|edit|change|add|append|replace|delete|remove|erase|trash|switch|bring|show)\b", Loose);

    /// <summary>The tool calls that this text clearly asks for. More than one only for "open X and Y".</summary>
    public static Call[] ReadAll(string text) =>
        Read(text) is { } one ? [one]
        : Match(text, @"^(?<start>.*?\b(open|launch|start) )(?<x>[^,]+?) and (also )?((open|launch|start) )?(?<y>[^,]+)$") is { } two && Read(two["start"] + two["x"]) is { } first && (Read(two["y"]) ?? Read(two["start"] + two["y"])) is { } second ? [first, second] : [];

    /// <summary>The tool call that this text clearly asks for, or null.</summary>
    public static Call? Read(string text)
    {
        text = Core(text);
        if (text.Contains('\n')) return null;

        // The web. An address is opened, also when the user says "search for".
        if (Match(text, $@"^(open|launch|visit|go to|browse to|show me|search( for)?|(look|search) up|google) (the (web)?site )?(?<x>{Site}|youtube)$") is { } site)
            return new("open_website", ("address", site["x"].Equals("youtube", StringComparison.OrdinalIgnoreCase) ? "youtube.com" : site["x"]));
        // Playing is out of reach, but the search page is one click away from it.
        string asked = Regex.Replace(text, @",? (and|then|and then) (play|watch|open|start|click)( on)? (it|that|the (first )?(one|video|song|result))$", "", Loose);
        if ((Match(asked, @"^(search( for| up)?|look( for| up)?|find|play|watch|show me) (?<x>.+) (in|on) youtube(\.com)?$") ?? Match(asked, @"^((open|go to|visit) youtube(\.com)?,? (and |then )*)?(search|look)( on| in)? youtube(\.com)? for (?<x>.+)$")
            ?? Match(asked, @"^(open|go to|visit) youtube(\.com)?,? (and |then )*(search( for| up)?|look( for| up)|find|play|watch) (?<x>.+)$")) is { } video)
            return new("search_web", ("words", Bare(video["x"])), ("site", "youtube"));
        if (Match(text, @"^(google|(search|look)( on)? (the web|the internet|online|google) for|(look|search) up|(search|find|look)( for)? (?=.+ (online|on google|on the web|on the internet)$)) ?(?<x>.+?)( online| on google| on the web| on the internet)?$") is { } web)
            return new("search_web", ("words", web["x"]));

        // "An image" is any image, but only in a place: there are thousands elsewhere.
        if (Match(text, $@"^(?<verb>open|find|show( me)?|search for|look for|list) (all |any |every )?(the |my |a |an |some |one )?(?<type>[a-z]+)( files?)? (in|on|from|inside) (?<place>{PlaceWords})$") is { } some && FileSearch.TypeOf(some["type"]) is not null)
            return some["verb"].Equals("open", StringComparison.OrdinalIgnoreCase) ? new("open", ("name", some["type"]), ("place", some["place"])) : new("search_files", ("words", some["type"]), ("place", some["place"]));

        // Finding files, only when it is clearly about files: "find a recipe for soup" is not.
        if (Match(text, @"^(find|locate|search( for)?|look for|where is|where's|where are) (?<x>.+)$") is { } find)
        {
            string x = find["x"];
            string? place = null;
            if (Match(x, $@"^(?<x>.+?) (in|on|from|inside) (?<place>{PlaceWords})$") is { } both) (x, place) = (both["x"], both["place"]);
            bool isFile = place is not null || Regex.IsMatch(x, $@"\b(files?|folders?|documents?|pdfs?|spreadsheets?)\b|\w{Ending}$", Loose);
            string words = Regex.Replace(x, @"^(all |any |every )?(the |my |a |an )?((files?|folders?|documents?) )?((called|named|about|with) )?| (files?|folders?|documents?)$", "", Loose);
            words = Regex.Replace(words, @"\bpdfs\b", "pdf", Loose);
            if (!isFile || words == "" || IsVague(words)) return null;
            return place is null ? new("search_files", ("words", Bare(words))) : new("search_files", ("words", Bare(words)), ("place", place));
        }

        // Two things at once, or names with "to" in them, are not clear enough, unless there are quotes.
        bool isOne = !Regex.IsMatch(Regex.Replace(text, "\"[^\"]*\"", ""), @",| (and|then) ", Loose);

        if (Match(text, @"^switch( over)? to (?<x>.+)$") is { } show && isOne) return new("switch_window", ("name", Bare(Regex.Replace(show["x"], @"^(the |my )| (window|app)$", "", Loose))));

        if (Match(text, @"^(?<verb>open|launch|start) (?!(a|an|some|over|again|with|from|by|up)\b)(?<x>.+)$") is { } open && isOne)
        {
            string x = Regex.Replace(open["x"], @"^(the|my) ", "", Loose), kind = open["verb"].Equals("open", StringComparison.OrdinalIgnoreCase) ? "" : "app", place = "";
            if (kind == "" && Match(x, $@"^(?<x>.+?) (in|on|from|inside) (?<place>{PlaceWords})$") is { } both) (x, place) = (both["x"], both["place"]);
            // "the folder photos", "photos folder"
            if (Match(x, @"^(?<kind>app|file|folder) ((called|named) )?(?<x>.+)$") is { } before) (kind, x) = (before["kind"], before["x"]);
            else if (Match(x, @"^(?<x>.+) (?<kind>app|file|folder)$") is { } after) (kind, x) = (after["kind"], after["x"]);
            if (IsVague(x) || (kind == "app" && x.Split(' ').Length > 4)) return null;
            var args = new Dictionary<string, string> { ["name"] = Bare(x) };
            if (kind != "") args["kind"] = kind.ToLowerInvariant();
            if (place != "") args["place"] = place;
            return new("open", args);
        }

        // "remove" can also be about words in a file.
        if ((Match(text, @"^(delete|trash|recycle) (?<x>.+)$") ?? Match(text, $@"^(remove|bin|erase) (?<x>(the |my )?file .+|\S*{Ending}|""[^""]+{Ending}"")$")) is { } delete && isOne)
        {
            string x = File(delete["x"]);
            // "delete the last line in notes.txt" is an edit.
            return IsVague(x) || Regex.IsMatch(x, @"\b(line|lines|word|words|text|sentence|paragraph)\b.* (in|from|of) ", Loose) ? null : new("delete_file", ("file", x));
        }

        if (Regex.Count(Regex.Replace(text, "\"[^\"]*\"", ""), " (to|into) ", Loose) == 1 && isOne)
        {
            if (Match(text, @"^rename (?<x>.+) to (?<y>.+)$") is { } rename) return new("rename_file", ("file", File(rename["x"])), ("new_name", Bare(rename["y"])));
            if (Match(text, $@"^(move|put) (?<x>it|that|this|.*{Ending}""?|(the |my )?file .+) (to|into) (?<y>.+)$") is { } move) return new("move_file", ("file", File(move["x"])), ("folder", Bare(move["y"])));
        }

        // What to write must be in quotes or plain words; "add a poem to notes.txt" needs the model.
        const string Words = @"(?!(a|an|the|some|my|this|that|it|line)\b)";
        if (Match(text, $@"^(add|append|put|write) ((the (words?|text|line)|a (line|note)) ((saying|that says|with) )?)?{Words}(?<text>.+) (to|in|into|at the end of) (?<x>(the |my )?(file )?\S+{Ending}|""[^""]+{Ending}"")$") is { } add)
            return new("add_to_file", ("file", File(add["x"])), ("text", Bare(add["text"])));
        if ((Match(text, $@"^(change|replace) {Words}(?<old>.+?) (to|with|by) (?<new>.+) in (?<x>(the |my )?(file )?\S+{Ending}|""[^""]+{Ending}"")$")
            ?? Match(text, $@"^in (?<x>(the |my )?(file )?\S+{Ending}|""[^""]+{Ending}""),? (change|replace) {Words}(?<old>.+?) (to|with|by) (?<new>.+)$")) is { } swap)
            return new("replace_in_file", ("file", File(swap["x"])), ("old", Bare(swap["old"])), ("new", Bare(swap["new"])));
        if (Match(text, $@"^(create|make) (a |an )?(new |empty |text )*(file )?((called|named) )?(?<x>\S+{Ending}|""[^""]+"")( (in|on) (?<place>(?:(?! with ).)+))?( with( the (text|words))? {Words}(?<text>.+))?$") is { } create)
        {
            var args = new Dictionary<string, string> { ["file"] = Bare(create["x"]) };
            if (create["place"] != "") args["folder"] = Bare(create["place"]);
            if (create["text"] != "") args["text"] = Bare(create["text"]);
            return new("create_file", args);
        }
        return null;
    }

    /// <summary>The model promises more than it can do, so this question gets a fixed answer.</summary>
    public static bool IsAboutAbilities(string text) => Regex.IsMatch(text.Trim(), @"^(help|what (all )?(can|do) you do|what are you able to do|how can you help( me)?)( for me)?[\s?.!]*$", Loose);

    /// <summary>The answer to a request to do something inside an app, which Remy can't, or null. The model would only talk around it.</summary>
    public static string? InsideApp(string text)
    {
        if (Regex.IsMatch(Core(text), @"^(how|why|who|what|tell me|explain)\b", Loose)
            || !Regex.IsMatch(Core(text), $@"^(click|scroll|tap|press|log in|sign in)\b|\b(guest|incognito|private) (mode|window|tab)\b|\b(select|choose|pick|use|switch to)\b.*\bprofile\b(?!\.\w)|{Site} (in|on|with|using) \w+", Loose)) return null;
        string example = Match(text, $@"(?<x>{Site})") is { } site ? site["x"].TrimEnd('.', ',', '?', '!') : "youtube.com";
        return $"I can't do things inside an app yet, such as clicking, or choosing a profile, guest mode or which browser to use. I can open a website in your default browser: say \"open {example}\".";
    }

    /// <summary>Whether the model should get the tools, which makes it slow. Questions about how or why are just chat.</summary>
    public static bool MayBeAction(string text) => !Regex.IsMatch(Core(text), @"^(how|why|who|what is|what's|what are|what does|tell me|explain|(write|find)( me)? (a|an|some) (?!.*(\bfile|\bfolder|\bpdf|\w\.\w)))\b", Loose)
        && Regex.IsMatch(text, $@"\b(open|launch|start|run|find|search|locate|look (for|up|at)|google|create|make|rename|move|put|copy|edit|change|add|append|write|save|replace|delete|remove|erase|trash|rid of|switch|bring|show|files?|folders?|documents?|windows?|browser|internet|online|pdfs?)\b|\w{Ending}\b", Loose);

    /// <summary>Whether a reply claims an action on this PC. The model does so without having done anything.</summary>
    public static bool Claims(string reply) => Regex.IsMatch(reply,
        @"\b(I|I've|I’ve|I have|I'm|I’m|I am|I'll|I’ll|I will|let me)( have| just| already| now|( am)? going to)* (open|clos|launch|start|creat|made|mak|renam|mov|put|cop|edit|chang|add|append|wr[io]t|sav|replac|delet|remov|eras|switch|search|look|find|found|brought|bring|play|set|turn|install|download|sen[dt])\w*\b|^\W*(done|opening|opened|deleted|deleting|created|creating|renamed|moved|moving|added|saved|playing|searching|starting)\b", Loose);

    static bool IsVague(string name) => Regex.IsMatch(name.Trim('"'), @"^(files?|folders?|apps?|windows?|things?|something|anything|stuff|documents?|(an?|the|my|some|all|any) (files?|folders?|apps?|things?))$", Loose);

    /// <summary>Without the words around a file name.</summary>
    static string File(string text) => Bare(Regex.Replace(text, @"^(the |my )?(file )?((called|named) )?| file$", "", Loose));

    static string Bare(string text) => text.Trim() is ['"' or '\'' or '“', .. var inside, '"' or '\'' or '”'] ? inside : text.Trim();

    static Dictionary<string, string>? Match(string text, string pattern) => Regex.Match(text, pattern, Loose) is { Success: true } found
        ? found.Groups.Cast<Group>().ToDictionary(g => g.Name, g => g.Value) : null;
}
