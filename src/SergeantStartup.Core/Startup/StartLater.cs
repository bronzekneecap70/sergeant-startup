using System.Security.Cryptography;
using System.Text;

namespace SergeantStartup.Core.Startup;

/// <summary>
/// "Start Later": the app does not start at sign-in any more (its StartupApproved switch is off, the same as Turn Off),
/// and a Task Scheduler task that Sergeant Startup makes starts the same command 1 or 2 minutes after sign-in. Undo
/// deletes that task (only a task Sergeant Startup made, found by its name) and puts the old switch value back.
/// </summary>
public static class StartLater
{
    public const string TaskPrefix = "Sergeant Startup - Start Later - ";

    /// <summary>The task description holds the entry id, so the scan can show the task on the app's own row.</summary>
    public const string DescriptionPrefix = "Made by Sergeant Startup (Start Later). Entry: ";

    public static readonly int[] Choices = { 1, 2 };

    /// <summary>The Task Scheduler delay text, for example "PT2M".</summary>
    public static string Delay(int minutes) => $"PT{minutes}M";

    /// <summary>"PT2M" -> 2, "PT90S" -> 2 (rounded), "" or bad text -> null.</summary>
    public static int? ParseDelay(string? delay)
    {
        if (string.IsNullOrWhiteSpace(delay)) return null;
        try
        {
            var span = System.Xml.XmlConvert.ToTimeSpan(delay.Trim());
            return span <= TimeSpan.Zero ? null : Math.Max(1, (int)Math.Round(span.TotalMinutes));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>A task name that Windows accepts: the app's name without \ / : * ? " &lt; &gt; | plus a short code of the entry id.</summary>
    public static string TaskName(StartupItem item)
    {
        var clean = new StringBuilder();
        foreach (var c in item.Name)
            clean.Append("\\/:*?\"<>|".Contains(c) || char.IsControl(c) ? '-' : c);
        var name = clean.ToString().Trim().TrimEnd('.');
        if (name.Length > 60) name = name[..60].TrimEnd();
        if (name.Length == 0) name = "App";
        return $"{TaskPrefix}{name} ({ShortCode(item.Id)})";
    }

    public static string Description(string itemId) => DescriptionPrefix + itemId;

    /// <summary>The entry id from a task description, or null when the task is not a Start Later task.</summary>
    public static string? ItemIdFrom(string? description) =>
        description is not null && description.StartsWith(DescriptionPrefix, StringComparison.Ordinal)
            ? description[DescriptionPrefix.Length..].Trim()
            : null;

    public static bool IsStartLaterTask(string? taskName) =>
        taskName is not null && taskName.StartsWith(TaskPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Only the signed-in user's own apps from the Run list or the Startup folder, that start now, with a program
    /// file (.exe) that is on the PC. Apps for every user and scheduled tasks keep their own start.
    /// </summary>
    public static bool CanStartLater(StartupItem item) =>
        item.Enabled && item.StartLaterMinutes is null && item.Scope == StartupScope.CurrentUser &&
        item.Source is StartupSource.Registry or StartupSource.StartupFolder && item.FileExists &&
        item.FilePath is { } path && Path.IsPathRooted(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private static string ShortCode(string id)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(id));
        return Convert.ToHexString(hash, 0, 3).ToLowerInvariant();
    }
}
