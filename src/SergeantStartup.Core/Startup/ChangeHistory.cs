using System.Text.Json;
using System.Text.Json.Serialization;

namespace SergeantStartup.Core.Startup;

/// <summary>
/// One change the user made: which entry, the new state, and the exact old value, so Undo can put it back.
/// </summary>
public sealed record ChangeRecord
{
    public required DateTime Time { get; init; }

    public required string ItemId { get; init; }

    public required string Name { get; init; }

    /// <summary>True when the change turned the entry on, false when it turned it off.</summary>
    public required bool TurnedOn { get; init; }

    /// <summary>
    /// The StartupApproved value before the change (Base64), or null when there was none.
    /// For a scheduled task: <see cref="TaskSwitch"/> (the task's own on/off state).
    /// </summary>
    public string? OldValue { get; init; }

    /// <summary>The value the change wrote (Base64).</summary>
    public required string NewValue { get; init; }

    public bool Undone { get; set; }

    /// <summary>Null for a normal on/off change, or <see cref="StartLaterKind"/>.</summary>
    public string? Kind { get; init; }

    /// <summary>Start Later only: the delay in minutes.</summary>
    public int? DelayMinutes { get; init; }

    /// <summary>Start Later only: the name of the task that Sergeant Startup made (Undo deletes only this task).</summary>
    public string? TaskName { get; init; }

    public const string StartLaterKind = "StartLater";

    [JsonIgnore]
    public bool IsStartLater => Kind == StartLaterKind;

    [JsonIgnore]
    public string Action => IsStartLater ? $"Starts {DelayMinutes} min later" : TurnedOn ? "Turned on" : "Turned off";

    /// <summary>What Undo does, in a few words, for the Undo pop-up.</summary>
    [JsonIgnore]
    public string UndoText => IsStartLater ? "starts at sign-in again" : TurnedOn ? "goes back to off" : "goes back to on";
}

/// <summary>
/// The change history (changes.json in the program's own folder). It is the backup for every change: the old
/// value is written here BEFORE the registry is changed. Nothing in it is sent anywhere.
/// </summary>
public sealed class ChangeHistory
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _file;
    private readonly List<ChangeRecord> _changes;

    public ChangeHistory(string file)
    {
        _file = file;
        _changes = Load(file);
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<ChangeRecord> All => _changes.OrderByDescending(c => c.Time).ToList();

    /// <summary>The newest change of an entry that is not undone yet.</summary>
    public ChangeRecord? LastOpen(string itemId) =>
        _changes.Where(c => c.ItemId == itemId && !c.Undone).OrderByDescending(c => c.Time).FirstOrDefault();

    public void Add(ChangeRecord change)
    {
        _changes.Add(change);
        try { Save(); }
        catch { _changes.Remove(change); throw; } // not saved = not done: the caller stops before any change
    }

    /// <summary>Takes out a change that did not happen (Windows refused it after the history was saved).</summary>
    public void Remove(ChangeRecord change)
    {
        if (_changes.Remove(change)) Save();
    }

    public void MarkUndone(ChangeRecord change)
    {
        change.Undone = true;
        Save();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_changes, Options));
        File.Move(temp, _file, overwrite: true);
    }

    private static List<ChangeRecord> Load(string file)
    {
        try
        {
            return File.Exists(file)
                ? JsonSerializer.Deserialize<List<ChangeRecord>>(File.ReadAllText(file), Options) ?? new()
                : new();
        }
        catch (JsonException)
        {
            // A damaged history is kept for a person to look at, and a new one starts.
            File.Copy(file, file + ".damaged", overwrite: true);
            return new();
        }
    }
}

/// <summary>The on/off state of a scheduled task as it is kept in the change history (one byte: 1 = on, 0 = off).</summary>
public static class TaskSwitch
{
    public static string Value(bool on) => Convert.ToBase64String(new[] { on ? (byte)1 : (byte)0 });

    public static bool IsOn(string? value)
    {
        if (value is null) throw new InvalidDataException("The change history has no old state for this task.");
        return Convert.FromBase64String(value) is [1];
    }
}
