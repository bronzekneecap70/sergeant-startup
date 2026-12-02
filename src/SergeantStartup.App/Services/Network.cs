using System.Net.NetworkInformation;
using System.Windows;

namespace SergeantStartup.App.Services;

/// <summary>
/// The Online/Offline switch. A new copy of the program starts Offline. Offline makes no connections at all.
/// Online connects only when the user clicks Send in "Report a Bug" or "Request a Feature", "Check for Updates" or
/// "Learn the Enemy". (Look It Up opens the user's browser; that is the browser's connection, after a click.)
/// </summary>
public static class Network
{
    public static event Action? Changed;

    static Network()
    {
        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
    }

    /// <summary>A short fingerprint of where this .exe is (a hash, so no folder or user name is saved).</summary>
    private static string CopyId
    {
        get
        {
            var path = (Environment.ProcessPath ?? "").ToLowerInvariant();
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path));
            return Convert.ToHexString(hash, 0, 8);
        }
    }

    /// <summary>The user's switch. A copy in a new place starts Offline again.</summary>
    public static bool Enabled { get; private set; } = Settings.Current.Online && Settings.Current.OnlineCopy == CopyId;

    public static bool Connected
    {
        get
        {
            try { return NetworkInterface.GetIsNetworkAvailable(); }
            catch (NetworkInformationException) { return false; }
        }
    }

    public static void SetEnabled(bool on, bool save = true)
    {
        if (Enabled == on) return;
        Enabled = on;
        if (save)
        {
            Settings.Current.Online = on;
            Settings.Current.OnlineCopy = on ? CopyId : null;
            Settings.Current.Save();
        }
        Log.Info("network", on ? "Online" : "Offline");
        Changed?.Invoke();
    }

    public const string Explanation =
        "Offline: Sergeant Startup makes no connections at all. " +
        "Online: it connects only when you click Send in Report a Bug or Request a Feature (it sends only the text you see), " +
        "Check for Updates or Learn the Enemy (it downloads the newest version or app list from GitHub). " +
        "It never sends your app list, your PC name or your user name.";
}
