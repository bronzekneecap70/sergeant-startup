namespace SergeantStartup.Core.Startup;

/// <summary>Where Windows finds an app that starts with it.</summary>
public enum StartupSource
{
    /// <summary>A value in the "Run" registry key.</summary>
    Registry,

    /// <summary>A value in the 32-bit "Run" registry key (only for all users).</summary>
    Registry32,

    /// <summary>A file or shortcut in a Startup folder.</summary>
    StartupFolder,

    /// <summary>A Task Scheduler task that starts at sign-in. Turning it off disables the task; it is never deleted.</summary>
    Task,
}

/// <summary>Who the entry starts for.</summary>
public enum StartupScope
{
    /// <summary>Only the user who is signed in. Changing it needs no admin rights.</summary>
    CurrentUser,

    /// <summary>Every user of the PC. Changing it needs admin rights.</summary>
    AllUsers,
}

/// <summary>
/// One app that Windows starts at sign-in. The program reads these the same way Task Manager shows them on its
/// "Startup apps" page, and turns them off the same way (the "StartupApproved" switch), so both always agree.
/// </summary>
public sealed record StartupItem
{
    /// <summary>The registry value name, the file name in the Startup folder, or the task path ("\Folder\Task").</summary>
    public required string Key { get; init; }

    public required StartupSource Source { get; init; }

    public required StartupScope Scope { get; init; }

    /// <summary>The name to show: the app's own description when it has one, otherwise <see cref="Key"/>.</summary>
    public required string Name { get; init; }

    /// <summary>The full command (registry) or the shortcut target with its arguments (folder).</summary>
    public string Command { get; init; } = "";

    /// <summary>The program file the command starts, when it can be found in the command.</summary>
    public string? FilePath { get; init; }

    /// <summary>The company in the program file's details, when it has one.</summary>
    public string? Publisher { get; init; }

    /// <summary>False when the program file is not on the PC any more.</summary>
    public bool FileExists { get; init; } = true;

    /// <summary>True when Windows starts it now.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>A stable name for this entry, used by the change history.</summary>
    public string Id => $"{Scope}/{Source}/{Key}";

    /// <summary>True when the program runs in Admin Mode (the user restarted it with admin rights).</summary>
    public bool AdminMode { get; init; }

    /// <summary>
    /// Entries of the signed-in user can change without admin rights. Entries for all users need Admin Mode.
    /// (A task of the user's own can still be locked by Windows: then the change fails and Admin Mode is offered.)
    /// </summary>
    public bool CanChange => AdminMode || Scope == StartupScope.CurrentUser;

    /// <summary>Minutes after sign-in when "Start Later" is on for this app (a task of Sergeant Startup starts it), or null.</summary>
    public int? StartLaterMinutes { get; init; }

    /// <summary>The path of the Start Later task ("\Sergeant Startup - Start Later - ..."), when there is one.</summary>
    public string? StartLaterTask { get; init; }

    /// <summary>The on/off switch and the tick box: not for an app on Start Later (its row has "Start at Once").</summary>
    public bool CanSwitch => CanChange && StartLaterMinutes is null;

    /// <summary>The program file name, for example "steam.exe", or an empty text.</summary>
    public string FileName => string.IsNullOrEmpty(FilePath) ? "" : Path.GetFileName(FilePath);
}
