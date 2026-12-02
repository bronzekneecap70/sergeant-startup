using System.Text.Json;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.Core.Advice;

/// <summary>What the Sergeant suggests for one startup app.</summary>
public enum Verdict
{
    /// <summary>It does not need to start with Windows.</summary>
    TurnOff,

    /// <summary>It depends on what the user wants (or the app is not on the Sergeant's list).</summary>
    YourCall,

    /// <summary>It does an important job in the background.</summary>
    Keep,
}

/// <summary>A rough boot cost from the app list. It is an estimate, not a measurement on the user's PC.</summary>
public enum Impact { High, Medium, Low, Unknown }

/// <summary>The advice for one entry: the verdict, the boot cost, and one short reason.</summary>
public sealed record AppAdvice(Verdict Verdict, Impact Impact, string Kind, string Why, bool Known);

/// <summary>
/// The Sergeant's app list (data/apps.json). It knows common startup apps by their program file name and gives
/// each one a verdict and a boot cost. Apps that are not on the list get "Your call".
/// </summary>
public sealed class AppCatalog
{
    private sealed record KindInfo(string Label, Verdict Verdict, Impact Impact, string Why);

    private sealed record Entry(string Name, string Kind, string[] Files, string[] Names);

    private readonly Dictionary<string, KindInfo> _kinds;
    private readonly List<Entry> _apps;

    public int Version { get; }

    public int Count => _apps.Count;

    public static readonly AppAdvice Unknown = new(Verdict.YourCall, Impact.Unknown, "Not on my list",
        "I do not know this app yet. If you do not know it either, search its name before you turn it off.", false);

    public static readonly AppAdvice MissingFile = new(Verdict.TurnOff, Impact.Low, "Missing program",
        "The program file is not on your PC any more, so this entry does nothing. Turning it off is safe.", true);

    private AppCatalog(int version, Dictionary<string, KindInfo> kinds, List<Entry> apps)
    {
        Version = version;
        _kinds = kinds;
        _apps = apps;
    }

    /// <summary>Reads data/apps.json. Throws <see cref="InvalidDataException"/> when the file is damaged.</summary>
    public static AppCatalog FromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var kinds = new Dictionary<string, KindInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var kind in root.GetProperty("kinds").EnumerateObject())
            {
                var k = kind.Value;
                kinds[kind.Name] = new KindInfo(
                    k.GetProperty("label").GetString() ?? kind.Name,
                    ParseVerdict(k.GetProperty("advice").GetString()),
                    ParseImpact(k.GetProperty("impact").GetString()),
                    k.GetProperty("why").GetString() ?? "");
            }

            var apps = new List<Entry>();
            foreach (var app in root.GetProperty("apps").EnumerateArray())
            {
                var kind = app.GetProperty("kind").GetString() ?? "";
                if (!kinds.ContainsKey(kind)) throw new InvalidDataException($"Unknown kind \"{kind}\".");
                apps.Add(new Entry(
                    app.GetProperty("name").GetString() ?? "",
                    kind,
                    Strings(app, "files"),
                    Strings(app, "names")));
            }

            var version = root.TryGetProperty("version", out var v) && v.TryGetInt32(out var n) ? n : 0;
            return new AppCatalog(version, kinds, apps);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidDataException("The app list is damaged.", ex);
        }
    }

    private static string[] Strings(JsonElement app, string name) =>
        app.TryGetProperty(name, out var list)
            ? list.EnumerateArray().Select(e => (e.GetString() ?? "").ToLowerInvariant()).Where(s => s.Length > 0).ToArray()
            : Array.Empty<string>();

    private static Verdict ParseVerdict(string? text) => text switch
    {
        "off" => Verdict.TurnOff,
        "keep" => Verdict.Keep,
        "yours" => Verdict.YourCall,
        _ => throw new InvalidDataException($"Unknown advice \"{text}\"."),
    };

    private static Impact ParseImpact(string? text) => text switch
    {
        "high" => Impact.High,
        "medium" => Impact.Medium,
        "low" => Impact.Low,
        _ => throw new InvalidDataException($"Unknown impact \"{text}\"."),
    };

    /// <summary>The app name from the list, or null when the app is not on it.</summary>
    public string? KnownName(StartupItem item) => Find(item)?.Name;

    /// <summary>The advice for one startup entry.</summary>
    public AppAdvice Rate(StartupItem item)
    {
        if (!item.FileExists) return MissingFile;
        if (Find(item) is not { } entry) return Unknown;
        var kind = _kinds[entry.Kind];
        return new AppAdvice(kind.Verdict, kind.Impact, kind.Label, kind.Why, true);
    }

    private Entry? Find(StartupItem item)
    {
        var file = item.FileName.ToLowerInvariant();
        var key = item.Key.ToLowerInvariant();
        var command = item.Command.ToLowerInvariant();

        // An exact program file name is the best match.
        if (file.Length > 0 && _apps.FirstOrDefault(a => a.Files.Contains(file)) is { } byFile) return byFile;

        // Some apps start through a helper (Discord and Teams start "Update.exe --processStart ..."): then the entry
        // name or the command tells which app it is.
        return _apps.FirstOrDefault(a =>
            a.Names.Any(n => key.Contains(n) || command.Contains(n)) ||
            a.Files.Any(f => ContainsFileName(command, f)));
    }

    /// <summary>"f" as a whole file name in the command: "itch.exe" must not match "twitch.exe".</summary>
    private static bool ContainsFileName(string command, string file)
    {
        for (var at = command.IndexOf(file, StringComparison.Ordinal); at >= 0; at = command.IndexOf(file, at + 1, StringComparison.Ordinal))
        {
            if (at == 0 || command[at - 1] is '\\' or '/' or ' ' or '"' or '\'') return true;
        }
        return false;
    }
}
