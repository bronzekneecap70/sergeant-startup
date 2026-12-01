using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using SergeantStartup.App.Dialogs;

namespace SergeantStartup.App.Services;

/// <summary>
/// Admin Mode: the program restarts with admin rights, so it can also change apps that start for every user and
/// scheduled tasks that Windows locks. It starts ONLY when the user asks: a pop-up explains why first, then Windows
/// shows its own permission prompt. Never at start, never in test runs. To leave it, the user closes the program.
/// </summary>
public static class AdminMode
{
    private const string Argument = "--admin-mode";

    public static bool IsOn => StartupService.IsAdmin && !StartupService.Demo;

    /// <summary>True when Windows started Admin Mode as another account than the one that asked for it.</summary>
    public static bool OtherAccount { get; private set; }

    /// <summary>Reads "--admin-mode --for=&lt;account id&gt;" from the restart.</summary>
    public static void ReadArguments(string[] args)
    {
        if (!args.Contains(Argument)) return;
        var asker = args.FirstOrDefault(a => a.StartsWith("--for=", StringComparison.Ordinal))?["--for=".Length..];
        OtherAccount = asker is not null && asker != CurrentAccountId();
        Log.Info("admin", OtherAccount ? "Admin Mode started as another account" : "Admin Mode started");
    }

    /// <summary>
    /// Explains Admin Mode and asks. On Yes it starts the program again with admin rights (Windows asks the user),
    /// and this copy closes. Returns false when nothing happened.
    /// </summary>
    public static bool Offer(Window owner, string why)
    {
        if (StartupService.Demo)
        {
            Dialog.Message(owner, "Admin Mode is off here", "This copy shows example apps only, so Admin Mode is not available.");
            return false;
        }

        if (CreateQuestion(owner, why).ShowAndWait() != 0) return false;

        try
        {
            var path = Environment.ProcessPath ?? throw new InvalidOperationException("The program path is not known.");
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = $"{Argument} --for={CurrentAccountId()}",
            });
        }
        catch (Win32Exception ex)
        {
            Log.Info("admin", $"Admin Mode did not start ({ex.NativeErrorCode})");
            Dialog.Message(owner, "Admin Mode did not start",
                "Windows did not give admin rights, so nothing changed. You can try again at any time.");
            return false;
        }

        Log.Info("admin", "Restarting in Admin Mode");
        Application.Current.Shutdown(0);
        return true;
    }

    /// <summary>The pop-up before Windows' permission prompt (also used for the layout screenshots).</summary>
    internal static Dialog CreateQuestion(Window owner, string why)
    {
        var dialog = new Dialog(owner, "Start Admin Mode?");
        dialog.AddText(why);
        dialog.AddText("To change it, Sergeant Startup must start again with admin rights. Windows then asks you to allow it.");
        dialog.AddText("In Admin Mode it still changes only what you click, asks you first and keeps Undo. " +
                       "To leave Admin Mode, close the program.", 14, "MutedBrush");
        dialog.AddButton("Restart in Admin Mode", primary: true);
        dialog.AddButton("Cancel");
        return dialog;
    }

    /// <summary>The account id (SID). It goes only to the program's own restart and is never logged or sent.</summary>
    private static string CurrentAccountId()
    {
        using var me = System.Security.Principal.WindowsIdentity.GetCurrent();
        return me.User?.Value ?? "";
    }
}
