namespace SergeantStartup.Core.Startup;

/// <summary>Finds the program file in a startup command such as <c>"C:\App\app.exe" -silent</c>.</summary>
public static class CommandLine
{
    private static readonly string[] ProgramEndings = { ".exe", ".com", ".bat", ".cmd", ".lnk" };

    /// <summary>The program part of the command, without quotes and arguments, or null for an empty command.</summary>
    public static string? ProgramPart(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        var text = command.Trim();

        if (text[0] == '"')
        {
            var end = text.IndexOf('"', 1);
            var quoted = end > 1 ? text[1..end] : text[1..];
            return quoted.Trim().Length == 0 ? null : quoted.Trim();
        }

        // Unquoted paths may hold spaces ("C:\Program Files\App\app.exe /min"): cut after the first program ending.
        foreach (var ending in ProgramEndings)
        {
            var at = text.IndexOf(ending, StringComparison.OrdinalIgnoreCase);
            if (at < 0) continue;
            var cut = at + ending.Length;
            if (cut == text.Length || char.IsWhiteSpace(text[cut]) || text[cut] == ',') return text[..cut];
        }

        var space = text.IndexOf(' ');
        return space > 0 ? text[..space] : text;
    }

    /// <summary>The arguments after the program part, or an empty text.</summary>
    public static string Arguments(string? command)
    {
        if (ProgramPart(command) is not { } program || command is null) return "";
        var text = command.Trim();
        var start = text.StartsWith('"') ? text.IndexOf('"', 1) + 1 : program.Length;
        return start <= 0 || start >= text.Length ? "" : text[start..].Trim();
    }
}
