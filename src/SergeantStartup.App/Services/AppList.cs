using System.IO;
using System.Net.Http;
using SergeantStartup.Core.Advice;

namespace SergeantStartup.App.Services;

/// <summary>
/// The advice list (data/apps.json). The built-in copy is used until "Learn the Enemy" downloads a newer list from the
/// program's GitHub page. Only the list is downloaded: nothing about the PC or its apps is sent.
/// A downloaded list is kept in the program's own folder and used from then on while it is newer than the built-in one.
/// </summary>
public static class AppList
{
    private static string SavedFile => Path.Combine(AppData.Folder, "apps.json");

    /// <summary>The newest list on this PC: the built-in one, or a newer downloaded one.</summary>
    public static AppCatalog Load()
    {
        var builtIn = AppCatalog.FromJson(AppData.ReadBuiltIn("data/apps.json"));
        if (StartupService.Demo) return builtIn;
        try
        {
            if (!File.Exists(SavedFile)) return builtIn;
            var saved = AppCatalog.FromJson(File.ReadAllText(SavedFile));
            return saved.Version > builtIn.Version ? saved : builtIn;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log.Warn("applist", "The downloaded app list could not be read; the built-in list is used.");
            return builtIn;
        }
    }

    /// <summary>
    /// Downloads the newest list. Returns it when it is newer than <paramref name="current"/>, or null when the list
    /// on this PC is already the newest. Throws <see cref="UpdateException"/> with a message for the user.
    /// </summary>
    public static async Task<AppCatalog?> DownloadNewerAsync(AppCatalog current)
    {
        if (ProgramUpdate.Repository is not { } repo)
            throw new UpdateException("This copy was built without an online address, so it cannot download the list.");
        if (!Network.Enabled) throw new UpdateException("Sergeant Startup is Offline, so it did not connect.");
        string json;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SergeantStartup/" + AppInfo.ShortVersion);
            using var response = await http.GetAsync($"https://raw.githubusercontent.com/{repo}/main/data/apps.json");
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                throw new UpdateException("The online app list is not there yet. Try again after the next release.");
            response.EnsureSuccessStatusCode();
            json = await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new UpdateException("Sergeant Startup could not reach GitHub. Check your internet connection and try again.", ex);
        }

        AppCatalog online;
        try { online = AppCatalog.FromJson(json); }
        catch (InvalidDataException ex) { throw new UpdateException("The online app list is damaged, so it was not used.", ex); }
        if (online.Version <= current.Version) return null;

        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SavedFile, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException("Sergeant Startup could not save the new app list on this PC.", ex);
        }
        Log.Info("applist", $"Downloaded app list version {online.Version}, {online.Count} apps");
        return online;
    }
}
