using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.App.Services;

/// <summary>
/// Reads the apps that start with Windows and turns them off or on. It uses the same places and the same
/// "StartupApproved" switch as Task Manager's "Startup apps" page, so Task Manager always shows the same state.
/// Nothing is deleted: turning an app off only flips its switch, and the old value is saved first for Undo.
/// Without admin rights it changes only the signed-in user's entries. Entries for all users need Admin Mode, which
/// the user starts on purpose (see <see cref="AdminMode"/>). Scheduled tasks are turned off with the task's own
/// on/off state, never deleted.
/// </summary>
public static class StartupService
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    /// <summary>Screenshot and preview mode: example apps, no registry reads or writes.</summary>
    public static bool Demo { get; set; }

    /// <summary>True in Admin Mode (the program runs with admin rights). Never true in example mode.</summary>
    public static bool IsAdmin { get; } = CheckAdmin();

    private static bool CheckAdmin()
    {
        using var me = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(me).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static List<StartupItem>? _demoItems;

    // ---------- Read ----------

    /// <summary>Reads every startup entry. <paramref name="quiet"/> skips the log line (the Sneak Alert check runs every minute).</summary>
    public static List<StartupItem> Scan(bool quiet = false)
    {
        if (Demo) return _demoItems ??= DemoData.Items();

        var items = new List<StartupItem>();
        ReadRun(items, RegistryHive.CurrentUser, RegistryView.Default, StartupScope.CurrentUser, StartupSource.Registry);
        ReadRun(items, RegistryHive.LocalMachine, RegistryView.Registry64, StartupScope.AllUsers, StartupSource.Registry);
        ReadRun(items, RegistryHive.LocalMachine, RegistryView.Registry32, StartupScope.AllUsers, StartupSource.Registry32);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupScope.CurrentUser);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupScope.AllUsers);
        foreach (var task in ScheduledTasks.AtSignIn())
        {
            // A Start Later task of Sergeant Startup shows on its app's own row, not as a task of its own.
            var at = task.LaterFor is null ? -1 : items.FindIndex(i => i.Id == task.LaterFor);
            if (at >= 0)
            {
                items[at] = items[at] with { StartLaterMinutes = task.LaterMinutes ?? 1, StartLaterTask = task.Path, Enabled = task.Enabled };
                continue;
            }
            items.Add(Describe(task.Path, task.Command, StartupSource.Task, task.Scope, fallbackName: task.Name,
                enabled: task.Enabled));
        }
        // Sergeant Startup's own Sneak Alert entry is not an app to judge: the gear menu turns it on and off.
        items.RemoveAll(SneakAlert.IsOwnEntry);
        if (quiet) return items;
        Log.Info("scan", $"{items.Count} startup entries, {items.Count(i => i.Enabled)} on, " +
                         $"{items.Count(i => i.Scope == StartupScope.AllUsers)} for all users, " +
                         $"{items.Count(i => i.Source == StartupSource.Task)} scheduled tasks");
        return items;
    }

    private static string ApprovedSubKey(StartupSource source) => source switch
    {
        StartupSource.Registry => ApprovedPath + @"\Run",
        StartupSource.Registry32 => ApprovedPath + @"\Run32",
        _ => ApprovedPath + @"\StartupFolder",
    };

    private static RegistryHive HiveOf(StartupScope scope) =>
        scope == StartupScope.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;

    private static byte[]? ReadApproved(StartupScope scope, StartupSource source, string key)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(HiveOf(scope), RegistryView.Registry64);
            using var approved = hive.OpenSubKey(ApprovedSubKey(source));
            return approved?.GetValue(key) as byte[];
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static void ReadRun(List<StartupItem> items, RegistryHive hiveName, RegistryView view, StartupScope scope, StartupSource source)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(hiveName, view);
            using var run = hive.OpenSubKey(RunPath);
            if (run is null) return;
            foreach (var name in run.GetValueNames())
            {
                if (name.Length == 0) continue; // the "(Default)" value is not an app
                var raw = run.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString() ?? "";
                if (raw.Trim().Length == 0) continue;
                items.Add(Describe(name, Environment.ExpandEnvironmentVariables(raw), source, scope, fallbackName: name));
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Warn("scan", $"Could not read {scope} {source}: {ex.GetType().Name}");
        }
    }

    private static void ReadFolder(List<StartupItem> items, string folder, StartupScope scope)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder))
            {
                var fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                var command = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && Shortcut.Read(file) is { } target
                    ? $"\"{target.Path}\" {target.Arguments}".Trim()
                    : $"\"{file}\"";
                items.Add(Describe(fileName, command, StartupSource.StartupFolder, scope,
                    fallbackName: Path.GetFileNameWithoutExtension(file), preferFallback: true));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Log.Warn("scan", $"Could not read the {scope} Startup folder: {ex.GetType().Name}");
        }
    }

    private static StartupItem Describe(string key, string command, StartupSource source, StartupScope scope,
        string fallbackName, bool preferFallback = false, bool? enabled = null)
    {
        var program = Resolve(CommandLine.ProgramPart(command));
        string? description = null, company = null;
        var exists = true;
        if (program is not null && Path.IsPathRooted(program))
        {
            // "Missing" only when the path is certain (quoted, or with a program ending) and its drive is there:
            // an unquoted path with spaces or an unplugged drive must not look like a dead entry.
            var certain = command.TrimStart().StartsWith('"') ||
                          new[] { ".exe", ".com", ".bat", ".cmd", ".lnk" }.Any(e => program.EndsWith(e, StringComparison.OrdinalIgnoreCase));
            var driveThere = Path.GetPathRoot(program) is { Length: > 0 } root && Directory.Exists(root);
            exists = File.Exists(program) || !certain || !driveThere;
            if (exists)
            {
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(program);
                    description = string.IsNullOrWhiteSpace(info.FileDescription) ? null : info.FileDescription.Trim();
                    company = string.IsNullOrWhiteSpace(info.CompanyName) ? null : info.CompanyName.Trim();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }

        return new StartupItem
        {
            Key = key,
            Source = source,
            Scope = scope,
            Name = preferFallback || description is null ? fallbackName : description,
            Command = command,
            FilePath = program,
            Publisher = company,
            FileExists = exists,
            Enabled = enabled ?? ApprovedState.IsEnabled(ReadApproved(scope, source, key)),
            AdminMode = IsAdmin && !Demo,
        };
    }

    /// <summary>A bare "app.exe" is looked up in the Windows folders, like Windows does at start.</summary>
    private static string? Resolve(string? program)
    {
        if (string.IsNullOrWhiteSpace(program) || Path.IsPathRooted(program)) return program;
        foreach (var folder in new[] { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) })
        {
            var candidate = Path.Combine(folder, program);
            if (File.Exists(candidate)) return candidate;
            if (!Path.HasExtension(candidate) && File.Exists(candidate + ".exe")) return candidate + ".exe";
        }
        return program; // not rooted: shown as it is, never called "missing"
    }

    // ---------- Change ----------

    /// <summary>
    /// Turns an entry on or off. The old value goes into the change history FIRST, then the switch is written.
    /// Returns the saved change. Throws <see cref="NeedsAdminException"/> when Windows needs admin rights for it.
    /// </summary>
    public static ChangeRecord SetEnabled(StartupItem item, bool on, ChangeHistory history)
    {
        if (!item.CanChange) throw new NeedsAdminException();

        // Switching an app back is the same as Undo of the last change: the exact old value comes back, and My Changes
        // shows one undone change instead of two changes that cancel each other out.
        if (history.LastOpen(item.Id) is { } last && last.TurnedOn != on)
        {
            Undo(last, history);
            return last;
        }

        if (Demo)
        {
            var demo = new ChangeRecord
            {
                Time = DateTime.UtcNow, ItemId = item.Id, Name = item.Name, TurnedOn = on,
                OldValue = null, NewValue = Convert.ToBase64String(on ? ApprovedState.On() : ApprovedState.Off(DateTime.UtcNow)),
            };
            history.Add(demo);
            ReplaceDemo(item.Id, on);
            return demo;
        }

        if (item.Source == StartupSource.Task) return SetTask(item.Key, item.Id, item.Name, on, history);

        using var hive = RegistryKey.OpenBaseKey(HiveOf(item.Scope), RegistryView.Registry64);
        using var approved = OpenApproved(hive, item.Source);
        var old = approved.GetValue(item.Key) as byte[];
        var value = on ? ApprovedState.On() : ApprovedState.Off(DateTime.UtcNow);
        var change = new ChangeRecord
        {
            Time = DateTime.UtcNow,
            ItemId = item.Id,
            Name = item.Name,
            TurnedOn = on,
            OldValue = old is null ? null : Convert.ToBase64String(old),
            NewValue = Convert.ToBase64String(value),
        };
        history.Add(change);
        try
        {
            approved.SetValue(item.Key, value, RegistryValueKind.Binary);
        }
        catch
        {
            history.Remove(change); // nothing changed, so the history must not list it
            throw;
        }
        Log.Info("change", $"{change.Action}: {item.Scope} {item.Source}"); // no app names in the log
        return change;
    }

    private static ChangeRecord SetTask(string path, string id, string name, bool on, ChangeHistory history)
    {
        var old = ScheduledTasks.IsEnabled(path);
        var change = new ChangeRecord
        {
            Time = DateTime.UtcNow,
            ItemId = id,
            Name = name,
            TurnedOn = on,
            OldValue = TaskSwitch.Value(old),
            NewValue = TaskSwitch.Value(on),
        };
        history.Add(change);
        try
        {
            ScheduledTasks.SetEnabled(path, on);
        }
        catch
        {
            history.Remove(change); // nothing changed, so the history must not list it
            throw;
        }
        Log.Info("change", $"{change.Action}: scheduled task");
        return change;
    }

    /// <summary>The StartupApproved key. Windows refuses write access to the all-users key without admin rights.</summary>
    private static RegistryKey OpenApproved(RegistryKey hive, StartupSource source)
    {
        try
        {
            return hive.CreateSubKey(ApprovedSubKey(source), writable: true);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            throw new NeedsAdminException(ex);
        }
    }

    /// <summary>Puts back the exact value from before a change.</summary>
    public static void Undo(ChangeRecord change, ChangeHistory history)
    {
        var (scope, source, key) = ParseId(change.ItemId);
        if (scope != StartupScope.CurrentUser && !IsAdmin) throw new NeedsAdminException();

        if (Demo)
        {
            history.MarkUndone(change);
            if (change.IsStartLater) ReplaceDemo(change.ItemId, d => d with { StartLaterMinutes = null, Enabled = true });
            else ReplaceDemo(change.ItemId, !change.TurnedOn);
            return;
        }

        if (change.IsStartLater)
        {
            // First the app's own start comes back, then the task goes: the app is never left with no start at all.
            RestoreApproved(scope, source, key, change.OldValue);
            if (change.TaskName is { } task) ScheduledTasks.DeleteOwn("\\" + task);
            history.MarkUndone(change);
            Log.Info("change", "Undo Start Later");
            return;
        }

        if (source == StartupSource.Task)
        {
            var wanted = TaskSwitch.IsOn(change.OldValue);
            ScheduledTasks.SetEnabled(key, wanted);
            if (ScheduledTasks.IsEnabled(key) != wanted) throw new IOException("Task Scheduler did not keep the old state.");
            history.MarkUndone(change);
            Log.Info("change", $"Undo {change.Action}: scheduled task");
            return;
        }

        RestoreApproved(scope, source, key, change.OldValue);
        history.MarkUndone(change);
        Log.Info("change", $"Undo {change.Action}: {scope} {source}");
    }

    /// <summary>Writes back the exact old StartupApproved value (or removes the value when there was none) and reads it back.</summary>
    private static void RestoreApproved(StartupScope scope, StartupSource source, string key, string? oldValue)
    {
        using var hive = RegistryKey.OpenBaseKey(HiveOf(scope), RegistryView.Registry64);
        using var approved = OpenApproved(hive, source);
        if (oldValue is null) approved.DeleteValue(key, throwOnMissingValue: false); // there was no switch before
        else approved.SetValue(key, Convert.FromBase64String(oldValue), RegistryValueKind.Binary);

        // Read it back: Undo is reported as done only when Windows really has the old value again.
        var now = approved.GetValue(key) as byte[];
        var back = oldValue is null ? now is null : now is not null && Convert.ToBase64String(now) == oldValue;
        if (!back) throw new IOException("Windows did not keep the old value.");
    }

    // ---------- Start Later ----------

    /// <summary>
    /// Start Later: saves the old switch value in the change history FIRST, makes the task that starts the app
    /// <paramref name="minutes"/> after sign-in, then turns the app's own start off (the same switch as Turn Off).
    /// If a step fails, the steps before it are taken back, so nothing is left half done.
    /// </summary>
    public static ChangeRecord SetStartLater(StartupItem item, int minutes, ChangeHistory history)
    {
        if (!StartLater.CanStartLater(item) || !StartLater.Choices.Contains(minutes))
            throw new InvalidOperationException("Start Later is not available for this app.");
        var taskName = StartLater.TaskName(item);
        var off = ApprovedState.Off(DateTime.UtcNow);

        if (Demo)
        {
            var demo = new ChangeRecord
            {
                Time = DateTime.UtcNow, ItemId = item.Id, Name = item.Name, TurnedOn = false, OldValue = null,
                NewValue = Convert.ToBase64String(off), Kind = ChangeRecord.StartLaterKind, DelayMinutes = minutes, TaskName = taskName,
            };
            history.Add(demo);
            ReplaceDemo(item.Id, d => d with { StartLaterMinutes = minutes, StartLaterTask = "\\" + taskName });
            return demo;
        }

        using var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using var approved = OpenApproved(hive, item.Source);
        var old = approved.GetValue(item.Key) as byte[];
        var change = new ChangeRecord
        {
            Time = DateTime.UtcNow,
            ItemId = item.Id,
            Name = item.Name,
            TurnedOn = false,
            OldValue = old is null ? null : Convert.ToBase64String(old),
            NewValue = Convert.ToBase64String(off),
            Kind = ChangeRecord.StartLaterKind,
            DelayMinutes = minutes,
            TaskName = taskName,
        };
        history.Add(change);

        try
        {
            ScheduledTasks.CreateStartLater(taskName, item, minutes);
        }
        catch
        {
            history.Remove(change);
            throw;
        }

        try
        {
            approved.SetValue(item.Key, off, RegistryValueKind.Binary);
        }
        catch
        {
            try { ScheduledTasks.DeleteOwn("\\" + taskName); }
            catch (Exception ex) { Log.Error("change", ex); }
            history.Remove(change);
            throw;
        }
        Log.Info("change", $"Start Later ({minutes} min): {item.Source}");
        return change;
    }

    /// <summary>
    /// "Start at Once": takes Start Later back. Normally this is the Undo of the Start Later change. When the change
    /// history does not have it any more, the app's switch is turned on and Sergeant Startup's own task is deleted.
    /// </summary>
    public static void StopStartLater(StartupItem item, ChangeHistory history)
    {
        if (history.LastOpen(item.Id) is { IsStartLater: true } change)
        {
            Undo(change, history);
            return;
        }
        if (Demo)
        {
            ReplaceDemo(item.Id, d => d with { StartLaterMinutes = null, Enabled = true });
            return;
        }
        using (var hive = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
        using (var approved = OpenApproved(hive, item.Source))
            approved.SetValue(item.Key, ApprovedState.On(), RegistryValueKind.Binary);
        if (item.StartLaterTask is { } task) ScheduledTasks.DeleteOwn(task);
        Log.Info("change", "Start Later stopped (no change record)");
    }

    private static (StartupScope Scope, StartupSource Source, string Key) ParseId(string id)
    {
        var parts = id.Split('/', 3);
        if (parts.Length != 3 || !Enum.TryParse<StartupScope>(parts[0], out var scope) || !Enum.TryParse<StartupSource>(parts[1], out var source))
            throw new InvalidDataException("The change history has an entry the program cannot read.");
        return (scope, source, parts[2]);
    }

    private static void ReplaceDemo(string id, bool on) => ReplaceDemo(id, d => d with { Enabled = on });

    private static void ReplaceDemo(string id, Func<StartupItem, StartupItem> change)
    {
        if (_demoItems is null) return;
        var at = _demoItems.FindIndex(i => i.Id == id);
        if (at >= 0) _demoItems[at] = change(_demoItems[at]);
    }
}

