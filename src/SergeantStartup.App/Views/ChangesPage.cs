using System.Windows;
using System.Windows.Controls;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;
using SergeantStartup.App.Dialogs;
using SergeantStartup.Core;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.App.Views;

/// <summary>"My Changes": every change, newest first, each with Undo (it puts back the exact old switch value).</summary>
public sealed class ChangesPage : Page
{
    private const string PageInfo =
        "Every change Sergeant Startup made, newest first. Undo puts back the exact setting from before the change. " +
        "The list is saved on your PC only (changes.json in the program's own folder).";

    private readonly StackPanel _list = new();
    private readonly TextBlock _summary = Ui.Text("", 15, "MutedBrush");
    private readonly Button _undoAll;

    public ChangesPage(MainWindow host) : base(host)
    {
        Content.Children.Add(Layout(Ui.Header(Core.Pages.MyChanges, PageInfo, _summary), _list));
        FooterLine.Text = "Undo puts back the setting from before the change.";
        _undoAll = Ui.Button("Undo All", (_, _) => UndoAll(), tooltip: "Puts back every app you changed. You see the list first.");
        FooterButtons.Children.Add(_undoAll);
    }

    public override string Name => Core.Pages.MyChanges;

    public override string Open()
    {
        Build();
        return Host.History.All.Count == 0 ? Sayings.NoChanges : Sayings.Changes;
    }

    private List<ChangeRecord> Undoable() =>
        Host.History.All.Where(c => !c.Undone && Host.History.LastOpen(c.ItemId) == c).ToList();

    private void Build()
    {
        var all = Host.History.All;
        var open = Undoable();
        _summary.Text = all.Count == 0
            ? "No changes yet."
            : $"{(all.Count == 1 ? "1 change" : $"{all.Count} changes")}{(open.Count == 0 ? ", all undone." : ".")}";
        _undoAll.IsEnabled = open.Count > 0;

        _list.Children.Clear();
        if (all.Count == 0)
        {
            _list.Children.Add(Ui.Card(Ui.Text("When you turn an app off or on, it shows here with an Undo button.", 15)));
            return;
        }
        foreach (var change in all) _list.Children.Add(Row(change, open.Contains(change)));
    }

    private Border Row(ChangeRecord change, bool canUndo)
    {
        var title = Ui.Text($"{change.Action}: {change.Name}", 16.5, strong: true);
        var when = Ui.Text(When(change.Time), 13.5, "MutedBrush");
        when.Margin = new Thickness(0, 2, 0, 0);
        var left = new StackPanel();
        left.Children.Add(title);
        left.Children.Add(when);

        UIElement right;
        if (change.Undone)
            right = Ui.Tag("Undone", "MutedBrush", "KhakiTagBrush", "This change was taken back.");
        else if (!canUndo)
            right = Ui.Tag("Replaced", "MutedBrush", "KhakiTagBrush", "A newer change of the same app is above. Undo that one first.");
        else
            right = Ui.Button("Undo", (_, _) => Undo(new[] { change }), tooltip: "Puts back the setting from before this change.");
        ((FrameworkElement)right).VerticalAlignment = VerticalAlignment.Center;
        ((FrameworkElement)right).Margin = new Thickness(16, 0, 0, 0);

        var row = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(left);
        return Ui.Card(row);
    }

    private static string When(DateTime utc)
    {
        var local = utc.ToLocalTime();
        var day = local.Date == DateTime.Today ? "Today" : local.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : local.ToString("d MMM yyyy");
        return $"{day}, {local:HH:mm}";
    }

    private void UndoAll() => Undo(Undoable());

    private void Undo(IReadOnlyList<ChangeRecord> changes)
    {
        if (changes.Count == 0) return;
        var list = string.Join("\n", changes.Select(c => $"•  {c.Name} ({(c.TurnedOn ? "goes back to off" : "goes back to on")})"));
        var title = changes.Count == 1 ? "Undo this change?" : $"Undo {changes.Count} changes?";
        Log.Info("undo", $"Undo clicked for {changes.Count} change(s)");
        if (Dialog.Ask(Host, title, list, "Undo", "Cancel") != 0) return;

        var done = new List<string>();
        var failed = new List<string>();
        var needAdmin = new List<string>();
        foreach (var change in changes)
        {
            try
            {
                StartupService.Undo(change, Host.History);
                done.Add(change.Name);
            }
            catch (NeedsAdminException)
            {
                needAdmin.Add(change.Name);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException
                                           or System.IO.IOException or System.IO.InvalidDataException or InvalidOperationException)
            {
                Log.Error("undo", ex);
                failed.Add(change.Name);
            }
        }

        Build();
        Host.RefreshApps();
        Host.Say(Sayings.Undone);
        var text = done.Count == 0 ? "" : $"Put back: {string.Join(", ", done)}. The old setting is back.";
        if (failed.Count > 0)
            text += (text.Length > 0 ? "\n\n" : "") + $"Windows did not allow the change for: {string.Join(", ", failed)}.";
        if (done.Count > 0 || failed.Count > 0)
            Dialog.Message(Host, done.Count > 0 ? "Done" : "Nothing changed", text);
        if (needAdmin.Count > 0)
            AdminMode.Offer(Host, $"Undo for {string.Join(", ", needAdmin)} needs admin rights. Nothing was changed for " +
                                  $"{(needAdmin.Count == 1 ? "it" : "them")}.");
    }
}
