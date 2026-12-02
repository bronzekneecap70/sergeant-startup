using System.Windows;
using System.Windows.Controls;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;
using SergeantStartup.Core;
using SergeantStartup.Core.Boot;

namespace SergeantStartup.App.Views;

/// <summary>
/// "Boot Timer": how long Windows takes to start, as Windows itself measured it, before and after the user's last
/// change. Read only: it reads Windows' own start-time log and changes nothing.
/// </summary>
public sealed class BootPage : Page
{
    private const string PageInfo =
        "Windows measures every start itself and writes the time in its own log. Sergeant Startup reads that log " +
        "(it changes nothing) and compares the usual start time before your last change with the time after it. " +
        "The time counts until the PC is ready to use, so startup apps are in it. For a fair test, use Restart, not " +
        "Shut down: with Fast Startup, Windows may not measure a power-on.";

    private readonly StackPanel _list = new();
    private readonly TextBlock _summary = Ui.Text("", 15, "MutedBrush");
    private BootTimer.ReadResult _result = BootTimer.ReadResult.Ok;

    public BootPage(MainWindow host) : base(host)
    {
        Content.Children.Add(Layout(Ui.Header(Pages.BootTimer, PageInfo, _summary), _list));
        FooterLine.Text = "Restart the PC to get a new start time.";
        FooterButtons.Children.Add(Ui.Button("Read Again", (_, _) => Host.Say(Open()),
            tooltip: "Reads Windows' start-time log again."));
    }

    public override string Name => Pages.BootTimer;

    public override string Open()
    {
        _result = BootTimer.ReadAndSave();
        var comparison = Build();
        if (_result == BootTimer.ReadResult.NeedsAdmin && BootTimer.History.All.Count == 0) return Sayings.BootLocked;
        return Sayings.ForBoot(comparison.Saved, BootTimer.History.All.Count > 0);
    }

    /// <summary>The newest change that is still in place: the line between "before" and "after".</summary>
    private DateTime? LastChange() =>
        Host.History.All.Where(c => !c.Undone).Select(c => (DateTime?)c.Time).FirstOrDefault();

    private BootComparison Build()
    {
        var boots = BootTimer.History.All;
        var lastChange = LastChange();
        var comparison = BootReport.Compare(boots, lastChange);
        _summary.Text = BootReport.Summary(comparison);
        _list.Children.Clear();

        if (_result == BootTimer.ReadResult.NeedsAdmin)
            _list.Children.Add(LockedCard(boots.Count > 0));
        else if (_result == BootTimer.ReadResult.NoLog && boots.Count == 0)
            _list.Children.Add(Ui.Card(Ui.Text("Windows has no start-time log on this PC, so there is nothing to show.", 15)));

        if (boots.Count == 0)
        {
            if (_result == BootTimer.ReadResult.Ok)
                _list.Children.Add(Ui.Card(Ui.Text("Windows has not written a start time yet. Restart the PC, wait a few minutes, " +
                                                   "then click Read Again.", 15)));
            return comparison;
        }

        _list.Children.Add(CompareCard(comparison));

        var label = Ui.Title("Last Starts", 16, "MutedBrush");
        label.Margin = new Thickness(0, 14, 0, 8);
        _list.Children.Add(label);
        var longest = boots.Take(10).Max(b => b.TotalSeconds);
        foreach (var boot in boots.Take(10)) _list.Children.Add(BootRow(boot, longest, lastChange));
        return comparison;
    }

    private Border LockedCard(bool hasOld)
    {
        var text = Ui.Text(hasOld
            ? "Windows locked its start-time log, so the newest starts are not here. Admin Mode can read it (read only)."
            : "Windows keeps its start-time log locked on this PC. Admin Mode can read it. Sergeant Startup only reads it and keeps a copy of the times, so later the page works without admin rights.", 15);
        var button = Ui.Button("Restart in Admin Mode", (_, _) => AdminMode.Offer(Host,
            "Windows keeps its start-time log locked. Admin Mode lets Sergeant Startup read it. It only reads it."), "PrimaryButton");
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(0, 10, 0, 0);
        var stack = new StackPanel();
        stack.Children.Add(text);
        stack.Children.Add(button);
        var card = Ui.Card(stack);
        card.Margin = new Thickness(0, 0, 0, 10);
        return card;
    }

