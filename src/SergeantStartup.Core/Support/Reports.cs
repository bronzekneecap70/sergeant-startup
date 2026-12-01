using System.Text;

namespace SergeantStartup.Core.Support;

/// <summary>
/// Short error codes. The same kind of error at the same place always gives the same code, so a user can type
/// "SG-4F1A" and the owner knows which error it is.
/// </summary>
public static class ErrorCode
{
    public static string From(string exceptionType, string? place)
    {
        // FNV-1a: small and stable between runs and machines (string.GetHashCode is not).
        uint hash = 2166136261;
        foreach (var c in $"{exceptionType}|{place}")
        {
            hash ^= c;
            hash *= 16777619;
        }
        return $"SG-{(hash ^ (hash >> 16)) & 0xFFFF:X4}";
    }
}

/// <summary>A bug report or a feature request, exactly as the user sees it before Send.</summary>
public sealed record Report(bool IsBug, string Title, string Description, string Version, string Windows, string Page)
{
    public const int MaxTitleLength = 80;
    public const int MaxDescriptionLength = 2000;

    /// <summary>The relay takes 6000 characters: the log part keeps the newest 3000.</summary>
    public const int MaxLogLength = 3000;

    public string? ErrorCode { get; init; }

    /// <summary>The newest log lines, or null when the user did not tick "Attach the log".</summary>
    public string? LogTail { get; init; }

    /// <summary>The title for the inbox: the user's own title, or the start of the description.</summary>
    public string ShortTitle
    {
        get
        {
            var title = Title.Trim();
            if (title.Length == 0) title = Description.Trim().Split('\n')[0].Trim();
            return title.Length <= MaxTitleLength ? title : title[..(MaxTitleLength - 3)].TrimEnd() + "...";
        }
    }

    /// <summary>The newest whole lines of a log that fit in <paramref name="max"/> characters.</summary>
    public static string Tail(string log, int max = MaxLogLength)
    {
        log = log.TrimEnd();
        if (log.Length <= max) return log;
        var cut = log[^max..];
        var firstBreak = cut.IndexOf('\n');
        return firstBreak >= 0 && firstBreak < cut.Length - 1 ? cut[(firstBreak + 1)..] : cut;
    }

    /// <summary>
    /// The text that is sent. It holds only what is listed here: no PC name, no user name, no file paths and no
    /// list of the user's apps.
    /// </summary>
    public string ToText()
    {
        var description = Description.Trim();
        if (description.Length > MaxDescriptionLength) description = description[..MaxDescriptionLength];

        var sb = new StringBuilder();
        sb.AppendLine(IsBug ? "Sergeant Startup bug report" : "Sergeant Startup feature request");
        sb.AppendLine($"Version: {Version}");
        sb.AppendLine($"Windows: {Windows}");
        sb.AppendLine($"Page: {Page}");
        if (IsBug)
            sb.AppendLine($"Error code: {(string.IsNullOrWhiteSpace(ErrorCode) ? "none" : ErrorCode.Trim().ToUpperInvariant())}");
        sb.AppendLine();
        sb.AppendLine(IsBug ? "What happened:" : "The idea:");
        sb.AppendLine(description.Length == 0 ? "(no description)" : description);
        if (IsBug && !string.IsNullOrWhiteSpace(LogTail))
        {
            sb.AppendLine();
            sb.AppendLine("Last log lines:");
            sb.AppendLine(Tail(LogTail));
        }
        return sb.ToString();
    }
}
