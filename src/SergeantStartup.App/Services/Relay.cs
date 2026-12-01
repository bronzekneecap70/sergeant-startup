using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace SergeantStartup.App.Services;

/// <summary>A message for the user when the relay cannot take a report.</summary>
public sealed class RelayException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// The Pixel Posse relay (a small Cloudflare Worker shared by the family). It turns a report into an issue in the
/// owner's private inbox. The program talks only to the relay, and only when the user clicks Send while Online.
/// </summary>
public static class Relay
{
    private const string BaseUrl = "https://sensei-relay.quiet-lantern-b36d.workers.dev";
    private const string AppName = "sergeant-startup";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SergeantStartup/" + AppInfo.ShortVersion);
        client.DefaultRequestHeaders.Add("X-Pixel-Posse", AppName); // the relay only answers family programs
        return client;
    }

    /// <summary>Sends a bug report ("report") or a feature request ("idea").</summary>
    public static async Task SendAsync(bool isBug, string title, string text)
    {
        if (!Network.Enabled) throw new RelayException("Sergeant Startup is Offline. Click Offline at the top left to go Online first.");
        if (!Network.Connected) throw new RelayException("There is no internet connection. Try again when you are connected.");
        try
        {
            var body = JsonSerializer.Serialize(new { title, text, version = AppInfo.ShortVersion });
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync($"{BaseUrl}/app/{AppName}/{(isBug ? "report" : "idea")}", content);
            Log.Info("relay", $"Send {(isBug ? "report" : "idea")}: {(int)response.StatusCode}");
            if (!response.IsSuccessStatusCode) throw new RelayException(response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "Too many messages in a short time. Wait a minute and try again.",
                HttpStatusCode.BadRequest => "The relay did not take the text. Write a bit more and try again.",
                HttpStatusCode.ServiceUnavailable => "The mailbox is closed at the moment. Try again later.",
                _ => "The relay had a problem. Try again later.",
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Log.Warn("relay", "Send failed: " + ex.GetType().Name);
            throw new RelayException("The relay did not answer. Check your internet connection and try again.", ex);
        }
    }
}

public static class AppInfo
{
    /// <summary>For example "0.1.0-beta".</summary>
    public static string ShortVersion { get; } = ReadVersion();

    /// <summary>For example "Version 0.1.0 beta".</summary>
    public static string DisplayVersion => "Version " + ShortVersion.Replace("-", " ");

    public static string WindowsVersion => Environment.OSVersion.Version.Build >= 22000
        ? $"Windows 11 (build {Environment.OSVersion.Version.Build})"
        : $"Windows 10 (build {Environment.OSVersion.Version.Build})";

    private static string ReadVersion()
    {
        var info = typeof(AppInfo).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion ?? "0.0.0";
        var plus = info.IndexOf('+');
        return plus > 0 ? info[..plus] : info;
    }
}
