using SergeantStartup.Core.Advice;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.Core.Tests;

public static class AdviceTests
{
    private static AppCatalog Catalog() =>
        AppCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "apps.json")));

    private static StartupItem Item(string key, string command, bool exists = true) => new()
    {
        Key = key,
        Name = key,
        Source = StartupSource.Registry,
        Scope = StartupScope.CurrentUser,
        Command = command,
        FilePath = CommandLine.ProgramPart(command),
        FileExists = exists,
    };

    public static void AppListLoads()
    {
        var catalog = Catalog();
        Assert.True(catalog.Count >= 40, "at least 40 apps");
        Assert.True(catalog.Version >= 1, "version");
    }

    public static void GameLauncherIsTurnOffHigh()
    {
        var advice = Catalog().Rate(Item("Steam", "\"C:\\Program Files (x86)\\Steam\\steam.exe\" -silent"));
        Assert.Equal(Verdict.TurnOff, advice.Verdict, "verdict");
        Assert.Equal(Impact.High, advice.Impact, "impact");
    }

    public static void HelperStartedAppIsFoundByCommand()
    {
        var advice = Catalog().Rate(Item("Discord", "C:\\Users\\x\\AppData\\Local\\Discord\\Update.exe --processStart Discord.exe"));
        Assert.Equal("Chat app", advice.Kind, "Discord through Update.exe");
    }

    public static void SoundDriverIsKeep()
    {
        var advice = Catalog().Rate(Item("RtkAudUService", "\"C:\\Windows\\System32\\RtkAudUService64.exe\" -background"));
        Assert.Equal(Verdict.Keep, advice.Verdict, "verdict");
    }

    public static void UnknownAppIsYourCall()
    {
        var advice = Catalog().Rate(Item("Something", "C:\\Tools\\something.exe"));
        Assert.Equal(Verdict.YourCall, advice.Verdict, "verdict");
        Assert.Equal(Impact.Unknown, advice.Impact, "impact");
        Assert.True(!advice.Known, "not known");
    }

    public static void MissingProgramIsSafeToTurnOff()
    {
        var advice = Catalog().Rate(Item("Old", "C:\\Gone\\old.exe", exists: false));
        Assert.Equal(Verdict.TurnOff, advice.Verdict, "verdict");
    }

    public static void SortAndSummary()
    {
        var catalog = Catalog();
        var items = new[]
        {
            Item("Realtek", "C:\\a\\rtkauduservice64.exe"),
            Item("Steam", "C:\\a\\steam.exe"),
            Item("OneDrive", "C:\\a\\onedrive.exe"),
            Item("Spotify", "C:\\a\\spotify.exe") with { Enabled = false },
        }.Select(i => new RatedItem(i, catalog.Rate(i))).ToList();

        var sorted = Order.Sort(items);
        Assert.Equal("Steam", sorted[0].Item.Key, "turn off first");
        Assert.Equal("OneDrive", sorted[1].Item.Key, "your call second");
        Assert.Equal("Realtek", sorted[2].Item.Key, "keep third");
        Assert.Equal("Spotify", sorted[3].Item.Key, "off entries last");
        Assert.Equal("3 apps start with Windows. I suggest turning off 1.", Order.Summary(items), "summary");
        Assert.Equal("3 apps start with Windows. I suggest turning off 1. New since your last visit: 2.", Order.Summary(items, 2), "summary with new");
    }

    public static void AllUsersEntriesAreNotSuggested()
    {
        var catalog = Catalog();
        var item = Item("Steam", "C:\\a\\steam.exe") with { Scope = StartupScope.AllUsers };
        Assert.True(!new RatedItem(item, catalog.Rate(item)).IsSuggested, "needs admin, so not suggested");
    }
}

public static class AppListTests
{
    public static void EveryProgramFileIsOnOneAppOnlyAndCannotMatchAnother()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "apps.json"));
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var apps = doc.RootElement.GetProperty("apps").EnumerateArray()
            .SelectMany(a => a.TryGetProperty("files", out var list)
                ? list.EnumerateArray().Select(f => (App: a.GetProperty("name").GetString()!, File: f.GetString()!))
                : Enumerable.Empty<(string App, string File)>())
            .ToList();
        var files = apps.Select(a => a.File).ToList();

        Assert.True(files.Count >= 100, $"at least 100 program files ({files.Count})");
        foreach (var file in files)
        {
            Assert.True(file.EndsWith(".exe") && file == file.ToLowerInvariant(), $"lower-case .exe name: {file}");
            Assert.Equal(1, files.Count(f => f == file), $"only once: {file}");
            // A command is also matched by "contains", so one name inside another would rate the wrong app.
            var app = apps.First(a => a.File == file).App;
            var inside = apps.Where(a => a.App != app).Select(a => a.File)
                .FirstOrDefault(other => other.EndsWith(file) && other[other.Length - file.Length - 1] is not ' ' and not '\\');
            Assert.True(inside is null, $"{file} is part of {inside}");
        }
    }
}

public static class MatchTests
{
    public static void FileNamesMatchOnlyAsWholeNames()
    {
        var catalog = AppCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "apps.json")));
        StartupItem Item(string command) => new()
        {
            Key = "x", Name = "x", Source = StartupSource.Registry, Scope = StartupScope.CurrentUser,
            Command = command, FilePath = null,
        };
        Assert.True(catalog.KnownName(Item("\"C:\\Apps\\Twitch\\Twitch.exe\" --tray")) != "itch", "twitch.exe is not itch.exe");
        Assert.Equal("itch", catalog.KnownName(Item("\"C:\\Games\\itch\\itch.exe\"")), "itch.exe itself");
    }
}
