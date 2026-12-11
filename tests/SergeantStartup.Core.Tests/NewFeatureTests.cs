using SergeantStartup.Core.Boot;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.Core.Tests;

public static class BootTimerTests
{
    private static BootRecord Boot(DateTime time, double seconds) => new(time, (int)(seconds * 1000), 20_000, (int)(seconds * 1000) - 20_000);

    public static void CompareUsesStartsOnEachSideOfTheChange()
    {
        var change = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var boots = new[]
        {
            Boot(change.AddDays(-3), 60), Boot(change.AddDays(-2), 50), Boot(change.AddDays(-1), 55),
            Boot(change.AddHours(5), 40), Boot(change.AddHours(10), 42),
        };
        var c = BootReport.Compare(boots, change);
        Assert.Equal(55.0, c.Before, "before median");
        Assert.Equal(41.0, c.After, "after median of two");
        Assert.Equal(14.0, c.Saved, "saved");
        Assert.Equal("You saved 14 s at every start.", BootReport.Summary(c), "summary");
    }

    public static void NoChangeMeansOnlyBefore()
    {
        var now = DateTime.UtcNow;
        var c = BootReport.Compare(new[] { Boot(now.AddDays(-1), 30), Boot(now, 34) }, null);
        Assert.Equal(32.0, c.Before, "usual start");
        Assert.True(c.After is null && c.Saved is null, "no after");
        Assert.Equal("Your PC usually takes 32 s to start.", BootReport.Summary(c), "summary");
        Assert.True(BootReport.Summary(BootReport.Compare(Array.Empty<BootRecord>(), null)).StartsWith("No start time yet"), "empty");
    }

    public static void SecondsReadEasily()
    {
        Assert.Equal("8.4 s", BootReport.Seconds(8.42), "under 10");
        Assert.Equal("48 s", BootReport.Seconds(48.4), "under a minute");
        Assert.Equal("1 min 12 s", BootReport.Seconds(72), "over a minute");
        Assert.Equal("5.0 s", BootReport.Seconds(-5), "no minus sign");
    }

    public static void HistoryKeepsEachStartOnce()
    {
        var file = Path.Combine(Path.GetTempPath(), "sergeant-boot-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var time = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            var history = new BootHistory(file);
            Assert.Equal(2, history.Merge(new[] { Boot(time, 50), Boot(time.AddDays(1), 45) }), "first read");
            Assert.Equal(0, history.Merge(new[] { Boot(time.AddSeconds(1), 50) }), "same start again");
            Assert.Equal(2, new BootHistory(file).All.Count, "saved and loaded");
        }
        finally
        {
            File.Delete(file);
        }
    }
}

public static class StartLaterTests
{
    private static StartupItem Item(string name, string command = "\"C:\\Apps\\app.exe\" /min",
        StartupScope scope = StartupScope.CurrentUser, StartupSource source = StartupSource.Registry) => new()
    {
        Key = name, Name = name, Command = command, FilePath = CommandLine.ProgramPart(command), Scope = scope, Source = source,
    };

    public static void TaskNameIsSafeAndStable()
    {
        var item = Item("My: App <Beta>?");
        var name = StartLater.TaskName(item);
        Assert.True(name.StartsWith(StartLater.TaskPrefix), "prefix");
        Assert.True(name.IndexOfAny("\\/:*?\"<>|".ToCharArray(), StartLater.TaskPrefix.Length) < 0, $"no bad characters: {name}");
        Assert.Equal(name, StartLater.TaskName(item), "same name every time");
        Assert.True(StartLater.TaskName(Item("A")) != StartLater.TaskName(Item("A", scope: StartupScope.AllUsers)), "id code differs");
    }

    public static void DelayAndDescriptionRoundTrip()
    {
        Assert.Equal("PT2M", StartLater.Delay(2), "delay text");
        Assert.Equal(2, StartLater.ParseDelay("PT2M"), "minutes");
        Assert.Equal(2, StartLater.ParseDelay("PT90S"), "seconds rounded");
        Assert.Equal(null, StartLater.ParseDelay("soon"), "bad text");
        var id = Item("Steam").Id;
        Assert.Equal(id, StartLater.ItemIdFrom(StartLater.Description(id)), "entry id");
        Assert.Equal(null, StartLater.ItemIdFrom("Some other task"), "not ours");
    }

