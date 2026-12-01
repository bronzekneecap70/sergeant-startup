using SergeantStartup.Core.Startup;

namespace SergeantStartup.Core.Tests;

public static class StartupTests
{
    public static void ProgramPartReadsQuotedPaths()
    {
        Assert.Equal(@"C:\Program Files\App\app.exe", CommandLine.ProgramPart("\"C:\\Program Files\\App\\app.exe\" -silent"), "quoted");
        Assert.Equal("-silent", CommandLine.Arguments("\"C:\\Program Files\\App\\app.exe\" -silent"), "quoted arguments");
    }

    public static void ProgramPartReadsUnquotedPathsWithSpaces()
    {
        Assert.Equal(@"C:\Program Files\App\app.exe", CommandLine.ProgramPart(@"C:\Program Files\App\app.exe /min"), "unquoted");
        Assert.Equal("/min", CommandLine.Arguments(@"C:\Program Files\App\app.exe /min"), "unquoted arguments");
        Assert.Equal(@"C:\Windows\system32\rundll32.exe", CommandLine.ProgramPart(@"C:\Windows\system32\rundll32.exe shell32.dll,Control"), "rundll");
    }

    public static void ProgramPartHandlesEmptyAndPlainCommands()
    {
        Assert.Equal(null, CommandLine.ProgramPart("  "), "empty");
        Assert.Equal("app", CommandLine.ProgramPart("app --start"), "plain");
        Assert.Equal("", CommandLine.Arguments(@"C:\a\b.exe"), "no arguments");
    }

    public static void ApprovedValueMatchesTaskManager()
    {
        Assert.True(ApprovedState.IsEnabled(null), "no value is on");
        Assert.True(ApprovedState.IsEnabled(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), "02 is on");
        Assert.True(ApprovedState.IsEnabled(new byte[] { 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), "06 is on");
        Assert.True(!ApprovedState.IsEnabled(new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), "03 is off");
        Assert.True(!ApprovedState.IsEnabled(new byte[] { 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), "07 is off");

        var when = new DateTime(2026, 12, 1, 5, 0, 0, DateTimeKind.Utc);
        var off = ApprovedState.Off(when);
        Assert.Equal(12, off.Length, "length");
        Assert.True(!ApprovedState.IsEnabled(off), "Off() is off");
        Assert.Equal(when, ApprovedState.OffSince(off), "time");
        Assert.True(ApprovedState.IsEnabled(ApprovedState.On()), "On() is on");
        Assert.Equal(null, ApprovedState.OffSince(ApprovedState.On()), "no time when on");
    }

    public static void HistoryKeepsOldValueForUndo()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sgt-tests-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(folder, "changes.json");
        try
        {
            var history = new ChangeHistory(file);
            var change = new ChangeRecord
            {
                Time = new DateTime(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc),
                ItemId = "CurrentUser/Registry/Steam",
                Name = "Steam",
                TurnedOn = false,
                OldValue = null,
                NewValue = Convert.ToBase64String(ApprovedState.Off(DateTime.UtcNow)),
            };
            history.Add(change);

            var again = new ChangeHistory(file);
            Assert.Equal(1, again.All.Count, "saved");
            Assert.Equal("Turned off", again.All[0].Action, "action");
            Assert.Equal(null, again.All[0].OldValue, "old value kept");
            Assert.True(again.LastOpen("CurrentUser/Registry/Steam") is not null, "open change");
            again.MarkUndone(again.All[0]);
            Assert.True(new ChangeHistory(file).LastOpen("CurrentUser/Registry/Steam") is null, "undone saved");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    public static void OnlyOwnEntriesCanChange()
    {
        var mine = new StartupItem { Key = "a", Name = "A", Source = StartupSource.Registry, Scope = StartupScope.CurrentUser };
        var all = mine with { Scope = StartupScope.AllUsers };
        Assert.True(mine.CanChange, "own entry");
        Assert.True(!all.CanChange, "all users entry needs admin");
        Assert.True(mine.Id != all.Id, "ids differ");
        var task = mine with { Key = "\\MyTask", Source = StartupSource.Task };
        Assert.True(task.CanChange, "own scheduled task can be tried without admin");
        Assert.True(!(task with { Scope = StartupScope.AllUsers }).CanChange, "all users task needs Admin Mode");
        Assert.True((all with { AdminMode = true }).CanChange, "Admin Mode unlocks all users entries");
    }

    public static void TaskSwitchKeepsTheOldState()
    {
        Assert.True(TaskSwitch.IsOn(TaskSwitch.Value(true)), "on");
        Assert.True(!TaskSwitch.IsOn(TaskSwitch.Value(false)), "off");
        Assert.Equal("AQ==", TaskSwitch.Value(true), "one byte");
    }
}

public static class SeenListTests
{
    private static StartupItem Item(string key) =>
        new() { Key = key, Name = key, Source = StartupSource.Registry, Scope = StartupScope.CurrentUser };

    public static void FirstRunShowsNothingNewThenNewEntriesShow()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sgt-seen-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(folder, "seen.json");
        try
        {
            var first = new SeenList(file);
            Assert.Equal(0, first.NewOnes(new[] { Item("A"), Item("B") }).Count, "first run");
            first.Remember(new[] { Item("A"), Item("B") });

            var second = new SeenList(file);
            var news = second.NewOnes(new[] { Item("A"), Item("B"), Item("C") });
            Assert.Equal(1, news.Count, "one new");
            Assert.True(news.Contains(Item("C").Id), "C is new");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }
}
