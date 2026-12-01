using System.IO;

namespace SergeantStartup.App.Services;

/// <summary>
/// The program log: one text file per day (logs\sergeant-yyyy-MM-dd.log in the program's own folder), kept 7 days.
/// It holds what the program did and every error. It never holds personal data: the user folder, user name and PC
/// name are replaced before a line is written. It stays on this PC; a bug report holds the last lines only when
/// the user ticks "Attach the log" and sees them first.
/// </summary>
public static class Log
{
    public static string Folder { get; } = Path.Combine(AppData.Folder, "logs");

    private const int KeepDays = 7;
    private static readonly object Lock = new();

    private static readonly (string Value, string Mark)[] Private = new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%"),
            (Environment.UserName, "<user>"),
            (Environment.MachineName, "<pc>"),
        }
        .Where(p => p.Item1.Length >= 3)
        .OrderByDescending(p => p.Item1.Length)
        .ToArray();

    private static string TodayFile => Path.Combine(Folder, $"sergeant-{DateTime.Now:yyyy-MM-dd}.log");

    public static void Info(string area, string message) => Write("INFO ", area, message);

    public static void Warn(string area, string message) => Write("WARN ", area, message);

    public static void Error(string area, Exception ex) => Write("ERROR", area, ex.ToString());

    /// <summary>Removes the user folder, user name and PC name from a text.</summary>
    public static string Clean(string text)
    {
        foreach (var (value, mark) in Private)
            text = text.Replace(value, mark, StringComparison.OrdinalIgnoreCase);
        return text;
    }

    private static void Write(string level, string area, string message)
    {
        try
        {
            var line = $"{DateTime.Now:HH:mm:ss.fff} {level} [{area}] {Clean(message)}{Environment.NewLine}";
            lock (Lock)
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(TodayFile, line);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a log never stops the program */ }
    }

    /// <summary>Deletes the program's own log files that are older than 7 days. Called once at start.</summary>
    public static void CleanUpOldFiles()
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var file in Directory.GetFiles(Folder, "sergeant-*.log"))
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-KeepDays)) File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The text of the newest log file (already cleaned), or null.</summary>
    public static string? ReadNewest()
    {
        try
        {
            if (!Directory.Exists(Folder)) return null;
            var file = Directory.GetFiles(Folder, "sergeant-*.log").OrderByDescending(f => f, StringComparer.Ordinal).FirstOrDefault();
            if (file is null) return null;
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            var text = reader.ReadToEnd();
            return string.IsNullOrWhiteSpace(text) ? null : Clean(text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
