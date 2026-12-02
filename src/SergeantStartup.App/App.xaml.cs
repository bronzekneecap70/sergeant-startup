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
        Exit += (_, args2) => Log.Info("app", $"Close, code {args2.ApplicationExitCode}");

        Theme.Start(); // colors before the first window opens
        var window = new MainWindow();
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
        if (fatal) Current?.Shutdown(1);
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
