using System.IO;
using System.Windows;
using System.Windows.Threading;
using SergeantStartup.App.Services;
using SergeantStartup.App.Dialogs;
using SergeantStartup.Core;
using SergeantStartup.Core.Support;

namespace SergeantStartup.App;

public partial class App : Application
{
    /// <summary>The code of the last error, in this run or the last one (filled in by Report a Bug).</summary>
    public static string? LastErrorCode { get; private set; } = ReadLastCode();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        // Test and preview arguments:
        //   --screenshots <folder>  layout screenshots with example apps, then close (build machine and test .bat)
        //   --demo                  example apps instead of this PC's list (nothing is read or changed)
        //   --holiday=<name>        wear a holiday costume now (for example --holiday=halloween)
        //   --admin-mode --for=<id> set by the program itself when the user starts Admin Mode
        //   --watch                 Sneak Alert at sign-in: tray icon only, no window (set by the program's own Run value)
        var args = e.Args;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--screenshots" && i + 1 < args.Length)
            {
                global::SergeantStartup.App.MainWindow.ScreenshotFolder = Path.GetFullPath(args[++i]);
                StartupService.Demo = true;
            }
            else if (args[i] == "--demo") StartupService.Demo = true;
            else if (args[i].StartsWith("--holiday=", StringComparison.OrdinalIgnoreCase))
                Art.Preview = Holidays.Parse(args[i]["--holiday=".Length..]);
        }

        AdminMode.ReadArguments(args);
        if (ProgramUpdate.JustUpdated) ProgramUpdate.CleanUpAfterUpdate();
        Log.CleanUpOldFiles();
        Log.Info("app", $"Start, {AppInfo.DisplayVersion}, {AppInfo.WindowsVersion}, " +
                        $"{(Environment.Is64BitProcess ? "64" : "32")}-bit{(StartupService.Demo ? ", example data" : "")}" +
                        $"{(global::SergeantStartup.App.MainWindow.ScreenshotFolder is null ? "" : ", screenshots")}");
        Exit += (_, args2) =>
        {
            SneakAlert.Dispose();
            Log.Info("app", $"Close, code {args2.ApplicationExitCode}");
        };

        var watch = args.Contains(SneakAlert.WatchArgument);
        // One copy at a time: a second start opens the window of the copy that runs (for example the tray watcher).
        // Admin Mode, an update restart and test runs always start their own copy.
        var ownCopy = AdminMode.IsOn || ProgramUpdate.JustUpdated || StartupService.Demo;
        if (!ownCopy && !OpenSignal.Claim(watch, () => Dispatcher.BeginInvoke(ShowMainWindow)))
        {
            Log.Info("app", "Another copy runs; it opens its window");
            Shutdown(0);
            return;
        }
        // After an update the old copy still holds the signal for a moment: take it over when the old copy is gone,
        // so a later start still opens this window instead of a second copy.
        if (ProgramUpdate.JustUpdated && !AdminMode.IsOn && !StartupService.Demo)
            OpenSignal.ClaimWhenFree(() => Dispatcher.BeginInvoke(ShowMainWindow));

        if (!StartupService.Demo) ScheduledTasks.FixOwnTaskPriority();

        Theme.Start(); // colors before the first window opens
        if (watch)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            SneakAlert.Resume(ShowMainWindow);
            if (!SneakAlert.Watching)
            {
                Shutdown(0); // Sneak Alert was turned off: nothing to watch
                return;
            }
            // Windows writes the start time a short while after sign-in: read it then, for the Boot Timer.
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
            timer.Tick += (_, _) => { timer.Stop(); BootTimer.ReadAndSave(); };
            timer.Start();
            return;
        }

        ShowMainWindow();
        SneakAlert.Resume(ShowMainWindow);
    }

    /// <summary>True while the program closes on purpose (closing the window then does not go to the tray).</summary>
    public static bool Quitting { get; private set; }

    /// <summary>Closes the program, also when Sneak Alert keeps it in the tray.</summary>
    public static void Quit(int code)
    {
        Quitting = true;
        SneakAlert.Dispose();
        Current?.Shutdown(code);
    }

    /// <summary>Opens the main window, or brings it back from the tray.</summary>
    private void ShowMainWindow()
    {
        if (MainWindow is global::SergeantStartup.App.MainWindow { IsLoaded: true } open)
        {
            open.Reopen();
            return;
        }
        var window = new global::SergeantStartup.App.MainWindow();
        MainWindow = window;
        window.Show();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var root = e.Exception;
        while (root.InnerException is not null) root = root.InnerException;

        var window = MainWindow;
        var fatal = window is null || !window.IsLoaded || !window.IsVisible;
        var code = ErrorCode.From(root.GetType().Name, root.TargetSite?.Name);
        LastErrorCode = code;
        Log.Warn("app", $"Error {code}{(fatal ? " at start, program closes" : "")}");
        Log.Error("app", e.Exception);
        WriteErrorFile(code);
        e.Handled = true;

        var text = $"Error code: {code}\n\n{root.GetType().Name}: {root.Message}\n\n" +
                   "The last step may not have finished. My Changes shows every change that was made. To tell us about it, use Report a Bug in the gear menu: the code is filled in." +
                   (fatal ? "\n\nThe program will now close. Please start it again." : "");
        try
        {
            Dialog.Message(window, "That was not in the plan, private!", text);
        }
        catch
        {
            MessageBox.Show(text, "Sergeant Startup", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        if (fatal) Quit(1);
    }

    private static string ErrorFile => Path.Combine(AppData.Folder, "error.txt");

    private static void WriteErrorFile(string code)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(ErrorFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\nError code: {code}\n");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static string? ReadLastCode()
    {
        try
        {
            if (!File.Exists(ErrorFile)) return null;
            var line = File.ReadLines(ErrorFile).FirstOrDefault(l => l.StartsWith("Error code: ", StringComparison.Ordinal));
            return line?["Error code: ".Length..].Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}

/// <summary>
/// The "open your window" signal between two copies of the program (a named event of this Windows session only).
/// The first copy owns it and waits for it; a later copy sets it and closes.
/// </summary>
internal static class OpenSignal
{
    private const string Name = @"Local\SergeantStartup-OpenWindow";
    private static EventWaitHandle? _signal;

    /// <summary>Returns false when another copy runs (it was told to open its window, unless this is a watcher start).</summary>
    public static bool Claim(bool watch, Action open)
    {
        try
        {
            _signal = new EventWaitHandle(false, EventResetMode.AutoReset, Name, out var created);
            if (!created)
            {
                if (!watch) _signal.Set();
                _signal.Dispose();
                _signal = null;
                return false;
            }
            Listen(_signal, open);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            Log.Warn("app", "Single copy check skipped: " + ex.GetType().Name);
        }
        return true;
    }

    /// <summary>Takes the signal as soon as no other copy holds it (tries for one minute).</summary>
    public static void ClaimWhenFree(Action open)
    {
        var thread = new Thread(() =>
        {
            for (var i = 0; i < 60; i++)
            {
                try
                {
                    var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Name, out var created);
                    if (created)
                    {
                        _signal = signal;
                        while (signal.WaitOne()) open();
                        return;
                    }
                    signal.Dispose();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
                {
                    return;
                }
                Thread.Sleep(1000);
            }
        }) { IsBackground = true, Name = "Open signal after update" };
        thread.Start();
    }

    private static void Listen(EventWaitHandle signal, Action open)
    {
        var thread = new Thread(() =>
        {
            while (signal.WaitOne()) open();
        }) { IsBackground = true, Name = "Open signal" };
        thread.Start();
    }
}