    public static void OnlyOwnAppsWithAProgramFile()
    {
        Assert.True(StartLater.CanStartLater(Item("App")), "own Run entry");
        Assert.True(!StartLater.CanStartLater(Item("App", scope: StartupScope.AllUsers)), "all users");
        Assert.True(!StartLater.CanStartLater(Item("App", source: StartupSource.Task)), "task");
        Assert.True(!StartLater.CanStartLater(Item("App", "app.exe")), "no full path");
        Assert.True(!StartLater.CanStartLater(Item("App") with { Enabled = false }), "turned off");
        Assert.True(!StartLater.CanStartLater(Item("App") with { StartLaterMinutes = 1 }), "already later");
        Assert.True(!(Item("App") with { StartLaterMinutes = 2 }).CanSwitch, "no switch while later");
    }

    public static void StartLaterChangeReadsPlainly()
    {
        var change = new ChangeRecord
        {
            Time = DateTime.UtcNow, ItemId = "x", Name = "App", TurnedOn = false, NewValue = "AA==",
            Kind = ChangeRecord.StartLaterKind, DelayMinutes = 2,
        };
        Assert.Equal("Starts 2 min later", change.Action, "action");
        Assert.Equal("starts at sign-in again", change.UndoText, "undo text");
    }
}

public static class FixTests
{
    public static void BootStartTimeComesFromTheEventField()
    {
        Assert.Equal(new DateTime(2026, 12, 3, 1, 20, 33, 123, DateTimeKind.Utc).AddTicks(4567),
            BootRecord.StartTime("2026-12-03T01:20:33.123456700Z"), "nine digits after the second");
        Assert.Equal(new DateTime(2026, 12, 3, 1, 20, 33, DateTimeKind.Utc), BootRecord.StartTime("2026-12-03T01:20:33Z"), "no fraction");
        Assert.Equal(null, BootRecord.StartTime(""), "missing");
        Assert.Equal(null, BootRecord.StartTime("1601-01-01T00:00:00.000000000Z"), "empty FILETIME");
        Assert.Equal(DateTimeKind.Utc, BootRecord.StartTime("2026-12-03T01:20:33Z")!.Value.Kind, "UTC");
    }

    public static void TimesUseTheClockFormatOfThePc()
    {
        var us = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        var now = new DateTime(2026, 12, 3, 20, 0, 0, DateTimeKind.Local);
        // Newer ICU writes a narrow space before AM/PM; both look the same on screen.
        string When(DateTime t) => TimeText.When(t, now, us).Replace('\u202F', ' ').Replace('\u00A0', ' ');
        Assert.Equal("Today, 2:29 PM", When(new DateTime(2026, 12, 3, 14, 29, 0, DateTimeKind.Local)), "today");
        Assert.Equal("Yesterday, 8:05 AM", When(new DateTime(2026, 12, 2, 8, 5, 0, DateTimeKind.Local)), "yesterday");
        Assert.Equal("Nov 30, 1:29 PM", When(new DateTime(2026, 11, 30, 13, 29, 0, DateTimeKind.Local)), "this year");
        Assert.Equal("Dec 30, 2025, 1:29 PM", When(new DateTime(2025, 12, 30, 13, 29, 0, DateTimeKind.Local)), "last year");
    }

    public static void WhatsNewShowsOnceAfterAnUpdate()
    {
        Assert.True(WhatsNew.For("1.1.1").Count > 0 && WhatsNew.For("1.1.2").Count > 0, "lines for 1.1.1 and 1.1.2");
        Assert.True(WhatsNew.For("1.1.1-beta").Count > 0, "beta ending ignored");
        Assert.True(WhatsNew.ShouldShow("1.1.0", "1.1.1", usedBefore: true), "after an update");
        Assert.True(WhatsNew.ShouldShow(null, "1.1.1", usedBefore: true), "update from a version without the setting");
        Assert.True(!WhatsNew.ShouldShow(null, "1.1.1", usedBefore: false), "not for a new user");
        Assert.True(!WhatsNew.ShouldShow("1.1.1", "1.1.1", usedBefore: true), "only once");
    }
}

