using System.Windows;
using System.Windows.Controls;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;
using SergeantStartup.App.Dialogs;
using SergeantStartup.Core;
using SergeantStartup.Core.Advice;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.App.Views;

/// <summary>
/// "Startup Apps": every app that starts with Windows, the Sergeant's verdict and boot cost for each, and one
/// button to turn it off or on. "Show Details" shows the command and where it starts from (dive deeper).
/// </summary>
public sealed class AppsPage : Page
{
    private const string PageInfo =
        "These apps start by themselves when you sign in to Windows, and each one makes the start a bit slower. " +
        "Turning an app off does not delete it: it still opens when you click it, and you can turn it on again at any time " +
        "(Undo is on My Changes). This is the same switch as Task Manager > Startup apps.";

    private AppCatalog _catalog;
    private readonly StackPanel _list = new();
    private readonly TextBlock _summary = Ui.Text("", 15, "MutedBrush");
    private readonly Button _turnOffSuggested;
    private readonly Button _changeSelected;
    private readonly HashSet<string> _selected = new();
    private bool _demoTicked;
    private readonly Button _details;
    private readonly SeenList _seen;
    private readonly HashSet<string> _newThisSession = new();
    private bool _showDetails;

    /// <summary>True when the last scan found apps that are new since the last visit (that news beats the greeting).</summary>
    public bool FoundNew { get; private set; }
    private List<RatedItem> _items = new();

    public AppsPage(MainWindow host, AppCatalog catalog) : base(host)
    {
        _catalog = catalog;
        _seen = new SeenList(StartupService.Demo
            ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sergeant-startup-demo-seen-" + Environment.ProcessId + ".json")
            : System.IO.Path.Combine(AppData.Folder, "seen.json"));
        _details = Ui.Button("Show Details", (_, _) => ToggleDetails(), "GhostButton",
            "Shows each app's command and where Windows starts it from.");
        _details.Margin = new Thickness(0, 6, 0, 0);
        _details.HorizontalAlignment = HorizontalAlignment.Left;

        var learn = Ui.Button("Learn the Enemy", (_, _) => LearnTheEnemy(), "GhostButton",
            "Downloads the newest app list from GitHub, so Sergeant Startup knows more apps. Asks before it goes Online.");
        learn.Margin = new Thickness(10, 6, 0, 0);
        var learnInfo = Ui.Info("Learn the Enemy downloads the newest list of known apps (what each app does and how much it " +
                                "slows the start) from Sergeant Startup's GitHub page. It sends nothing: not your app list, not " +
                                "your PC name. For an app that is still unknown, click Look It Up on its row.");
        learnInfo.VerticalAlignment = VerticalAlignment.Bottom;
        learnInfo.Margin = new Thickness(4, 0, 0, 6);
        var buttons = new WrapPanel();
        buttons.Children.Add(_details);
        buttons.Children.Add(learn);
        buttons.Children.Add(learnInfo);
        var header = Ui.Header(Core.Pages.StartupApps, PageInfo, _summary);
        header.Children.Add(buttons);
        Content.Children.Add(Layout(header, _list));

        FooterLine.Text = "Tick apps to change several at once.";
        _turnOffSuggested = Ui.Button("Turn Off Suggested", (_, _) => TurnOffSuggested(), "PrimaryButton",
            "Turns off every app marked NOT NEEDED. You see the list first.");
        _changeSelected = Ui.Button("Change Selected", (_, _) => ChangeSelected(), "PrimaryButton");
        _changeSelected.Visibility = Visibility.Collapsed;
        FooterButtons.Children.Add(Ui.Button("Scan Again", (_, _) => Host.Say(Refresh()), tooltip: "Reads the list of startup apps again."));
        FooterButtons.Children.Add(_changeSelected);
        FooterButtons.Children.Add(_turnOffSuggested);
    }

    public override string Name => Core.Pages.StartupApps;

    public override string Open() => Refresh();