    private static Border CompareCard(BootComparison c)
    {
        var grid = new WrapPanel();
        grid.Children.Add(Number(c.ChangeTime is null ? "Usual start" : "Before your last change", c.Before, c.BeforeCount,
            "The middle value of up to 5 starts before your last change. One slow start (for example after a Windows update) does not count much."));
        if (c.ChangeTime is not null)
            grid.Children.Add(Number("After your last change", c.After, c.AfterCount,
                "The middle value of up to 5 starts after your last change."));
        if (c.Saved is { } saved && Math.Abs(saved) >= 1)
        {
            var word = saved > 0 ? "Good" : "Bad";
            var tag = Ui.Tag($"{word}: {(saved > 0 ? "faster" : "slower")} by {BootReport.Seconds(saved)}",
                saved > 0 ? "OkBrush" : "BadBrush", saved > 0 ? "OkTagBrush" : "BadTagBrush",
                saved > 0
                    ? "The usual start after your changes is shorter than before them."
                    : "The usual start after your changes is longer than before. A Windows update or a new app can also do this.");
            tag.VerticalAlignment = VerticalAlignment.Center;
            tag.Margin = new Thickness(0, 8, 0, 0);
            grid.Children.Add(tag);
        }
        return Ui.Card(grid);
    }

    private static StackPanel Number(string title, double? seconds, int count, string tooltip)
    {
        var box = new StackPanel { Margin = new Thickness(0, 0, 40, 4), MinWidth = 170, ToolTip = tooltip };
        box.Children.Add(Ui.Text(title, 13.5, "MutedBrush", strong: true));
        box.Children.Add(Ui.Title(seconds is { } s ? BootReport.Seconds(s) : "Restart to see", seconds is null ? 20 : 34,
            seconds is null ? "MutedBrush" : "TextBrush"));
        box.Children.Add(Ui.Text(count == 0 ? "No start yet" : count == 1 ? "From 1 start" : $"From {count} starts", 12.5, "MutedBrush"));
        return box;
    }

    private static Border BootRow(BootRecord boot, double longest, DateTime? lastChange)
    {
        var local = boot.Time.ToLocalTime();
        var day = local.Date == DateTime.Today ? "Today" : local.Date == DateTime.Today.AddDays(-1) ? "Yesterday" : local.ToString("d MMM");
        var when = Ui.Text($"{day}, {local:HH:mm}", 14);
        when.Width = 130;
        when.VerticalAlignment = VerticalAlignment.Center;

        var after = lastChange is { } change && boot.Time > change;
        var bar = new Border
        {
            Height = 14,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        }.Color(Border.BackgroundProperty, after ? "AccentBrush" : "KhakiBrush");
        var track = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        track.Children.Add(bar);
        track.SizeChanged += (_, e) => bar.Width = Math.Max(4, e.NewSize.Width * boot.TotalSeconds / Math.Max(1, longest));

        var seconds = Ui.Text(BootReport.Seconds(boot.TotalSeconds), 15, strong: true);
        seconds.Width = 90;
        seconds.TextAlignment = TextAlignment.Right;
        seconds.VerticalAlignment = VerticalAlignment.Center;

        var row = new DockPanel { ToolTip =
            $"Until the desktop showed: {BootReport.Seconds(boot.MainMs / 1000.0)}. After that, until the PC was ready " +
            $"(startup apps load here): {BootReport.Seconds(boot.PostMs / 1000.0)}." +
            (after ? " This start was after your last change." : "") };
        DockPanel.SetDock(when, Dock.Left);
        DockPanel.SetDock(seconds, Dock.Right);
        row.Children.Add(when);
        row.Children.Add(seconds);
        row.Children.Add(track);
        var card = Ui.Card(row, new Thickness(16, 10, 16, 10));
        return card;
    }
}
