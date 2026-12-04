using System.Text.Json;

namespace SergeantStartup.Core.Boot;

/// <summary>
/// One start of Windows as Windows itself measured it (Diagnostics-Performance log, event 100).
/// <see cref="MainMs"/> is the time until the desktop shows; <see cref="PostMs"/> is the time after that until the PC
/// is ready to use, which is where startup apps slow things down.
/// </summary>
public sealed record BootRecord(DateTime Time, int TotalMs, int MainMs, int PostMs)
{
    public double TotalSeconds => TotalMs / 1000.0;

    /// <summary>
    /// When the start began (UTC). Windows often writes event 100 long after the start (sometimes days later), so the
    /// event's own time is wrong for this; the event's "BootStartTime" field holds the real start time.
    /// Returns null when the field is missing or cannot be read.
    /// </summary>
    public static DateTime? StartTime(string? bootStartTime)
    {
        if (string.IsNullOrWhiteSpace(bootStartTime)) return null;
        var text = bootStartTime.Trim();
        // Windows writes up to 9 digits after the second ("…33.123456700Z"); .NET reads at most 7.
        var dot = text.IndexOf('.');
        if (dot > 0)
        {
            var end = dot + 1;
            while (end < text.Length && char.IsDigit(text[end])) end++;
            if (end - dot - 1 > 7) text = text[..(dot + 8)] + text[end..];
        }
        return DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var start) && start.Year > 2000
            ? start.UtcDateTime
            : null;
    }
}

/// <summary>
/// The start times read so far (boot-times.json in the program's own folder, this PC only). Windows keeps only a
/// short history, so the program keeps its own copy for the before-and-after compare. Nothing in it is sent anywhere.
/// </summary>
public sealed class BootHistory
{
    public const int Keep = 60;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string? _file;
    private readonly List<BootRecord> _boots;

    public BootHistory(string? file)
    {
        _file = file;
        _boots = file is null ? new() : Load(file);
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<BootRecord> All => _boots.OrderByDescending(b => b.Time).ToList();

    /// <summary>Adds the starts that are not in the list yet. Returns how many were new.</summary>
    public int Merge(IEnumerable<BootRecord> boots)
    {
        var added = 0;
        foreach (var boot in boots)
        {
            if (boot.TotalMs <= 0) continue;
            if (_boots.Any(b => Math.Abs((b.Time - boot.Time).TotalSeconds) < 5)) continue;
            _boots.Add(boot);
            added++;
        }
        if (added == 0) return 0;
        var newest = _boots.OrderByDescending(b => b.Time).Take(Keep).ToList();
        _boots.Clear();
        _boots.AddRange(newest);
        Save();
        return added;
    }

    private void Save()
    {
        if (_file is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_boots, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static List<BootRecord> Load(string file)
    {
        try
        {
            return File.Exists(file)
                ? JsonSerializer.Deserialize<List<BootRecord>>(File.ReadAllText(file), Options) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }
}

/// <summary>Before and after the user's last change: the usual (middle) start time of up to 5 starts on each side.</summary>
public sealed record BootComparison(double? Before, int BeforeCount, double? After, int AfterCount, DateTime? ChangeTime)
{
    /// <summary>Seconds saved (a negative number means the start got slower).</summary>
    public double? Saved => Before is { } b && After is { } a ? b - a : null;
}

public static class BootReport
{
    public const int Sample = 5;

    /// <summary>
    /// Compares the starts before <paramref name="lastChange"/> with the starts after it. With no change yet, all
    /// starts count as "before". The middle value (median) is used, so one slow start after an update does not count much.
    /// </summary>
    public static BootComparison Compare(IEnumerable<BootRecord> boots, DateTime? lastChange)
    {
        var newestFirst = boots.OrderByDescending(b => b.Time).ToList();
        var before = newestFirst.Where(b => lastChange is null || b.Time < lastChange).Take(Sample).ToList();
        var after = lastChange is null ? new List<BootRecord>() : newestFirst.Where(b => b.Time > lastChange).Take(Sample).ToList();
        return new BootComparison(Median(before), before.Count, Median(after), after.Count, lastChange);
    }

    public static double? Median(IReadOnlyCollection<BootRecord> boots)
    {
        if (boots.Count == 0) return null;
        var sorted = boots.Select(b => b.TotalSeconds).OrderBy(s => s).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    /// <summary>"8.4 s" under 10 seconds, "48 s" or "1 min 12 s" above.</summary>
    public static string Seconds(double seconds)
    {
        seconds = Math.Abs(seconds);
        if (seconds < 10) return $"{seconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} s";
        var whole = (int)Math.Round(seconds);
        return whole < 60 ? $"{whole} s" : $"{whole / 60} min {whole % 60} s";
    }

    /// <summary>One short line for the top of the Boot Timer page.</summary>
    public static string Summary(BootComparison c)
    {
        if (c.Before is null && c.After is null) return "No start time yet. Restart the PC, then open this page again.";
        if (c.ChangeTime is null) return $"Your PC usually takes {Seconds(c.Before!.Value)} to start.";
        if (c.After is null) return "Restart the PC to see the start time after your changes.";
        if (c.Before is null) return $"Your PC now takes {Seconds(c.After.Value)} to start.";
        var saved = c.Saved!.Value;
        if (Math.Abs(saved) < 1) return "About the same start time as before your changes.";
        return saved > 0
            ? $"You saved {Seconds(saved)} at every start."
            : $"The start is {Seconds(saved)} slower than before your changes.";
    }
}