    /// <summary>Reads the list again and returns what the Sergeant says about it.</summary>
    public string Refresh()
    {
        try
        {
            _items = StartupService.Scan()
                .Select(i => new RatedItem(i with { Name = _catalog.KnownName(i) ?? i.Name }, _catalog.Rate(i)))
                .ToList();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Error("scan", ex);
            _items = new();
        }
        _items = Order.Sort(_items).ToList();

        // "New" = added to the start since the last visit. The tags stay until the program closes.
        var items = _items.Select(r => r.Item).ToList();
        var news = StartupService.Demo ? DemoNew(items) : _seen.NewOnes(items);
        if (StartupService.Demo && !_demoTicked)
        {
            // Screenshots show the bulk button: two example apps are ticked.
            _demoTicked = true;
            _selected.UnionWith(items.Where(i => i.Key is "Steam" or "Spotify").Select(i => i.Id));
        }
        var fresh = news.Count(id => _newThisSession.Add(id));
        FoundNew = fresh > 0;
        _seen.Remember(items);
        if (fresh > 0) Log.Info("scan", $"{fresh} new startup entries since the last visit");

        Build();
        if (fresh > 0) return Sayings.NewRecruits(fresh);
        var suggested = _items.Count(r => r.IsSuggested);
        return Sayings.ForApps(suggested, _items.Count(r => r.Item.Enabled));
    }

    /// <summary>Screenshots show one "New" tag, on the example app that is not on the advice list.</summary>
    private static IReadOnlySet<string> DemoNew(IEnumerable<StartupItem> items) =>
        items.Where(i => i.Key == "Tray Helper").Select(i => i.Id).ToHashSet();

    private async void LearnTheEnemy()
    {
        if (!Network.Enabled)
        {
            if (Dialog.Ask(Host, "Go Online?", "Learn the Enemy downloads the newest app list from GitHub. It sends nothing " +
                                               "about your PC or your apps.\n\n" + Network.Explanation,
                    "Go Online and Learn", "Cancel") != 0) return;
            Network.SetEnabled(true);
        }

        var before = _items.Count(r => !r.Advice.Known && r.Item.FileExists);
        try
        {
            Host.Cursor = System.Windows.Input.Cursors.Wait;
            var newer = await AppList.DownloadNewerAsync(_catalog);
            Host.Cursor = null;
            if (newer is null)
            {
                Dialog.Message(Host, "The list is up to date",
                    $"Sergeant Startup already has the newest app list ({_catalog.Count} apps)." +
                    (before > 0 ? " For an app that is still unknown, click Look It Up on its row." : ""));
                return;
            }
            var oldCount = _catalog.Count;
            _catalog = newer;
            Host.Say(Refresh());
            var after = _items.Count(r => !r.Advice.Known && r.Item.FileExists);
            Dialog.Message(Host, "Sergeant Startup learned new apps",
                $"The app list now has {newer.Count} apps ({Math.Max(0, newer.Count - oldCount)} new). " +
                $"Unknown apps on this PC: {before} before, {after} now.");
        }
        catch (UpdateException ex)
        {
            Dialog.Message(Host, "Learn the Enemy did not work", ex.Message);
        }
        finally
        {
            Host.Cursor = null;
        }
    }

