namespace SergeantStartup.Core.Startup;

/// <summary>
/// The "StartupApproved" value that Windows (and Task Manager) uses to turn a startup entry off without deleting it.
/// It is 12 bytes: the first byte is even when the entry is on and odd when it is off; bytes 4 to 11 hold the time
/// it was turned off. No value at all means "on".
/// </summary>
public static class ApprovedState
{
    public const int Length = 12;

    public static bool IsEnabled(byte[]? data) => data is null || data.Length == 0 || (data[0] & 1) == 0;

    /// <summary>The value Task Manager writes when it turns an entry on.</summary>
    public static byte[] On()
    {
        var data = new byte[Length];
        data[0] = 0x02;
        return data;
    }

    /// <summary>The value Task Manager writes when it turns an entry off, with the time of the change.</summary>
    public static byte[] Off(DateTime utc)
    {
        var data = new byte[Length];
        data[0] = 0x03;
        BitConverter.GetBytes(utc.ToFileTimeUtc()).CopyTo(data, 4);
        return data;
    }

    /// <summary>When the entry was turned off, if the value holds a time.</summary>
    public static DateTime? OffSince(byte[]? data)
    {
        if (data is not { Length: >= Length } || IsEnabled(data)) return null;
        var ticks = BitConverter.ToInt64(data, 4);
        if (ticks <= 0) return null;
        try { return DateTime.FromFileTimeUtc(ticks); }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
