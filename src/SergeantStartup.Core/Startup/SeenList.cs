using System.Text.Json;

namespace SergeantStartup.Core.Startup;

/// <summary>
/// The startup entries the user has already seen (seen.json in the program's own folder, this PC only).
/// An entry that is not on the list gets a "New" tag, so an app that added itself to the start since the last visit
/// stands out. On the very first start every entry counts as seen: nothing is "new" then.
/// </summary>
public sealed class SeenList
{
    private readonly string _file;
    private readonly HashSet<string> _seen;
    private readonly bool _firstRun;

    public SeenList(string file)
    {
        _file = file;
        (_seen, _firstRun) = Load(file);
    }

    /// <summary>The ids of entries that are new since the last visit.</summary>
    public IReadOnlySet<string> NewOnes(IEnumerable<StartupItem> items) =>
        _firstRun ? new HashSet<string>() : items.Select(i => i.Id).Where(id => !_seen.Contains(id)).ToHashSet();

    /// <summary>Remembers these entries as seen (the "New" tags show until the program closes).</summary>
    public void Remember(IEnumerable<StartupItem> items)
    {
        var changed = false;
        foreach (var item in items) changed |= _seen.Add(item.Id);
        if (!changed && !_firstRun) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_seen.OrderBy(s => s, StringComparer.Ordinal)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static (HashSet<string>, bool) Load(string file)
    {
        try
        {
            if (!File.Exists(file)) return (new HashSet<string>(), true);
            var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(file)) ?? new List<string>();
            return (new HashSet<string>(list), false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return (new HashSet<string>(), true);
        }
    }
}