    private void LookUp(StartupItem item)
    {
        var query = Uri.EscapeDataString($"\"{item.FileName}\" {item.Name} startup what is it");
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://duckduckgo.com/?q=" + query) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Dialog.Message(Host, "The browser did not open", "Search the web for: " + item.Name);
        }
    }

    private void ToggleDetails()
    {
        _showDetails = !_showDetails;
        _details.Content = _showDetails ? "Hide Details" : "Show Details";
        Build();
    }

    private void Build()
    {
        _summary.Text = Order.Summary(_items, _items.Count(r => _newThisSession.Contains(r.Item.Id)));
        var suggested = _items.Count(r => r.IsSuggested);
        _turnOffSuggested.Content = suggested > 0 ? $"Turn Off Suggested ({suggested})" : "Turn Off Suggested";
        _turnOffSuggested.IsEnabled = suggested > 0;
        _turnOffSuggested.ToolTip = suggested > 0
            ? "Turns off every app marked NOT NEEDED. You see the list first."
            : "Nothing to turn off: no app here is marked NOT NEEDED.";
        _selected.IntersectWith(_items.Where(r => r.Item.CanSwitch).Select(r => r.Item.Id));
        UpdateSelection();

        _list.Children.Clear();
        if (_items.Count == 0)
        {
            _list.Children.Add(Ui.Card(Ui.Text("No apps start with Windows for your account. Nothing to do here.", 15)));
            return;
        }

        var offHeaderAdded = false;
        foreach (var rated in _items)
        {
            if (!rated.Item.Enabled && !offHeaderAdded)
            {
                var label = Ui.Title("Turned Off", 16, "MutedBrush");
                label.Margin = new Thickness(0, 12, 0, 8);
                label.ToolTip = "These apps do not start with Windows now. They still open when you click them.";
                _list.Children.Add(label);
                offHeaderAdded = true;
            }
            _list.Children.Add(Row(rated));
        }
    }

    private Border Row(RatedItem rated)
    {
        var item = rated.Item;
        var advice = rated.Advice;

        var name = Ui.Text(item.Name, 17, strong: true);
        var about = Ui.Text(string.Join("  ·  ", new[] { item.Publisher, advice.Kind }.Where(s => !string.IsNullOrWhiteSpace(s))), 13.5, "MutedBrush");
        about.Margin = new Thickness(0, 1, 0, 8);

        var tags = new WrapPanel();
        if (_newThisSession.Contains(item.Id))
            tags.Children.Add(Ui.Tag("New", "AccentBrush", "OkTagBrush",
                "This app added itself to the start of Windows since you last opened Sergeant Startup. " +
                "If you did not install anything new, take a closer look at it."));
        tags.Children.Add(VerdictTag(advice, item));
        tags.Children.Add(ImpactTag(advice.Impact));
        if (item.Source == StartupSource.Task)
            tags.Children.Add(Ui.Tag("Scheduled task", "KhakiBrush", "KhakiTagBrush",
                "This app starts through Task Scheduler when you sign in, so Task Manager does not list it. Turning it off " +
                "disables the task, the same as Disable in Task Scheduler. The task is never deleted, and Undo turns it on again."));
        if (!item.CanChange)
            tags.Children.Add(Ui.Tag("Needs admin", "KhakiBrush", "KhakiTagBrush",
                "This app starts for every user of this PC, so changing it needs admin rights. Click the button and " +
                "Sergeant Startup explains Admin Mode first. Nothing changes until you allow it."));
        if (!advice.Known && item.FileExists)
        {
            var look = Ui.Button("Look It Up", (_, _) => LookUp(item), "GhostButton",
                "Opens a web search for this app in your browser, so you can see what it is. Only the app's name goes to the search page.");
            look.Padding = new Thickness(8, 1, 8, 1);
            look.FontSize = 11;
            look.Margin = new Thickness(0, 0, 6, 6);
            tags.Children.Add(look);
        }
        if (item.StartLaterMinutes is { } later)
            tags.Children.Add(Ui.Tag($"Starts {later} min late", "AccentBrush", "OkTagBrush",
                $"Start Later is on: this app starts {later} {(later == 1 ? "minute" : "minutes")} after you sign in, so the " +
                "PC is ready sooner. A Task Scheduler task of Sergeant Startup starts it. Click Start at Once to change it back."));
        else if (StartLater.CanStartLater(item) && advice.Verdict != Verdict.TurnOff)
        {
            var startLater = Ui.Button("Start Later", (_, _) => AskStartLater(rated), "GhostButton",
                "Starts this app 1 or 2 minutes after sign-in instead of at once, so the PC is ready sooner. You see what changes first.");
            startLater.Padding = new Thickness(8, 1, 8, 1);
            startLater.FontSize = 11;
            startLater.Margin = new Thickness(0, 0, 6, 6);
            tags.Children.Add(startLater);
        }
        if (!item.FileExists)
            tags.Children.Add(Ui.Tag("Program missing", "WarnBrush", "WarnTagBrush",
                "The program file is not on this PC any more, so this entry does nothing at start."));

        var left = new StackPanel();
        left.Children.Add(name);
        left.Children.Add(about);
        left.Children.Add(tags);
        if (_showDetails)
        {
            var why = Ui.Text(advice.Why, 13.5);
            why.Margin = new Thickness(0, 4, 0, 6);
            left.Children.Add(why);
            left.Children.Add(Detail("Command", item.Command));
            left.Children.Add(Detail("Starts from", Where(item)));
        }
        else
        {
            name.ToolTip = advice.Why;
        }

        // On/off switch like on a phone: right = starts with Windows, left = does not. A click asks first.
        // An app on Start Later has "Start at Once" instead (it does start, only later).
        FrameworkElement action = item.StartLaterMinutes is not null
            ? Ui.Button("Start at Once", (_, _) => AskStartAtOnce(rated), tooltip:
                "Takes Start Later back: the app starts at sign-in again, and Sergeant Startup deletes its own task. You confirm first.")
            : item.CanChange
            ? Ui.Switch(item.Enabled, (_, _) => Change(new[] { rated }, on: !item.Enabled),
                item.Enabled ? "On: it starts with Windows. Click to turn it off (you confirm first)."
                             : "Off: it does not start with Windows. Click to turn it on again (you confirm first).")
            : Ui.Switch(item.Enabled, (_, _) => AdminMode.Offer(Host, $"{item.Name} starts for every user of this PC."),
                "Needs admin rights. Click to see how Admin Mode works. Nothing changes without your OK.");
        action.Margin = new Thickness(16, 0, 0, 0);
        action.VerticalAlignment = VerticalAlignment.Center;

        var row = new DockPanel();
        DockPanel.SetDock(action, Dock.Right);
        row.Children.Add(action);
        // A fixed-width column keeps every app name in line, with or without a tick box.
        var tickColumn = new Border { Width = 34, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(tickColumn, Dock.Left);
        row.Children.Add(tickColumn);
        if (item.CanSwitch)
        {
            // Tick boxes for bulk changes: tick several apps, then one button changes them all (after the confirm pop-up).
            var tick = new CheckBox
            {
                IsChecked = _selected.Contains(item.Id),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                ToolTip = $"Tick to {(item.Enabled ? "turn off" : "turn on")} several apps at once with the button at the bottom.",
            };
            tick.Checked += (_, _) => { _selected.Add(item.Id); UpdateSelection(); };
            tick.Unchecked += (_, _) => { _selected.Remove(item.Id); UpdateSelection(); };
            tickColumn.Child = tick;
        }
        row.Children.Add(left);

        var card = Ui.Card(row);
        if (!item.Enabled) card.Opacity = 0.82;
        return card;
    }

    private static TextBlock Detail(string label, string value)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 0, 0, 2) };
        text.Inlines.Add(new System.Windows.Documents.Run(label + ": ") { FontFamily = Ui.Font("BodyStrongFont") });
        text.Inlines.Add(new System.Windows.Documents.Run(value));
        return text.Color(TextBlock.ForegroundProperty, "MutedBrush");
    }

    private static string Where(StartupItem item)
    {
        var who = item.Scope == StartupScope.CurrentUser ? "your account" : "all users";
        return item.Source switch
        {
            StartupSource.StartupFolder => $"Startup folder ({who})",
            StartupSource.Task => $"Task Scheduler, task \"{item.Key}\" ({who})",
            StartupSource.Registry32 => $"Registry, 32-bit Run list ({who})",
            _ => $"Registry, Run list ({who})",
        };
    }

    private static Border VerdictTag(AppAdvice advice, StartupItem item) => advice.Verdict switch
    {
        Verdict.TurnOff => Ui.Tag(item.Enabled ? "Not needed" : "Off is fine", "BadBrush", "BadTagBrush",
            advice.Why + " The app still opens when you click it."),
        Verdict.Keep => Ui.Tag("Keep", "OkBrush", "OkTagBrush", advice.Why),
        _ => Ui.Tag("Your call", "WarnBrush", "WarnTagBrush", advice.Why),
    };

    private static Border ImpactTag(Impact impact)
    {
        const string about = "How much this app slows the start of Windows. It is an estimate from Sergeant Startup's app list, " +
                             "not a measurement on your PC.";
        return impact switch
        {
            Impact.High => Ui.Tag("Slows start: high", "BadBrush", "KhakiTagBrush", "High: " + about),
            Impact.Medium => Ui.Tag("Slows start: medium", "WarnBrush", "KhakiTagBrush", "Medium: " + about),
            Impact.Low => Ui.Tag("Slows start: low", "OkBrush", "KhakiTagBrush", "Low: " + about),
            _ => Ui.Tag("Slows start: not rated", "MutedBrush", "KhakiTagBrush", "This app is not on the list, so there is no estimate. " + about),
        };
    }

    private List<RatedItem> Selected(bool enabled) =>
        _items.Where(r => _selected.Contains(r.Item.Id) && r.Item.Enabled == enabled).ToList();

    /// <summary>The bottom button follows the ticks: "Turn Off Selected (n)" or "Turn On Selected (n)".</summary>
    private void UpdateSelection()
    {
        var on = Selected(enabled: true).Count;
        var off = Selected(enabled: false).Count;
        _changeSelected.Visibility = on + off > 0 ? Visibility.Visible : Visibility.Collapsed;
        _changeSelected.Content = on > 0 ? $"Turn Off Selected ({on})" : $"Turn On Selected ({off})";
        _changeSelected.ToolTip = on > 0 && off > 0
            ? "Turns off the ticked apps that are on. Tick only turned-off apps to turn them on."
            : "Changes the ticked apps. You see the list first.";
    }

    private void ChangeSelected()
    {
        var on = Selected(enabled: true);
        if (on.Count > 0) Change(on, on: false);
        else Change(Selected(enabled: false), on: true);
    }

    private void TurnOffSuggested() => Change(_items.Where(r => r.IsSuggested).ToList(), on: false);

    /// <summary>Start Later: the pop-up says what changes and offers 1 or 2 minutes; then an OK pop-up says what happened.</summary>
    private void AskStartLater(RatedItem rated)
    {
        var item = rated.Item;
        var answer = Dialog.AskLogged(Host, $"Start {item.Name} later?", "Start an app later?",
            StartLaterText(item.Name),
            "1 Minute Later", "2 Minutes Later", "Cancel");
        if (answer is not (0 or 1)) return;
        var minutes = StartLater.Choices[answer];
        try
        {
            StartupService.SetStartLater(item, minutes, Host.History);
            Refresh();
            Host.Say(Sayings.StartLaterSet);
            Dialog.Message(Host, "Done",
                $"{item.Name} now starts {minutes} {(minutes == 1 ? "minute" : "minutes")} after you sign in. Task Manager shows it as " +
                "Disabled, because the task starts it now. To change it back, click Start at Once on its row.");
        }
        catch (NeedsAdminException)
        {
            AdminMode.Offer(Host, $"Windows did not let Sergeant Startup make the Start Later task for {item.Name}. Nothing was changed.");
        }
        catch (Exception ex)
        {
            Log.Error("change", ex);
            Refresh();
            Dialog.Message(Host, "Nothing changed", $"Windows did not allow Start Later for {item.Name}. Nothing was changed.");
        }
    }

    /// <summary>The Start Later question: what changes, and how to take it back.</summary>
    internal static string StartLaterText(string name) =>
        $"{name} will start 1 or 2 minutes after you sign in, not at once. Windows gets ready sooner, and the app " +
        "still starts by itself.\n\nWhat changes:\n" +
        $"•  {name} is turned off in the start list (the same switch as Task Manager).\n" +
        "•  A new Task Scheduler task \"Sergeant Startup - Start Later\" starts it after the delay.\n\n" +
        "Nothing is deleted. Start at Once (or Undo on My Changes) puts it back as it was.";

    private void AskStartAtOnce(RatedItem rated)
    {
        var item = rated.Item;
        if (Dialog.AskLogged(Host, $"Start {item.Name} at once again?", "Start an app at once again?",
                $"{item.Name} will start right at sign-in again, and Sergeant Startup deletes its own Start Later task for it.",
                "Start at Once", "Cancel") != 0) return;
        try
        {
            StartupService.StopStartLater(item, Host.History);
            Refresh();
            Host.Say(Sayings.StartAtOnce);
            Dialog.Message(Host, "Done", $"{item.Name} starts right at sign-in again. The Start Later task is gone.");
        }
        catch (NeedsAdminException)
        {
            AdminMode.Offer(Host, $"Windows locks the Start Later task for {item.Name}. Nothing was changed.");
        }
        catch (Exception ex)
        {
            Log.Error("change", ex);
            Refresh();
            Dialog.Message(Host, "Nothing changed", $"Windows did not allow the change for {item.Name}.");
        }
    }

    /// <summary>Asks first (the pop-up lists every change), changes, then says what happened in an OK pop-up.</summary>
    private void Change(IReadOnlyList<RatedItem> items, bool on)
    {
        items = items.Where(r => r.Item.CanSwitch && r.Item.Enabled != on).ToList();
        if (items.Count == 0) return;

        var list = string.Join("\n", items.Select(r => "•  " + r.Item.Name));
        var title = on
            ? (items.Count == 1 ? $"Turn on {items[0].Item.Name}?" : $"Turn on {items.Count} apps?")
            : (items.Count == 1 ? $"Turn off {items[0].Item.Name}?" : $"Turn off {items.Count} apps?");
        var text = on
            ? $"{list}\n\nIt will start with Windows again from the next sign-in."
            : $"{list}\n\nIt will not start with Windows any more. It still opens when you click it. Undo is on My Changes.";
        if (items.Any(r => r.Item.Source == StartupSource.Task))
            text += on
                ? "\n\nA scheduled task is turned on again in Task Scheduler."
                : "\n\nA scheduled task is disabled in Task Scheduler. It is not deleted.";
        var logTitle = $"{(on ? "Turn on" : "Turn off")} {items.Count} app(s)?";
        if (Dialog.AskLogged(Host, title, logTitle, text, on ? "Turn On" : "Turn Off", "Cancel") != 0) return;

        var done = new List<string>();
        var failed = new List<string>();
        var needAdmin = new List<string>();
        foreach (var rated in items)
        {
            try
            {
                StartupService.SetEnabled(rated.Item, on, Host.History);
                done.Add(rated.Item.Name);
            }
            catch (NeedsAdminException ex)
            {
                Log.Warn("change", $"Needs admin: {ex.InnerException?.GetType().Name}");
                needAdmin.Add(rated.Item.Name);
            }
            catch (Exception ex)
            {
                // One app that fails must not stop the others or hide what was already done.
                Log.Error("change", ex);
                failed.Add(rated.Item.Name);
            }
        }

        foreach (var r in items) _selected.Remove(r.Item.Id);
        Refresh();
        Host.Say(on ? Sayings.TurnedOn : Sayings.TurnedOff(done.Count));
        var result = done.Count == 0 ? "" : on
            ? $"Turned on: {string.Join(", ", done)}. {(done.Count == 1 ? "It starts" : "They start")} with Windows again from the next sign-in."
            : $"Turned off: {string.Join(", ", done)}. {(done.Count == 1 ? "It does" : "They do")} not start with Windows any more. " +
              $"If {(done.Count == 1 ? "it is" : "one is")} open now, it keeps running until you close it or restart the PC. To change it back, flip the switch again.";
        if (failed.Count > 0)
            result += (result.Length > 0 ? "\n\n" : "") + $"Windows did not allow the change for: {string.Join(", ", failed)}. Nothing was changed for {(failed.Count == 1 ? "it" : "them")}.";
        if (done.Count > 0 || failed.Count > 0)
            Dialog.Message(Host, done.Count > 0 ? "Done" : "Nothing changed", result);
        if (needAdmin.Count > 0)
            AdminMode.Offer(Host, $"Windows locks {string.Join(", ", needAdmin)}. Nothing was changed for " +
                                  $"{(needAdmin.Count == 1 ? "it" : "them")}.");
    }
}