/// <summary>
/// Reads (never changes) the Task Scheduler tasks that start a program when someone signs in. Windows' own tasks
/// (the \Microsoft folder) are left out. Folders the user may not read are skipped without admin rights.
/// </summary>
internal static class ScheduledTasks
{
    /// <summary>A task. <see cref="LaterFor"/> is the entry id when it is a Start Later task of Sergeant Startup.</summary>
    public sealed record Found(string Path, string Name, string Command, StartupScope Scope, bool Enabled,
        string? LaterFor = null, int? LaterMinutes = null);

    private const int LogonTrigger = 9;   // TASK_TRIGGER_LOGON
    private const int ExecAction = 0;     // TASK_ACTION_EXEC
    private const int IncludeHidden = 1;  // TASK_ENUM_HIDDEN

    public static List<Found> AtSignIn()
    {
        var found = new List<Found>();
        object? service = null;
        try
        {
            var type = Type.GetTypeFromProgID("Schedule.Service");
            if (type is null) return found;
            service = Activator.CreateInstance(type);
            dynamic scheduler = service!;
            scheduler.Connect();
            ReadFolder(scheduler.GetFolder("\\"), found, depth: 0);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Log.Warn("scan", $"Could not read Task Scheduler: {ex.GetType().Name}");
        }
        finally
        {
            if (service is not null) Marshal.FinalReleaseComObject(service);
        }
        return found;
    }

