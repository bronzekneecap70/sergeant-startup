namespace SergeantStartup.Core;

/// <summary>
/// The names of the pages (tabs) and menu entries. They use title case, like book and movie titles:
/// every word starts with a capital letter, except short articles, prepositions and conjunctions that are not first.
/// </summary>
public static class Pages
{
    public const string StartupApps = "Startup Apps";
    public const string MyChanges = "My Changes";
    public const string BootTimer = "Boot Timer";

    public static readonly string[] Tabs = { StartupApps, MyChanges, BootTimer };

    /// <summary>Every button and menu text that the title case rule covers.</summary>
    public static readonly string[] Commands =
    {
        "Scan Again", "Turn Off Suggested", "Turn Off", "Turn On", "Undo", "Undo All", "Show Details", "Hide Details",
        "Report a Bug", "Request a Feature", "Open Logs Folder", "About Sergeant Startup", "Send", "Cancel", "OK",
        "See the Log", "Theme", "Holiday Costumes", "Shaking Text",
        "Start Later", "Start at Once", "1 Minute Later", "2 Minutes Later", "Read Again", "Sneak Alert", "Turn On Sneak Alert",
        "Turn Off Sneak Alert", "Open Sergeant Startup", "Exit", "Restart in Admin Mode", "What's New",
    };
}

/// <summary>Checks the "book title" capital letter rule.</summary>
public static class TitleCase
{
    private static readonly HashSet<string> SmallWords = new(StringComparer.Ordinal)
    {
        "a", "an", "the", "and", "but", "or", "nor", "for", "so", "yet",
        "at", "by", "in", "of", "on", "to", "up", "as", "via", "per", "off", "out",
    };

    /// <summary>"turn off a slow app" -> "Turn Off a Slow App". The first and last word always get a capital.</summary>
    public static string Apply(string text)
    {
        var words = text.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            var word = words[i];
            if (word.Length == 0) continue;
            var lower = word.ToLowerInvariant();
            var keepSmall = i > 0 && i < words.Length - 1 && SmallWords.Contains(lower) && !IsPhrasalVerbPart(words, i);
            words[i] = keepSmall ? lower : char.ToUpperInvariant(word[0]) + word[1..];
        }
        return string.Join(' ', words);
    }

    /// <summary>True when the text already follows the rule.</summary>
    public static bool IsTitleCase(string text) => Apply(text) == text;

    // "Turn Off", "Sign Up", "Back Up": a small word right after a verb is part of the verb and gets a capital.
    private static readonly HashSet<string> Verbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "turn", "sign", "back", "set", "log", "check", "start", "shut", "clean", "speed", "look", "find", "give", "take",
    };

    private static bool IsPhrasalVerbPart(string[] words, int i) =>
        i > 0 && Verbs.Contains(words[i - 1]) && words[i].ToLowerInvariant() is "off" or "on" or "up" or "out" or "back";
}

/// <summary>The mascot size rule shared by the family: about a quarter of the window height, 180 to 300 units,
/// at a whole pixel scale so the pixel art stays sharp.</summary>
public static class MascotSize
{
    public const double Min = 180;
    public const double Max = 300;

    /// <summary>The whole-number scale for a sprite of <paramref name="spriteHeight"/> pixels.</summary>
    public static int Scale(double innerHeight, int spriteHeight)
    {
        var target = Math.Clamp(innerHeight / 4, Min, Max);
        var scale = (int)Math.Floor(target / spriteHeight);
        var smallest = (int)Math.Ceiling(Min / spriteHeight);
        var largest = (int)Math.Floor(Max / spriteHeight);
        return Math.Clamp(scale, smallest, Math.Max(smallest, largest));
    }
}
