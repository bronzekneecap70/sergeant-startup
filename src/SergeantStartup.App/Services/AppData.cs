using System.IO;
using System.Reflection;
using System.Text.Json;

namespace SergeantStartup.App.Services;

/// <summary>
/// The program's own folder (%LOCALAPPDATA%\SergeantStartup): settings, change history and logs. Nothing else on the
/// PC is written, except the "StartupApproved" switch of an entry the user turns off or on.
/// </summary>
public static class AppData
{
    public static string Folder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SergeantStartup");

    public static string ChangesFile => Path.Combine(Folder, "changes.json");

    /// <summary>Reads a file that is built into the .exe (for example "data/apps.json").</summary>
    public static string ReadBuiltIn(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                           ?? throw new FileNotFoundException("Built-in file is missing.", name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>The user's choices, saved in settings.json in the program's own folder.</summary>
public sealed class Settings
{
    private static string File => Path.Combine(AppData.Folder, "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static Settings Current { get; } = Load();

    /// <summary>"Windows", "Dark" or "Light".</summary>
    public string Theme { get; set; } = "Windows";

    public bool HolidayCostumes { get; set; } = true;

    /// <summary>The Sergeant's bubble letters shake (he yells). Off keeps them still.</summary>
    public bool ShakingText { get; set; } = true;

    public bool Online { get; set; }

    /// <summary>Sneak Alert: watch from the tray for apps that add themselves to the start (off until the user turns it on).</summary>
    public bool SneakAlert { get; set; }

    /// <summary>The version that ran last time, for the What's New pop-up after an update.</summary>
    public string? LastVersion { get; set; }

    /// <summary>Where this copy of the .exe was when Online was turned on (a short hash, not the path).</summary>
    public string? OnlineCopy { get; set; }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("settings", "Could not save the settings: " + ex.Message);
        }
    }

    private static Settings Load()
    {
        try
        {
            if (System.IO.File.Exists(File))
                return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File), Options) ?? new Settings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new Settings();
    }
}