public static class StartListTests
{
    private static readonly System.Globalization.CultureInfo Us = System.Globalization.CultureInfo.GetCultureInfo("en-US");

    private static BootRecord Timed(DateTime time, double seconds) => new(time, (int)(seconds * 1000), 20_000, (int)(seconds * 1000) - 20_000);

    public static void BootTypesFromTheSystemLog()
    {
        Assert.Equal(StartKind.Full, WindowsStart.KindFromBootType(0), "0 = full start");
        Assert.Equal(StartKind.FastStartup, WindowsStart.KindFromBootType(1), "1 = Fast Startup");
        Assert.Equal(null, WindowsStart.KindFromBootType(2), "2 = no start");
    }

    // Seen on a real PC: Windows last timed a start in 2025, but the PC started many times after that. The list must show
    // the real newest starts (from the System log), not only the old timed ones.
    public static void NewestStartsShowEvenWhenWindowsDidNotTimeThem()
    {
        var old = new DateTime(2025, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        var timed = new[] { Timed(old, 50), Timed(old.AddDays(-8), 45) };
        var starts = new[]
        {
            new WindowsStart(new DateTime(2026, 12, 8, 3, 0, 0, DateTimeKind.Utc), StartKind.Full),
            new WindowsStart(new DateTime(2026, 12, 8, 1, 0, 0, DateTimeKind.Utc), StartKind.FastStartup),
            new WindowsStart(new DateTime(2026, 12, 4, 20, 0, 0, DateTimeKind.Utc), StartKind.Full),
            new WindowsStart(old.AddSeconds(-40), StartKind.Full),
        };
        var rows = StartList.Rows(starts, timed);
        Assert.Equal(5, rows.Count, "4 starts + 1 older timed start");
        Assert.Equal(2026, rows[0].Time.Year, "newest row is the newest start");
        Assert.Equal(null, rows[0].Timed, "not timed");
        Assert.Equal(StartKind.FastStartup, rows[1].Kind, "Fast Startup row");
        Assert.True(rows[3].Timed is { TotalMs: 50_000 }, "the 2025 start keeps its time");
        Assert.True(rows[4].Timed is { TotalMs: 45_000 }, "older timed start still shows");
        Assert.True(rows.Select(r => r.Time).SequenceEqual(rows.Select(r => r.Time).OrderByDescending(t => t)), "newest first");

        var now = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Local);
        Assert.Equal("Windows did not time your last starts. It last timed one on Jun 10, 2025.",
            StartList.MissingNote(starts, timed, now, Us), "note");
    }

    public static void NoNoteWhenTheNewestFullStartIsTimed()
    {
        var start = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var starts = new[] { new WindowsStart(start, StartKind.Full), new WindowsStart(start.AddHours(5), StartKind.FastStartup) };
        Assert.Equal(null, StartList.MissingNote(starts, new[] { Timed(start.AddSeconds(30), 40) }), "Fast Startup is not counted");
        Assert.Equal(null, StartList.MissingNote(Array.Empty<WindowsStart>(), new[] { Timed(start, 40) }), "no System log");
        Assert.Equal("Windows did not time any of your starts yet.", StartList.MissingNote(starts, Array.Empty<BootRecord>()), "none timed");
        var rows = StartList.Rows(starts, new[] { Timed(start.AddSeconds(30), 40) });
        Assert.Equal(2, rows.Count, "timed start joined with its System log start");
        Assert.True(rows[1].Timed is not null && rows[0].Timed is null, "only the full start has a time");
    }

    public static void DayText()
    {
        var now = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Local);
        Assert.Equal("today", TimeText.Day(new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Local), now, Us), "today");
        Assert.Equal("yesterday", TimeText.Day(new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Local), now, Us), "yesterday");
        Assert.Equal("on Dec 4", TimeText.Day(new DateTime(2026, 12, 4, 8, 0, 0, DateTimeKind.Local), now, Us), "this year");
    }
}