    private static void ReadFolder(dynamic folder, List<Found> found, int depth)
    {
        string path = folder.Path;
        if (depth > 8 || path.StartsWith("\\Microsoft", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            foreach (dynamic task in folder.GetTasks(IncludeHidden))
            {
                try
                {
                    if (Read(task) is { } item) found.Add(item);
                }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException
                                               or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            }
            foreach (dynamic sub in folder.GetFolders(0))
                ReadFolder(sub, found, depth + 1);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Log.Warn("scan", $"Skipped a Task Scheduler folder: {ex.GetType().Name}");
        }
    }

    private static Found? Read(dynamic task)
    {
        dynamic definition = task.Definition;
        dynamic? logon = null;
        foreach (dynamic trigger in definition.Triggers)
        {
            if ((int)trigger.Type == LogonTrigger) { logon = trigger; break; }
        }
        if (logon is null) return null;

        string? command = null;
        foreach (dynamic action in definition.Actions)
        {
            if ((int)action.Type != ExecAction) continue;
            string program = action.Path ?? "";
            string arguments = action.Arguments ?? "";
            program = Environment.ExpandEnvironmentVariables(program.Trim().Trim('"'));
            if (program.Length == 0) continue;
            command = $"\"{program}\" {Environment.ExpandEnvironmentVariables(arguments)}".Trim();
            break;
        }
        if (command is null) return null;

        // A sign-in trigger with no user name starts for everyone who signs in.
        // A trigger for another user of this PC is not shown (it is not this user's start).
        string user = logon.UserId ?? "";
        if (user.Length > 0 && !IsMe(user)) return null;
        var scope = user.Length == 0 ? StartupScope.AllUsers : StartupScope.CurrentUser;
        bool enabled = task.Enabled; // the switch changes this flag, so it is the state that is shown
        string name = task.Name;
        if (StartLater.IsStartLaterTask(name))
        {
            string? description = definition.RegistrationInfo.Description;
            string? delay = logon.Delay;
            return new Found((string)task.Path, name, command, scope, enabled,
                StartLater.ItemIdFrom(description), StartLater.ParseDelay(delay));
        }
        return new Found((string)task.Path, name, command, scope, enabled);
    }

    private const int CreateOrUpdate = 6;        // TASK_CREATE_OR_UPDATE
    private const int InteractiveToken = 3;      // TASK_LOGON_INTERACTIVE_TOKEN
    private const int IgnoreNewInstance = 2;     // TASK_INSTANCES_IGNORE_NEW
    private const int NormalPriority = 4;        // 4 to 6 = normal priority class (the Task Scheduler default 7 is below normal)

    /// <summary>
    /// Start Later tasks made by 1.1.0 and 1.1.1 started the app at "below normal" priority. This sets Sergeant
    /// Startup's own Start Later tasks to normal priority. Only tasks with its own name are touched; nothing else changes.
    /// </summary>
    public static void FixOwnTaskPriority()
    {
        try
        {
            var fixedCount = WithScheduler(scheduler =>
            {
                var count = 0;
                dynamic folder = scheduler.GetFolder("\\");
                foreach (dynamic task in folder.GetTasks(IncludeHidden))
                {
                    string name = task.Name;
                    if (!StartLater.IsStartLaterTask(name)) continue;
                    dynamic definition = task.Definition;
                    if ((int)definition.Settings.Priority == NormalPriority) continue;
                    definition.Settings.Priority = NormalPriority;
                    folder.RegisterTaskDefinition(name, definition, CreateOrUpdate, null, null, InteractiveToken);
                    count++;
                }
                return count;
            });
            if (fixedCount > 0) Log.Info("change", $"{fixedCount} Start Later task(s) set to normal priority");
        }
        catch (Exception ex) when (ex is IOException or NeedsAdminException or COMException or UnauthorizedAccessException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Log.Warn("change", "Could not check the Start Later tasks: " + ex.GetType().Name);
        }
    }

    /// <summary>
    /// Makes the Start Later task: at the user's own sign-in, after the delay, run the app's own command as the user
    /// (normal rights). The trigger names the user, so Windows allows it without admin rights.
    /// </summary>
    public static void CreateStartLater(string taskName, StartupItem item, int minutes)
    {
        var program = item.FilePath ?? throw new InvalidOperationException("The program file is not known.");
        var arguments = CommandLine.Arguments(item.Command);
        string user;
        using (var me = System.Security.Principal.WindowsIdentity.GetCurrent()) user = me.Name; // in memory only, never logged

        WithScheduler(scheduler =>
        {
            dynamic definition = scheduler.NewTask(0);
            definition.RegistrationInfo.Author = "Sergeant Startup";
            definition.RegistrationInfo.Description = StartLater.Description(item.Id);
            definition.Principal.UserId = user;
            definition.Principal.LogonType = InteractiveToken;
            definition.Principal.RunLevel = 0; // normal rights, never "highest"
            definition.Settings.Enabled = true;
            definition.Settings.DisallowStartIfOnBatteries = false;
            definition.Settings.StopIfGoingOnBatteries = false;
            definition.Settings.ExecutionTimeLimit = "PT0S"; // the app keeps running, like a normal start
            definition.Settings.MultipleInstances = IgnoreNewInstance;
            // Task Scheduler starts programs at "below normal" priority unless told otherwise; the app must run as
            // fast as when Windows starts it.
            definition.Settings.Priority = NormalPriority;
            dynamic trigger = definition.Triggers.Create(LogonTrigger);
            trigger.UserId = user;
            trigger.Delay = StartLater.Delay(minutes);
            dynamic action = definition.Actions.Create(ExecAction);
            action.Path = program;
            if (arguments.Length > 0) action.Arguments = arguments;
            action.WorkingDirectory = System.IO.Path.GetDirectoryName(program) ?? "";
            scheduler.GetFolder("\\").RegisterTaskDefinition(taskName, definition, CreateOrUpdate, null, null, InteractiveToken);
            return true;
        });
    }

    /// <summary>Deletes a Start Later task. Only a task with Sergeant Startup's own name is ever deleted; a missing task is fine.</summary>
    public static void DeleteOwn(string path)
    {
        var name = path.TrimStart('\\');
        if (!StartLater.IsStartLaterTask(name) || name.Contains('\\'))
            throw new InvalidOperationException("Sergeant Startup deletes only its own Start Later tasks.");
        WithScheduler(scheduler =>
        {
            dynamic folder = scheduler.GetFolder("\\");
            try { folder.DeleteTask(name, 0); }
            catch (COMException ex) when (ex.HResult == unchecked((int)0x80070002)) { } // already gone
            return true;
        });
    }

    /// <summary>The task's own on/off state now.</summary>
    public static bool IsEnabled(string path) => WithTask(path, task => (bool)task.Enabled);

    /// <summary>Turns the task on or off (the same as Disable / Enable in Task Scheduler). The task is never deleted.</summary>
    public static void SetEnabled(string path, bool on) => WithTask(path, task => { task.Enabled = on; return true; });

    private static T WithTask<T>(string path, Func<dynamic, T> work) =>
        WithScheduler(scheduler => work(scheduler.GetFolder("\\").GetTask(path)));

    private static T WithScheduler<T>(Func<dynamic, T> work)
    {
        object? service = null;
        try
        {
            var type = Type.GetTypeFromProgID("Schedule.Service") ?? throw new IOException("Task Scheduler is not there.");
            service = Activator.CreateInstance(type);
            dynamic scheduler = service!;
            scheduler.Connect();
            return work(scheduler);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new NeedsAdminException(ex);
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070005))
        {
            throw new NeedsAdminException(ex);
        }
        catch (COMException ex)
        {
            throw new IOException("Task Scheduler did not allow the change.", ex);
        }
        finally
        {
            if (service is not null) Marshal.FinalReleaseComObject(service);
        }
    }

