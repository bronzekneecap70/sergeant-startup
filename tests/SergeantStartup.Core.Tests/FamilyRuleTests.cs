using SergeantStartup.Core.Support;

namespace SergeantStartup.Core.Tests;

public static class FamilyRuleTests
{
    public static void TabsAndCommandsUseTitleCase()
    {
        foreach (var text in Pages.Tabs.Concat(Pages.Commands))
            Assert.True(TitleCase.IsTitleCase(text), $"\"{text}\" should be \"{TitleCase.Apply(text)}\"");
    }

    public static void TitleCaseKeepsSmallWordsSmall()
    {
        Assert.Equal("Turn Off a Slow App", TitleCase.Apply("turn off a slow app"), "small words");
        Assert.Equal("Report a Bug", TitleCase.Apply("report a bug"), "article");
        Assert.Equal("The Way of the Boot", TitleCase.Apply("the way of the boot"), "first word");
    }

    public static void MascotSizeFollowsFamilyRule()
    {
        // Sprite 62 pixels high: whole scales between 180 and 300 units are 3 (186) and 4 (248).
        Assert.Equal(3, MascotSize.Scale(600, 62), "small window");
        Assert.Equal(3, MascotSize.Scale(800, 62), "normal window: 200 -> 3");
        Assert.Equal(4, MascotSize.Scale(1040, 62), "full screen: 260 -> 4");
        Assert.Equal(4, MascotSize.Scale(1900, 62), "tall: capped at 300 -> 4");
    }

    public static void SayingsAreFirstPersonAndClean()
    {
        var all = Sayings.Idle
            .Concat(Holidays.All.SelectMany(h => Sayings.ForHoliday(h)))
            .ToList();
        Assert.True(Sayings.Idle.Length >= 25, "at least 25 idle sayings");
        foreach (var line in all)
        {
            Assert.True(!line.Contains("Sergeant says", StringComparison.OrdinalIgnoreCase) &&
                        !line.Contains("Sgt. Bootstrap", StringComparison.OrdinalIgnoreCase), $"first person: {line}");
            foreach (var word in new[] { "damn", "hell", "shit", "ass ", "crap" })
                Assert.True(!line.Contains(word, StringComparison.OrdinalIgnoreCase), $"clean: {line}");
        }
        foreach (var holiday in Holidays.All)
            Assert.Equal(4, Sayings.ForHoliday(holiday).Count, $"{holiday} sayings");
    }

    public static void ErrorCodesAreStable()
    {
        Assert.Equal(ErrorCode.From("IOException", "Save"), ErrorCode.From("IOException", "Save"), "same input");
        Assert.True(ErrorCode.From("IOException", "Save").StartsWith("SG-"), "prefix");
    }

    public static void ReportHoldsOnlyWhatTheUserSees()
    {
        var report = new Report(true, "", "The list is empty.\nSecond line.", "0.1.0", "Windows 11", "Startup Apps")
        {
            LogTail = "line 1\nline 2",
        };
        var text = report.ToText();
        Assert.True(text.Contains("Version: 0.1.0") && text.Contains("Last log lines:"), "content");
        Assert.Equal("The list is empty.", report.ShortTitle, "title from first line");
        var idea = report with { IsBug = false };
        Assert.True(!idea.ToText().Contains("Last log lines:"), "no log in a feature request");
    }
}

public static class HolidayTests
{
    public static void WindowsAndTies()
    {
        Assert.Equal(Holiday.Christmas, Holidays.Active(new DateOnly(2026, 12, 20)), "Christmas week");
        Assert.Equal(Holiday.Christmas, Holidays.Active(new DateOnly(2026, 12, 26)), "day after");
        Assert.Equal(Holiday.NewYear, Holidays.Active(new DateOnly(2026, 12, 29)), "nearer New Year");
        Assert.Equal(Holiday.None, Holidays.Active(new DateOnly(2026, 8, 1)), "no holiday");
        Assert.Equal(new DateOnly(2027, 3, 28), Holidays.EasterSunday(2027), "Easter 2027");
        Assert.Equal(new DateOnly(2026, 11, 26), Holidays.FourthThursdayOfNovember(2026), "Thanksgiving 2026");
    }

    public static void PreviewNames()
    {
        Assert.Equal(Holiday.StPatrick, Holidays.Parse("st-patricks"), "st patrick");
        Assert.Equal(Holiday.July4, Holidays.Parse("4th-of-july"), "july 4");
        Assert.Equal(Holiday.Halloween, Holidays.Parse("Halloween"), "case");
        Assert.Equal(null, Holidays.Parse("birthday"), "unknown");
    }
}

public static class VersionTests
{
    public static void NewerVersionsAreFound()
    {
        Assert.True(Versions.IsNewer("v1.0.0", "0.1.0-beta"), "1.0.0 after the beta");
        Assert.True(Versions.IsNewer("1.0.0", "1.0.0-beta"), "release after its own beta");
        Assert.True(Versions.IsNewer("v1.0.10", "1.0.9"), "numbers, not text");
        Assert.True(!Versions.IsNewer("v1.0.0", "1.0.0"), "same version");
        Assert.True(!Versions.IsNewer("0.9.0", "1.0.0"), "older");
        Assert.True(!Versions.IsNewer("1.0.0-beta", "1.0.0"), "beta before release");
    }
}
