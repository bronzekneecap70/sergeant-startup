using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Xml.Linq;
using SergeantStartup.Core.Boot;

namespace SergeantStartup.App.Services;

/// <summary>
/// Boot Timer: reads how long Windows took to start, as Windows itself measured it (the Diagnostics-Performance log,
/// event 100: "Windows has started up"). It only reads that log. Windows locks it on some PCs; then Admin Mode can
/// read it. Every start time that was read is kept in boot-times.json, so the compare still works later without admin.
/// </summary>
public static class BootTimer
{
    private const string LogName = "Microsoft-Windows-Diagnostics-Performance/Operational";

    public enum ReadResult { Ok, NeedsAdmin, NoLog }

    // 1.1.0 saved the time Windows wrote the event, which can be days after the start. 1.1.1 saves the real start
    // time, in a new file; the old file is not read any more (Admin Mode reads the times again from Windows' log).
    public static BootHistory History { get; } = new(StartupService.Demo ? null : Path.Combine(AppData.Folder, "boot-starts.json"));

    /// <summary>Reads Windows' start times into <see cref="History"/>.</summary>
    public static ReadResult ReadAndSave()
    {
        if (StartupService.Demo)
        {
            History.Merge(DemoBoots());
            return ReadResult.Ok;
        }

        var found = new List<BootRecord>();
        try
        {
            var query = new EventLogQuery(LogName, PathType.LogName, "*[System[(EventID=100)]]") { ReverseDirection = true };
            using var reader = new EventLogReader(query);
            for (var i = 0; i < 40 && reader.ReadEvent() is { } record; i++)
            {
                using (record)
                {
                    if (Parse(record) is { } boot) found.Add(boot);
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            Log.Info("boot", "The start-time log needs admin rights");
            return ReadResult.NeedsAdmin;
        }
        catch (EventLogNotFoundException)
        {
            Log.Info("boot", "No start-time log on this PC");
            return ReadResult.NoLog;
        }
        catch (EventLogException ex)
        {
            Log.Warn("boot", "Could not read the start-time log: " + ex.GetType().Name);
            return ReadResult.NoLog;
        }

        var added = History.Merge(found);
        Log.Info("boot", $"{found.Count} start times read, {added} new");
        return ReadResult.Ok;
    }

    private static BootRecord? Parse(EventRecord record)
    {
        if (record.TimeCreated is not { } time) return null;
        var data = XDocument.Parse(record.ToXml()).Descendants()
            .Where(e => e.Name.LocalName == "Data")
            .ToDictionary(e => (string?)e.Attribute("Name") ?? "", e => e.Value);
        int Get(string name) => data.TryGetValue(name, out var v) && int.TryParse(v, out var n) ? n : 0;
        var total = Get("BootTime");
        if (total <= 0) return null;
        var start = BootRecord.StartTime(data.GetValueOrDefault("BootStartTime")) ?? time.ToUniversalTime();
        return new BootRecord(start, total, Get("MainPathBootTime"), Get("BootPostBootTime"));
    }

    /// <summary>Example start times for screenshots: slower before the example changes, faster after.</summary>
    private static readonly DateTime DemoNow = DateTime.UtcNow; // one fixed "now", so reading again adds no copies

    private static IEnumerable<BootRecord> DemoBoots()
    {
        var now = DemoNow;
        var before = new[] { 58_400, 61_900, 55_200, 63_100, 57_800 };
        var after = new[] { 39_600, 41_200, 38_100 };
        for (var i = 0; i < before.Length; i++)
            yield return new BootRecord(now.AddDays(-2 - i).AddHours(-9), before[i], 21_000 + i * 300, before[i] - 21_000 - i * 300);
        for (var i = 0; i < after.Length; i++)
            yield return new BootRecord(now.AddHours(-20 + i * 6), after[i], 20_500 + i * 200, after[i] - 20_500 - i * 200);
    }
}
