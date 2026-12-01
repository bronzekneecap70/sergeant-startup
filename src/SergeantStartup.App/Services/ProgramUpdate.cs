using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using SergeantStartup.Core;

namespace SergeantStartup.App.Services;

/// <summary>A message for the user when the program cannot update itself. Nothing was changed then.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The newest release on GitHub.</summary>
public sealed record ProgramRelease(string Version, string ExeUrl, string ShaUrl, long Size);

/// <summary>
/// Check for Updates: reads the newest GitHub Release of this program, only when the user clicks it and only Online.
/// The request carries no data about the PC. On the user's yes: download, SHA-256 check against the release's
/// checksum file, swap the .exe, start the new copy, close this one (ground rule 14).
/// </summary>
public static class ProgramUpdate
{
    /// <summary>
    /// "owner/name" of the GitHub repository. The build machine sets it (UpdateRepository), so the source code holds
    /// no account name. A copy built without it cannot check for updates.
    /// </summary>
    public static string? Repository { get; } = typeof(ProgramUpdate).Assembly
        .GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
        .OfType<System.Reflection.AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "UpdateRepository" && !string.IsNullOrWhiteSpace(a.Value))?.Value;

    public static string? ReleasesPage => Repository is null ? null : "https://github.com/" + Repository + "/releases";
    public const string UpdatedArgument = "--updated";
    private const string ExeName = "SergeantStartup.exe";
    private const string OldSuffix = ".old";
    private const string TempSuffix = ".update";

    public static bool JustUpdated => Environment.GetCommandLineArgs().Contains(UpdatedArgument, StringComparer.OrdinalIgnoreCase);

    private static HttpClient Client(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SergeantStartup/" + AppInfo.ShortVersion);
        return http;
    }

    /// <summary>The newest release, or null when there is none yet. Throws <see cref="UpdateException"/>.</summary>
    public static async Task<ProgramRelease?> CheckAsync()
    {
        if (Repository is null) throw new UpdateException("This copy was built without an update address, so it cannot check for updates.");
        if (!Network.Enabled) throw new UpdateException("Sergeant Startup is Offline, so it did not check.");
        try
        {
            using var http = Client(TimeSpan.FromSeconds(20));
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var response = await http.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest");
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode)
                throw new UpdateException($"GitHub did not answer the check (code {(int)response.StatusCode}). Try again later.");
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            var version = root.GetProperty("tag_name").GetString() ?? throw new InvalidDataException();
            string? exe = null, sha = null;
            long size = 0;
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString();
                var url = asset.GetProperty("browser_download_url").GetString();
                if (name == ExeName) { exe = url; size = asset.GetProperty("size").GetInt64(); }
                else if (name == ExeName + ".sha256") sha = url;
            }
            if (exe is null || sha is null) return null; // a release without the program file is not an update
            return new ProgramRelease(version.TrimStart('v', 'V'), exe, sha, size);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new UpdateException("Sergeant Startup could not reach GitHub. Check your internet connection and try again.", ex);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            throw new UpdateException("GitHub sent an answer that Sergeant Startup cannot read. Try again later.", ex);
        }
    }

    public static bool IsNewer(ProgramRelease release) => Versions.IsNewer(release.Version, AppInfo.ShortVersion);

    public static void OpenReleasesPage()
    {
        if (ReleasesPage is { } page) Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
    }

    /// <summary>Downloads, checks and installs the release, then starts the new copy. On an error nothing is changed.</summary>
    public static async Task InstallAsync(ProgramRelease release)
    {
        var exe = Environment.ProcessPath ?? throw new UpdateException("Sergeant Startup cannot find its own file.");
        var dir = Path.GetDirectoryName(exe)!;
        if (!CanWrite(dir))
            throw new UpdateException($"Windows protects the folder of Sergeant Startup ({dir}). Move SergeantStartup.exe to " +
                                      "Documents or the Desktop and try again, or download the new version from the releases page.");

        var temp = exe + TempSuffix;
        try
        {
            using var http = Client(TimeSpan.FromMinutes(15));
            var expected = (await http.GetStringAsync(release.ShaUrl)).Trim().Split(' ')[0].ToLowerInvariant();
            if (expected.Length != 64) throw new UpdateException("The release has no usable checksum, so Sergeant Startup did not install it.");
            await DownloadAsync(http, release.ExeUrl, temp, expected);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException("The download did not finish. Check your internet connection and try again.", ex);
        }

        // Windows does not let a running program overwrite itself, but it can rename it.
        var old = exe + OldSuffix;
        try
        {
            TryDelete(old);
            File.Move(exe, old);
            try { File.Move(temp, exe); }
            catch { File.Move(old, exe); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException("Sergeant Startup could not replace its file. Close other copies and try again.", ex);
        }
        Log.Info("update", $"Version {release.Version} installed, starting it");
        Process.Start(new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = true, WorkingDirectory = dir });
    }

    private static async Task DownloadAsync(HttpClient http, string url, string temp, string expectedSha)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using (var input = await response.Content.ReadAsStreamAsync())
        await using (var output = File.Create(temp))
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read));
                sha.AppendData(buffer, 0, read);
            }
            if (Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant() == expectedSha) return;
        }
        TryDelete(temp);
        throw new UpdateException("The download did not pass the checksum test, so Sergeant Startup removed it and changed nothing.");
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            using (File.Create(Path.Combine(dir, ".sergeant-write-test"), 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// In the new copy after an update: makes sure the old copy is closed (it runs from the renamed .old file;
    /// ground rule 14), then removes the files the update made.
    /// </summary>
    public static void CleanUpAfterUpdate()
    {
        if (Environment.ProcessPath is not { } exe) return;
        _ = Task.Run(async () =>
        {
            CloseOldCopy(exe + OldSuffix);
            for (var i = 0; i < 10 && (File.Exists(exe + OldSuffix) || File.Exists(exe + TempSuffix)); i++)
            {
                TryDelete(exe + OldSuffix);
                TryDelete(exe + TempSuffix);
                await Task.Delay(1000);
            }
        });
    }

    private static void CloseOldCopy(string oldExe)
    {
        var me = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath!)))
        {
            using (p)
            {
                try
                {
                    if (p.Id == me || !string.Equals(p.MainModule?.FileName, oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    Log.Info("update", "Closing the old version");
                    p.CloseMainWindow();
                    if (!p.WaitForExit(4000)) p.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    Log.Warn("update", "Could not close the old version: " + ex.GetType().Name);
                }
            }
        }
    }
}
