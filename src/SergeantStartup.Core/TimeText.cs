using System.Globalization;

namespace SergeantStartup.Core;

/// <summary>Dates and times as the user's PC shows them: local time, in the PC's own clock format (for example 2:29 PM).</summary>
public static class TimeText
{
    /// <summary>"Today, 2:29 PM", "Yesterday, 8:05 AM" or "Nov 30, 1:29 PM" (with the year when it is not this year).</summary>
    public static string When(DateTime time, DateTime? now = null, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var local = time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time;
        var today = (now ?? DateTime.Now).Date;
        var clock = local.ToString("t", culture);
        if (local.Date == today) return $"Today, {clock}";
        if (local.Date == today.AddDays(-1)) return $"Yesterday, {clock}";
        var dayFormat = local.Year == today.Year ? "MMM d" : "MMM d, yyyy";
        return $"{local.ToString(dayFormat, culture)}, {clock}";
    }

    /// <summary>"today", "yesterday" or "on Nov 30" (with the year when it is not this year).</summary>
    public static string Day(DateTime time, DateTime? now = null, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var local = time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time;
        var today = (now ?? DateTime.Now).Date;
        if (local.Date == today) return "today";
        if (local.Date == today.AddDays(-1)) return "yesterday";
        return "on " + local.ToString(local.Year == today.Year ? "MMM d" : "MMM d, yyyy", culture);
    }
}
