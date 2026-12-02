using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.App.Services;

/// <summary>
/// Sneak Alert: Sergeant Startup waits in the tray (next to the clock) and checks the startup list once a minute.
/// When an app adds itself to the start of Windows, a Windows notice says so; a click opens the program on Startup Apps.
/// It is off until the user turns it on in the gear menu (a pop-up explains it first). On means: one value of its own
/// in the user's Run list ("SergeantStartup", with --watch), so it starts at sign-in. Off removes that value again.
/// It reads only; it changes nothing by itself and sends nothing.
/// </summary>
public static class SneakAlert
{
    public const string RunValue = "SergeantStartup";
    public const string WatchArgument = "--watch";
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static Tray? _tray;

    /// <summary>True while the tray icon is there (closing the window then keeps the program in the tray).</summary>
    public static bool Watching => _tray is not null;

    /// <summary>The program's own Run value, which the startup list does not show as an app.</summary>
    public static bool IsOwnEntry(StartupItem item) =>
        item.Scope == StartupScope.CurrentUser && item.Source == StartupSource.Registry && item.Key == RunValue &&
        item.Command.Contains(WatchArgument, StringComparison.Ordinal);

    private static string Command => $"\"{Environment.ProcessPath}\" {WatchArgument}";

    /// <summary>Turns Sneak Alert on: the Run value, the setting, and the tray icon now.</summary>
    public static void TurnOn(Action openWindow)
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunPath, writable: true))
            run.SetValue(RunValue, Command, RegistryValueKind.String);
        Settings.Current.SneakAlert = true;
        Settings.Current.Save();
        Log.Info("sneak", "Sneak Alert on");
        StartTray(openWindow);
    }

    /// <summary>Turns Sneak Alert off: removes only the program's own Run value, then the tray icon.</summary>
    public static void TurnOff()
    {
        using (var run = Registry.CurrentUser.OpenSubKey(RunPath, writable: true))
        {
            if (run?.GetValue(RunValue) is string value && value.Contains(WatchArgument, StringComparison.Ordinal))
                run.DeleteValue(RunValue, throwOnMissingValue: false);
        }
        Settings.Current.SneakAlert = false;
        Settings.Current.Save();
        Log.Info("sneak", "Sneak Alert off");
        StopTray();
    }

    /// <summary>
    /// At start: when Sneak Alert is on, the tray icon starts, and the Run value follows this copy of the .exe (a
    /// portable program can be moved, and an update replaces the file).
    /// </summary>
    public static void Resume(Action openWindow)
    {
        if (!Settings.Current.SneakAlert || StartupService.Demo || AdminMode.IsOn) return;
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunPath, writable: true);
            if (run is not null && run.GetValue(RunValue) is string value && value != Command &&
                value.Contains(WatchArgument, StringComparison.Ordinal))
                run.SetValue(RunValue, Command, RegistryValueKind.String);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Warn("sneak", "Could not update the Run value: " + ex.GetType().Name);
        }
        StartTray(openWindow);
    }

    private static void StartTray(Action openWindow)
    {
        if (_tray is not null) return;
        _tray = new Tray(openWindow);
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
    }

    private static void StopTray()
    {
        _tray?.Dispose();
        _tray = null;
        Application.Current.ShutdownMode = ShutdownMode.OnMainWindowClose;
        if (Application.Current.MainWindow is not { IsVisible: true }) App.Quit(0);
    }

    public static void Dispose()
    {
        _tray?.Dispose();
        _tray = null;
    }

    /// <summary>The tray icon, its menu and the check once a minute.</summary>
    private sealed class Tray : IDisposable
    {
        private readonly System.Windows.Forms.NotifyIcon _icon = new();
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMinutes(1) };
        private readonly HashSet<string> _alerted = new();
        private readonly Action _open;

        public Tray(Action open)
        {
            _open = open;
            try
            {
                _icon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                _icon.Icon = System.Drawing.SystemIcons.Application;
            }
            _icon.Text = "Sergeant Startup: Sneak Alert is on";
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open Sergeant Startup", null, (_, _) => _open());
            menu.Items.Add("Turn Off Sneak Alert", null, (_, _) => TurnOffFromTray());
            menu.Items.Add("Exit", null, (_, _) => App.Quit(0));
            _icon.ContextMenuStrip = menu;
            _icon.DoubleClick += (_, _) => _open();
            _icon.BalloonTipClicked += (_, _) => _open();
            _icon.Visible = true;

            _timer.Tick += (_, _) => Check();
            _timer.Start();
            Check();
        }

        private void TurnOffFromTray()
        {
            try
            {
                TurnOff();
            }
            catch (Exception ex)
            {
                Log.Error("sneak", ex);
            }
        }

        /// <summary>New entries since the user last looked (seen.json), each one told only once.</summary>
        private void Check()
        {
            try
            {
                var items = StartupService.Scan(quiet: true);
                var seen = new SeenList(Path.Combine(AppData.Folder, "seen.json"));
                var news = items.Where(i => seen.NewOnes(items).Contains(i.Id) && _alerted.Add(i.Id)).ToList();
                if (news.Count == 0) return;
                Log.Info("sneak", $"{news.Count} new startup entries"); // no app names in the log
                var text = news.Count == 1
                    ? $"{news[0].Name} added itself to the start of Windows. Click here to look at it."
                    : $"{news.Count} apps added themselves to the start of Windows. Click here to look at them.";
                _icon.ShowBalloonTip(10000, "New startup app", text, System.Windows.Forms.ToolTipIcon.Warning);
            }
            catch (Exception ex)
            {
                Log.Error("sneak", ex); // a failed check must never close the watcher
            }
        }

        public void Dispose()
        {
            _timer.Stop();
            _icon.Visible = false;
            _icon.Dispose();
        }
    }
}
