namespace SergeantStartup.Core;

/// <summary>
/// The "What's New" pop-up (family rule 24): after an update, the program shows once what changed in the new version.
/// Plain words, a few short lines per version. The full list stays in CHANGELOG.md.
/// </summary>
public static class WhatsNew
{
    private static readonly (string Version, string[] Lines)[] Versions =
    {
        ("1.1.4", new[]
        {
            "Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).",
        }),
        ("1.1.3", new[]
        {
            "Boot Timer shows your real last starts with the right dates. Before, it showed only the starts Windows timed, and on some PCs Windows stopped timing starts long ago, so the list showed old dates.",
            "Starts that Windows did not time say \"Not timed\". Starts after Shut down (Fast Startup) say so too. Use Restart to get a new time.",
        }),
        ("1.1.2", new[]
        {
            "Start Later: apps now start at normal speed. Before, Windows started them at a lower priority, so they could run slower. Apps you already set to Start Later are fixed by themselves.",
            "After an update, opening Sergeant Startup again shows the window that is already open, not a second copy.",
        }),
        ("1.1.1", new[]
        {
            "Boot Timer shows the right date and time for each start. Windows often writes a start in its log much later, and 1.1.0 showed that later time. Now Sergeant Startup reads the real start time.",
            "Dates and times use your PC's own clock format (for example 2:29 PM).",
            "This pop-up shows what is new after each update. Gear menu > What's New shows it again.",
            "Boot Timer starts a new list. If Windows locks its log on your PC, click Restart in Admin Mode on the Boot Timer page once.",
        }),
        ("1.1.0", new[]
        {
            "Boot Timer: how long your PC takes to start, before and after your last change.",
            "Sneak Alert (gear menu): a notice when an app adds itself to the start of Windows.",
            "Start Later: an app you need can start 1 or 2 minutes after sign-in.",
            "Cancel in a pop-up now always cancels.",
        }),
    };

    /// <summary>The lines for one version ("1.1.1", a "-beta" ending is ignored), or none.</summary>
    public static IReadOnlyList<string> For(string version)
    {
        var plain = version.Split('-', '+')[0];
        return Versions.FirstOrDefault(v => v.Version == plain).Lines ?? Array.Empty<string>();
    }

    /// <summary>
    /// True when the pop-up shows: a new version since the last start, and not the very first start of the program
    /// (a new user has nothing to compare). <paramref name="usedBefore"/> = the program's own folder already had files.
    /// </summary>
    public static bool ShouldShow(string? lastVersion, string version, bool usedBefore) =>
        For(version).Count > 0 && lastVersion != version && (lastVersion is not null || usedBefore);
}
