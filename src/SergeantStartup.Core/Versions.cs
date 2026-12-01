namespace SergeantStartup.Core;

/// <summary>Compares program versions such as "1.0.0", "v1.2.0" and "1.0.0-beta".</summary>
public static class Versions
{
    /// <summary>True when <paramref name="candidate"/> is newer than <paramref name="current"/>.</summary>
    public static bool IsNewer(string candidate, string current)
    {
        var (a, aTest) = Parse(candidate);
        var (b, bTest) = Parse(current);
        var byNumber = a.CompareTo(b);
        if (byNumber != 0) return byNumber > 0;
        return bTest && !aTest; // 1.0.0 is newer than 1.0.0-beta
    }

    private static (Version Number, bool Test) Parse(string text)
    {
        var clean = text.Trim().TrimStart('v', 'V');
        var dash = clean.IndexOf('-');
        var test = dash >= 0;
        if (test) clean = clean[..dash];
        var parts = clean.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).Concat(new[] { 0, 0, 0 }).Take(3).ToArray();
        return (new Version(parts[0], parts[1], parts[2]), test);
    }
}
