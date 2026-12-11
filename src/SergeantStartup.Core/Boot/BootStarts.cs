namespace SergeantStartup.Core.Boot;

/// <summary>How Windows started.</summary>
public enum StartKind
{
    /// <summary>A full start (Restart, or power on with Fast Startup off). Windows can time these.</summary>
    Full,

    /// <summary>Shut down, then power on with Fast Startup. Windows does not time these.</summary>
    FastStartup,
}

/// <summary>
/// One start of Windows from the System log (Kernel-Boot event 27, "The boot type was ..."). Every user can read that
/// log, and it has every start, also the ones Windows did not time. The time is UTC.
/// </summary>
public sealed record WindowsStart(DateTime Time, StartKind Kind)
{
    /// <summary>Kernel-Boot event 27 boot type: 0 = full start, 1 = Fast Startup. Other types are no start (null).</summary>
    public static StartKind? KindFromBootType(long bootType) => bootType switch
    {
        0 => StartKind.Full,
        1 => StartKind.FastStartup,
        _ => null,
    };
}

/// <summary>One line of the "Last Starts" list: when the PC started, and the time Windows measured, if any.</summary>
public sealed record StartRow(DateTime Time, StartKind Kind, BootRecord? Timed);

public static class StartList
{
    /// <summary>A timed start and a start from the System log within this much are the same start.</summary>
    public static readonly TimeSpan Match = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Joins the starts from the System log with the times Windows measured. Newest first, at most
    /// <paramref name="take"/>. A timed start that is older than the System log still shows (as a full start).
    /// </summary>
    public static IReadOnlyList<StartRow> Rows(IEnumerable<WindowsStart> starts, IEnumerable<BootRecord> timed, int take = 10)
    {
        var timedLeft = timed.OrderByDescending(b => b.Time).ToList();
        var rows = new List<StartRow>();
        foreach (var start in starts.OrderByDescending(s => s.Time))
        {
            BootRecord? match = null;
            if (start.Kind == StartKind.Full)
            {
                match = timedLeft
                    .Where(b => (b.Time - start.Time).Duration() <= Match)
                    .OrderBy(b => (b.Time - start.Time).Duration())
                    .FirstOrDefault();
                if (match is not null) timedLeft.Remove(match);
            }
            rows.Add(new StartRow(start.Time, start.Kind, match));
        }
        rows.AddRange(timedLeft.Select(b => new StartRow(b.Time, StartKind.Full, b)));
        return rows.OrderByDescending(r => r.Time).Take(take).ToList();
    }

    /// <summary>
    /// A short line when Windows did not time the newest full start, for example
    /// "Windows did not time your last starts. It last timed one on Aug 9, 2025." Null when all is in order.
    /// </summary>
    public static string? MissingNote(IEnumerable<WindowsStart> starts, IEnumerable<BootRecord> timed,
        DateTime? now = null, System.Globalization.CultureInfo? culture = null)
    {
        var newestFull = starts.Where(s => s.Kind == StartKind.Full).Select(s => (DateTime?)s.Time).Max();
        if (newestFull is null) return null;
        var newestTimed = timed.Select(b => (DateTime?)b.Time).Max();
        if (newestTimed is { } t && t >= newestFull.Value - Match) return null;
        return newestTimed is { } last
            ? $"Windows did not time your last starts. It last timed one {TimeText.Day(last, now, culture)}."
            : "Windows did not time any of your starts yet.";
    }
}