    /// <summary>The task's user can be "name", "PC\\name" or a SID. Compared in memory only, never logged.</summary>
    private static bool IsMe(string user)
    {
        var name = Environment.UserName;
        if (user.Equals(name, StringComparison.OrdinalIgnoreCase) ||
            user.EndsWith("\\" + name, StringComparison.OrdinalIgnoreCase)) return true;
        using var me = System.Security.Principal.WindowsIdentity.GetCurrent();
        return me.User is { } sid && user.Equals(sid.Value, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Reads the target of a .lnk shortcut (read only).</summary>
internal static class Shortcut
{
    public static (string Path, string Arguments)? Read(string file)
    {
        object? shell = null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            shell = Activator.CreateInstance(type);
            dynamic link = ((dynamic)shell!).CreateShortcut(file);
            string path = link.TargetPath ?? "";
            string arguments = link.Arguments ?? "";
            Marshal.FinalReleaseComObject(link);
            return path.Length == 0 ? null : (path, arguments);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return null;
        }
        finally
        {
            if (shell is not null) Marshal.FinalReleaseComObject(shell);
        }
    }
}

/// <summary>Example entries for screenshots and previews (--demo). They are not read from this PC.</summary>
internal static class DemoData
{
    public static List<StartupItem> Items()
    {
        StartupItem Item(string key, string name, string command, string? publisher, StartupScope scope = StartupScope.CurrentUser,
            bool on = true, StartupSource source = StartupSource.Registry) => new()
        {
            Key = key, Name = name, Command = command, FilePath = CommandLine.ProgramPart(command), Publisher = publisher,
            Scope = scope, Source = source, Enabled = on,
        };

        return new List<StartupItem>
        {
            Item("Steam", "Steam", "\"C:\\Program Files (x86)\\Steam\\steam.exe\" -silent", "Valve Corporation"),
            Item("Discord", "Discord", "C:\\Users\\Example\\AppData\\Local\\Discord\\Update.exe --processStart Discord.exe", "Discord Inc."),
            Item("Spotify", "Spotify", "\"C:\\Users\\Example\\AppData\\Roaming\\Spotify\\Spotify.exe\" /minimized", "Spotify AB"),
            Item("EpicGamesLauncher", "Epic Games Launcher", "\"C:\\Program Files (x86)\\Epic Games\\Launcher\\Portal\\Binaries\\Win64\\EpicGamesLauncher.exe\" -silent",
                "Epic Games, Inc.", StartupScope.AllUsers, source: StartupSource.Registry32),
            Item("OneDrive", "OneDrive", "\"C:\\Program Files\\Microsoft OneDrive\\OneDrive.exe\" /background", "Microsoft Corporation")
                with { StartLaterMinutes = 2, StartLaterTask = "\\" + StartLater.TaskPrefix + "OneDrive (demo)" },
            Item("LGHUB", "Logitech G HUB", "\"C:\\Program Files\\LGHUB\\lghub.exe\" --background", "Logitech"),
            Item("Tray Helper", "Tray Helper", "\"C:\\Tools\\TrayHelper\\trayhelper.exe\"", null),
            Item("RtkAudUService", "Realtek Audio", "\"C:\\Windows\\System32\\RtkAudUService64.exe\" -background", "Realtek Semiconductor",
                StartupScope.AllUsers),
            Item("SecurityHealth", "Windows Security", "C:\\Windows\\system32\\SecurityHealthSystray.exe", "Microsoft Corporation",
                StartupScope.AllUsers),
            Item("\\Adobe Acrobat Update Task", "Adobe Acrobat Update Task",
                "\"C:\\Program Files (x86)\\Common Files\\Adobe\\ARM\\1.0\\AdobeARM.exe\"", "Adobe Inc.",
                StartupScope.AllUsers, source: StartupSource.Task),
            Item("com.squirrel.Teams.Teams", "Microsoft Teams", "C:\\Users\\Example\\AppData\\Local\\Microsoft\\Teams\\Update.exe --processStart Teams.exe",
                "Microsoft Corporation", on: false),
        };
    }
}

/// <summary>Windows needs admin rights for this change. The program then offers Admin Mode (the user decides).</summary>
public sealed class NeedsAdminException : InvalidOperationException
{
    public NeedsAdminException(Exception? inner = null) : base("This change needs admin rights.", inner) { }
}
