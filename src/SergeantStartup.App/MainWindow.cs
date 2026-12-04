using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;
using SergeantStartup.App.Views;
using SergeantStartup.App.Dialogs;
using SergeantStartup.Core;
using SergeantStartup.Core.Advice;
using SergeantStartup.Core.Startup;

namespace SergeantStartup.App;

/// <summary>
/// The main window, in the family layout: the name at the top left with Online/Offline and the gear next to it,
/// the page tabs, the page in the middle, the Sergeant in his own column at the bottom right, and a footer with the
/// page's buttons. In a tall or narrow window the sidebar turns into a top bar.
/// </summary>
public sealed partial class MainWindow : Window
{
    private const double WideLayoutMinWidth = 1150;

    private readonly Grid _root = new();
    private readonly Grid _body = new();
    private readonly Border _sidebar = new() { Padding = new Thickness(22, 24, 22, 20), BorderThickness = new Thickness(0, 0, 1.5, 0) };
    private readonly Border _topBar = new() { Padding = new Thickness(22, 16, 22, 12), BorderThickness = new Thickness(0, 0, 0, 1.5) };
    private readonly StackPanel _sidebarTop = new();
    private readonly StackPanel _sidebarBottom = new() { VerticalAlignment = VerticalAlignment.Bottom };
    private readonly WrapPanel _topBarParts = new();

    private readonly StackPanel _brand = new();
    private readonly TextBlock _tagline = Ui.Text("I suggest. You give the orders.", 13.5, "KhakiBrush", strong: true);
    private readonly StackPanel _status = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
    private readonly StackPanel _tabs = new() { Margin = new Thickness(0, 26, 0, 0) };
    private readonly TextBlock _note = Ui.Text("I change only what you click. Undo is always on My Changes.", 13, "MutedBrush");
    private readonly TextBlock _version = Ui.Text(AppInfo.DisplayVersion, 12.5, "MutedBrush");

    private readonly Button _online = new();
    private readonly TextBlock _onlineText = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse _onlineDot = new() { Width = 9, Height = 9, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _gear = new();
    private readonly Popup _menu = new();
    private readonly StackPanel _menuItems = new();

    private readonly ContentControl _pageHost = new() { Focusable = false };
    private readonly Border _footer = new() { Padding = new Thickness(36, 12, 24, 6), BorderThickness = new Thickness(0, 1.5, 0, 0) };
    private readonly ContentControl _footerLine = new() { Focusable = false, VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentControl _footerButtons = new() { Focusable = false };
    private readonly MascotCorner _mascot = new();
    private readonly ColumnDefinition _sidebarColumn = new() { Width = new GridLength(250) };
    private readonly ColumnDefinition _mascotColumn = new() { Width = new GridLength(330) };
    private readonly RowDefinition _topBarRow = new() { Height = GridLength.Auto };

    private readonly AppsPage _apps;
    private readonly ChangesPage _changes;
    private readonly BootPage _boot;
    private readonly Dictionary<Views.Page, RadioButton> _tabButtons = new();
    private Views.Page? _page;
    private bool? _topMode;
    private bool _greeted;

    public ChangeHistory History { get; }

    // Read before the first scan writes seen.json: a brand-new user gets no What's New pop-up.
    private readonly bool _usedBefore = File.Exists(System.IO.Path.Combine(AppData.Folder, "seen.json")) || File.Exists(AppData.ChangesFile);

    public MainWindow()
    {
        Title = "Sergeant Startup";
        Width = 1280;
        Height = 800;
        MinWidth = 900;
        MinHeight = 640;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontFamily = Ui.Font("BodyFont");
        this.Color(BackgroundProperty, "BgBrush").Color(ForegroundProperty, "TextBrush");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        History = StartupService.Demo ? DemoHistory() : new ChangeHistory(AppData.ChangesFile);
        var catalog = AppList.Load();
        Log.Info("app", $"App list version {catalog.Version}, {catalog.Count} apps");

        _apps = new AppsPage(this, catalog);
        _changes = new ChangesPage(this);
        _boot = new BootPage(this);

        BuildBrand();
        BuildStatus();
        BuildTabs();
        BuildMenu();
        BuildLayout();

        FitToPrimaryScreen();
        SourceInitialized += (_, _) => Theme.ColorTitleBar(this);
        Loaded += OnLoaded;
        Network.Changed += RefreshOnline;
        RefreshOnline();
    }

    // ---------- Building the window ----------

    private void BuildBrand()
    {
        var line1 = Ui.Title("Sergeant", 34);
        var line2 = Ui.Title("Startup", 34, "AccentBrush");
        line1.LineHeight = line2.LineHeight = 36;
        line1.LineStackingStrategy = line2.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        _brand.Children.Add(line1);
        _brand.Children.Add(line2);
        _tagline.Margin = new Thickness(0, 8, 0, 0);
        _tagline.MaxWidth = 210;
        _tagline.HorizontalAlignment = HorizontalAlignment.Left;
        _brand.Children.Add(_tagline);
        if (AdminMode.IsOn)
        {
            var admin = Ui.Tag("Admin Mode", "WarnBrush", "WarnTagBrush",
                "Sergeant Startup runs with admin rights, so it can also change apps that start for every user and " +
                "locked scheduled tasks. It still changes only what you click. Close the program to leave Admin Mode.");
            admin.HorizontalAlignment = HorizontalAlignment.Left;
            admin.Margin = new Thickness(0, 10, 0, 0);
            _brand.Children.Add(admin);
        }
        _note.Margin = new Thickness(0, 0, 0, 8);
    }

    private void BuildStatus()
    {
        _onlineText.FontFamily = Ui.Font("TitleFont");
        var pill = new StackPanel { Orientation = Orientation.Horizontal };
        pill.Children.Add(_onlineDot);
        pill.Children.Add(_onlineText);
        _online.Content = pill;
        _online.SetResourceReference(StyleProperty, "BaseButton");
        _online.Padding = new Thickness(12, 6, 14, 6);
        _online.Margin = new Thickness(0, 0, 8, 0);
        _online.Click += (_, _) =>
        {
            Network.SetEnabled(!Network.Enabled);
            Say(Network.Enabled ? Sayings.Online : Sayings.Offline);
        };

        _gear.Content = Ui.Gear(18, "KhakiBrush");
        _gear.SetResourceReference(StyleProperty, "BaseButton");
        _gear.Padding = new Thickness(8);
        _gear.Margin = new Thickness(0);
        _gear.ToolTip = "Settings: theme, holiday costumes, shaking text, Report a Bug, Request a Feature, logs.";
        _gear.Click += (_, _) => { RefreshMenu(); _menu.IsOpen = true; };

        _status.Children.Add(_online);
        _status.Children.Add(_gear);
    }

    private void RefreshOnline()
    {
        _onlineText.Text = Network.Enabled ? "Online" : "Offline";
        _onlineText.Color(TextBlock.ForegroundProperty, Network.Enabled ? "OkBrush" : "TextBrush");
        _onlineDot.Color(Shape.FillProperty, Network.Enabled ? "OkBrush" : "BadBrush");
        _online.ToolTip = Network.Explanation + (Network.Enabled && !Network.Connected ? " (No internet connection right now.)" : "") +
                          " Click to switch.";
    }

    private void BuildTabs()
    {
        foreach (Views.Page page in new Views.Page[] { _apps, _changes, _boot })
        {
            var tab = new RadioButton { Content = page.Name, GroupName = "pages", Margin = new Thickness(0, 0, 0, 8) };
            tab.SetResourceReference(StyleProperty, "TabButton");
            tab.Checked += (_, _) => ShowPage(page);
            _tabButtons[page] = tab;
            _tabs.Children.Add(tab);
        }
        _tabButtons[_apps].ToolTip = "The apps that start with Windows, and what I suggest for each one.";
        _tabButtons[_changes].ToolTip = "Everything you changed, with Undo.";
        _tabButtons[_boot].ToolTip = "How long your PC takes to start, before and after your changes.";
    }

    private void BuildMenu()
    {
        var card = new Border
        {
            Child = _menuItems,
            Padding = new Thickness(12, 12, 12, 6),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(4),
            MinWidth = 260,
        };
        card.Color(Border.BackgroundProperty, "CardBrush").Color(Border.BorderBrushProperty, "AccentBrush");
        _menu.Child = card;
        _menu.PlacementTarget = _gear;
        _menu.Placement = PlacementMode.Bottom;
        _menu.VerticalOffset = 6;
        _menu.StaysOpen = false;
        _menu.AllowsTransparency = true;
    }

    private void RefreshMenu()
    {
        _menuItems.Children.Clear();
        var heading = Ui.Title("Settings", 13, "KhakiBrush");
        heading.Margin = new Thickness(2, 0, 0, 10);
        _menuItems.Children.Add(heading);

        Add($"Theme: {Theme.ChoiceText}", "Same as Windows, Dark (Night watch) or Light (Parade ground). " +
                                          "\"Same as Windows\" follows the Windows app color setting. The program only reads it.",
            () => { Theme.Next(); RefreshMenu(); });
        Add($"Holiday Costumes: {(Settings.Current.HolidayCostumes ? "On" : "Off")}",
            "Around 8 holidays I wear a costume, from 7 days before to 1 day after. The date comes from your PC clock only.",
            () =>
            {
                Settings.Current.HolidayCostumes = !Settings.Current.HolidayCostumes;
                Settings.Current.Save();
                _mascot.Refresh();
                RefreshMenu();
            });
        Add($"Shaking Text: {(Settings.Current.ShakingText ? "On" : "Off")}",
            "My speech bubble shakes because I yell. Turn it off if the moving letters bother you.",
            () =>
            {
                Settings.Current.ShakingText = !Settings.Current.ShakingText;
                Settings.Current.Save();
                _mascot.Refresh();
                RefreshMenu();
            });

        Add($"Sneak Alert: {(Settings.Current.SneakAlert ? "On" : "Off")}",
            "Watches from the tray (next to the clock) and tells you when an app adds itself to the start of Windows. " +
            "It only reads, and it sends nothing.", ToggleSneakAlert, close: true);

        if (AdminMode.IsOn)
            Add("Admin Mode: On", "Sergeant Startup runs with admin rights. Close the program to leave Admin Mode.",
                () => Dialog.Message(this, "Admin Mode is on",
                    "To leave Admin Mode, close Sergeant Startup and open it again. Your changes and Undo stay."), close: true);
        else
            Add("Admin Mode: Off", "Restart with admin rights to change apps that start for every user. You see why first.",
                () => AdminMode.Offer(this, "Admin Mode lets Sergeant Startup change apps that start for every user of this PC, " +
                                            "and scheduled tasks that Windows locks."), close: true);

        var line = new Border { Height = 1.5, Margin = new Thickness(0, 4, 0, 10) };
        _menuItems.Children.Add(line.Color(Border.BackgroundProperty, "LineBrush"));

        Add("Request a Feature", "Send an idea. You see the exact text before it is sent.",
            () => ReportDialog.Show(this, isBug: false, CurrentPageName), close: true);
        Add("Report a Bug", "Tell us what went wrong. You see the exact text before it is sent, and you choose if the log goes with it.",
            () => ReportDialog.Show(this, isBug: true, CurrentPageName), close: true);
        Add("Check for Updates", "Looks for a newer version on GitHub, only when you click here. You decide if it updates.",
            CheckForUpdates, close: true);
        Add("Open Logs Folder", "The log lists what the program did, for 7 days. It stays on your PC and holds no user or PC name.",
            OpenLogs, close: true);
        Add("What's New", "What changed in this version.", () => CreateWhatsNew().ShowAndWait(), close: true);
        Add("About Sergeant Startup", "Version, privacy and licenses.", ShowAbout, close: true);

        void Add(string text, string tooltip, Action action, bool close = false)
        {
            var button = Ui.Button(text, (_, _) =>
            {
                if (close) _menu.IsOpen = false;
                action();
            }, "MenuButton", tooltip);
            _menuItems.Children.Add(button);
        }
    }

    private void BuildLayout()
    {
        // Sidebar (wide window) and top bar (tall or narrow window) hold the same parts.
        _sidebar.Color(Border.BackgroundProperty, "SidebarBrush").Color(Border.BorderBrushProperty, "LineBrush");
        _topBar.Color(Border.BackgroundProperty, "SidebarBrush").Color(Border.BorderBrushProperty, "LineBrush");
        var sidebarDock = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_sidebarBottom, Dock.Bottom);
        sidebarDock.Children.Add(_sidebarBottom);
        sidebarDock.Children.Add(_sidebarTop);
        _sidebar.Child = sidebarDock;
        _topBar.Child = _topBarParts;

        _body.ColumnDefinitions.Add(_sidebarColumn);
        _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _body.ColumnDefinitions.Add(_mascotColumn);
        _body.RowDefinitions.Add(_topBarRow);
        _body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        Grid.SetRowSpan(_sidebar, 3);
        Grid.SetColumnSpan(_topBar, 3);

        _pageHost.Margin = new Thickness(36, 28, 20, 12);
        Grid.SetRow(_pageHost, 1);
        Grid.SetColumn(_pageHost, 1);

        _mascot.Margin = new Thickness(0, 12, 22, 10);
        Grid.SetRow(_mascot, 1);
        Grid.SetColumn(_mascot, 2);

        var footerDock = new DockPanel();
        DockPanel.SetDock(_footerButtons, Dock.Right);
        footerDock.Children.Add(_footerButtons);
        footerDock.Children.Add(_footerLine);
        _footer.Child = footerDock;
        _footer.Color(Border.BackgroundProperty, "SidebarBrush").Color(Border.BorderBrushProperty, "LineBrush");
        Grid.SetRow(_footer, 2);
        Grid.SetColumn(_footer, 1);
        Grid.SetColumnSpan(_footer, 2);

        _body.Children.Add(_sidebar);
        _body.Children.Add(_topBar);
        _body.Children.Add(_pageHost);
        _body.Children.Add(_mascot);
        _body.Children.Add(_footer);

        _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(new UniformGrid4());
        Grid.SetRow(_body, 1);
        _root.Children.Add(_body);
        _root.SizeChanged += (_, e) => OnRootSizeChanged(e.NewSize);
        Content = _root;
        UseLayout(top: false);
    }

    /// <summary>The root of the window content (the screenshots draw it).</summary>
    private Grid RootGrid => _root;

    private void OnRootSizeChanged(Size size)
    {
        _mascot.FitTo(size.Height);
        _mascotColumn.Width = new GridLength(_mascot.NeededWidth + 22);
        var top = size.Height > size.Width || size.Width < WideLayoutMinWidth;
        if (top != _topMode) UseLayout(top);
    }

    /// <summary>Moves the name, status and tabs between the sidebar (wide window) and the top bar (tall or narrow window).</summary>
    private void UseLayout(bool top)
    {
        _topMode = top;
        foreach (var part in new FrameworkElement[] { _brand, _status, _tabs, _note, _version })
            if (part.Parent is Panel parent) parent.Children.Remove(part);

        if (top)
        {
            _sidebarColumn.Width = new GridLength(0);
            _sidebar.Visibility = Visibility.Collapsed;
            _topBar.Visibility = Visibility.Visible;
            Grid.SetColumn(_footer, 0);
            Grid.SetColumnSpan(_footer, 3);

            var left = new StackPanel { Margin = new Thickness(0, 0, 36, 6) };
            left.Children.Add(_brand);
            left.Children.Add(_status);
            _status.Margin = new Thickness(0, 12, 0, 0);
            _tabs.Orientation = Orientation.Horizontal;
            _tabs.Margin = new Thickness(0, 4, 0, 0);
            _tabs.VerticalAlignment = VerticalAlignment.Top;
            foreach (var tab in _tabButtons.Values) tab.Margin = new Thickness(0, 0, 8, 8);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            right.Children.Add(_tabs);
            _version.Margin = new Thickness(2, 6, 0, 0);
            right.Children.Add(_version);
            _topBarParts.Children.Clear();
            _topBarParts.Children.Add(left);
            _topBarParts.Children.Add(right);
        }
        else
        {
            _sidebarColumn.Width = new GridLength(250);
            _sidebar.Visibility = Visibility.Visible;
            _topBar.Visibility = Visibility.Collapsed;
            _topBarParts.Children.Clear();
            Grid.SetColumn(_footer, 1);
            Grid.SetColumnSpan(_footer, 2);

            _status.Margin = new Thickness(0, 16, 0, 0);
            _tabs.Orientation = Orientation.Vertical;
            _tabs.Margin = new Thickness(0, 28, 0, 0);
            foreach (var tab in _tabButtons.Values) tab.Margin = new Thickness(0, 0, 0, 8);
            _sidebarTop.Children.Add(_brand);
            _sidebarTop.Children.Add(_status);
            _sidebarTop.Children.Add(_tabs);
            _version.Margin = new Thickness(0);
            _sidebarBottom.Children.Add(_note);
            _sidebarBottom.Children.Add(_version);
        }
    }

    /// <summary>Opens on the primary monitor, centered. On a tall (vertical) monitor the window starts tall.</summary>
    private void FitToPrimaryScreen()
    {
        var area = SystemParameters.WorkArea; // the primary monitor
        if (area.Height > area.Width)
        {
            Width = Math.Max(MinWidth, Math.Min(area.Width * 0.96, 1100));
            Height = Math.Max(MinHeight, area.Height * 0.9);
        }
        else
        {
            Width = Math.Max(MinWidth, Math.Min(Width, area.Width * 0.96));
            Height = Math.Max(MinHeight, Math.Min(Height, area.Height * 0.94));
        }
        Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
    }

    // ---------- Pages ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Log.Info("app", $"Window {ActualWidth:0}x{ActualHeight:0}, holiday costume: {Art.Holiday}");
        _tabButtons[_apps].IsChecked = true;
        if (ScreenshotFolder is { } folder) _ = TakeScreenshotsAsync(folder);
        else if (TakeWhatsNew())
            Dispatcher.BeginInvoke(() => CreateWhatsNew().ShowAndWait(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        else if (ProgramUpdate.JustUpdated)
            Dispatcher.BeginInvoke(() => Dialog.Message(this, "Update done",
                $"Sergeant Startup is now {AppInfo.DisplayVersion}. Your changes and Undo are still here."),
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        else if (AdminMode.OtherAccount)
            Dispatcher.BeginInvoke(() => Dialog.Message(this, "Admin Mode uses another account",
                "Windows started Admin Mode as the admin account you typed in, not as your own account. So the list shows " +
                "that account's own apps, plus the apps for every user. To change your own apps, close Admin Mode and " +
                "open Sergeant Startup again."), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    /// <summary>True once after an update to a version with What's New lines. Remembers the version that runs now.</summary>
    private bool TakeWhatsNew()
    {
        if (StartupService.Demo) return false;
        var version = AppInfo.ShortVersion;
        var last = Settings.Current.LastVersion;
        if (last == version) return false;
        Settings.Current.LastVersion = version;
        Settings.Current.Save();
        return WhatsNew.ShouldShow(last, version, _usedBefore || ProgramUpdate.JustUpdated);
    }

    /// <summary>The What's New pop-up (family rule 24). Also in the gear menu.</summary>
    internal Dialog CreateWhatsNew()
    {
        var plain = AppInfo.ShortVersion.Split('-', '+')[0];
        var dialog = new Dialog(this, $"What's New in {plain}", 540);
        var lines = WhatsNew.For(AppInfo.ShortVersion);
        if (lines.Count == 0) dialog.AddText("Small fixes. Your changes and Undo are all still here.");
        foreach (var line in lines) dialog.AddText("•  " + line, 14.5);
        dialog.AddText("The full list is in the change log on the GitHub page.", 13.5, "MutedBrush");
        dialog.AddButton("OK", primary: true);
        return dialog;
    }

    public string CurrentPageName => _page?.Name ?? Core.Pages.StartupApps;

    private void ShowPage(Views.Page page)
    {
        _page = page;
        _pageHost.Content = page.Content;
        _footerLine.Content = page.FooterLine;
        _footerButtons.Content = page.FooterButtons;
        var line = page.Open();
        Log.Info("page", page.Name);
        if (!_greeted)
        {
            _greeted = true;
            // News about new startup apps beats the normal greeting; a holiday greeting still comes first.
            Say(page is AppsPage { FoundNew: true } && Art.Holiday == Holiday.None ? line : _mascot.Greeting);
            return;
        }
        Say(line);
    }

    public void Say(string text) => _mascot.Say(text);

    /// <summary>Reads the startup list again (after an Undo on My Changes).</summary>
    public void RefreshApps() => _apps.Refresh();

    // ---------- Gear menu actions ----------

    private void ToggleSneakAlert()
    {
        if (StartupService.Demo || AdminMode.IsOn)
        {
            Dialog.Message(this, "Sneak Alert is not available here", StartupService.Demo
                ? "This copy shows example apps only."
                : "Close Admin Mode first, then turn on Sneak Alert in the normal program. It needs no admin rights.");
            return;
        }

        try
        {
            if (!Settings.Current.SneakAlert)
            {
                if (Dialog.Ask(this, "Turn on Sneak Alert?",
                        "Sergeant Startup waits in the tray (next to the clock) and checks the startup list once a minute. When " +
                        "an app adds itself to the start of Windows, a Windows notice tells you. Click it to see the app here.\n\n" +
                        "To keep watch after a restart, Sergeant Startup adds itself to the start of Windows (one entry for " +
                        "your account). When you close this window, it stays in the tray. To exit, right-click the tray icon.\n\n" +
                        "It only reads and sends nothing. Turn it off here at any time: the entry is removed again.",
                        "Turn On Sneak Alert", "Cancel") != 0) return;
                SneakAlert.TurnOn(Reopen);
                Say(Sayings.SneakOn);
                Dialog.Message(this, "Sneak Alert is on",
                    "Sergeant Startup now starts with Windows in the tray and tells you about new startup apps. " +
                    "To turn it off, use the gear menu or right-click the tray icon.");
            }
            else
            {
                if (Dialog.Ask(this, "Turn off Sneak Alert?",
                        "Sergeant Startup stops watching and removes its own entry from the start of Windows. Nothing else changes.",
                        "Turn Off Sneak Alert", "Cancel") != 0) return;
                SneakAlert.TurnOff();
                Say(Sayings.SneakOff);
                Dialog.Message(this, "Sneak Alert is off",
                    "Sergeant Startup does not start with Windows any more. Closing this window now closes the program.");
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Error("sneak", ex);
            Dialog.Message(this, "Nothing changed", "Windows did not allow the change, so Sneak Alert stays as it was.");
        }
    }

    /// <summary>Brings the window back (from the tray, or from a second start of the program) with a fresh list.</summary>
    public void Reopen()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (_tabButtons[_apps].IsChecked == true) Say(_apps.Refresh());
        else _tabButtons[_apps].IsChecked = true;
    }

    /// <summary>With Sneak Alert on, closing the window keeps the program in the tray.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (SneakAlert.Watching && !App.Quitting)
        {
            e.Cancel = true;
            Hide();
            Log.Info("app", "Window hidden, Sneak Alert keeps watch");
            return;
        }
        base.OnClosing(e);
    }

    private void OpenLogs()
    {
        try
        {
            Directory.CreateDirectory(Log.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Log.Folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Error("logs", ex);
            Dialog.Message(this, "The logs folder did not open", "The logs are here:\n" + Log.Folder);
        }
    }

    private async void CheckForUpdates()
    {
        if (!Network.Enabled)
        {
            if (Dialog.Ask(this, "You are Offline", "Checking for updates needs the internet. Go Online and check now?\n\n" +
                                                    Network.Explanation, "Go Online and Check", "Cancel") != 0) return;
            Network.SetEnabled(true);
        }

        try
        {
            Cursor = System.Windows.Input.Cursors.Wait;
            var release = await ProgramUpdate.CheckAsync();
            Cursor = null;
            if (release is null || !ProgramUpdate.IsNewer(release))
            {
                Dialog.Message(this, "You have the newest version", $"{AppInfo.DisplayVersion} is the newest version. Nothing to do.");
                return;
            }

            var size = release.Size > 0 ? $" ({release.Size / 1048576.0:0} MB)" : "";
            var answer = Dialog.Ask(this, $"Version {release.Version} is ready",
                $"You have {AppInfo.DisplayVersion}. Download version {release.Version}{size} and restart?\n\n" +
                "Your changes and Undo stay. The new version replaces this file, and this copy closes.",
                "Update Now", "Open Releases Page", "Later");
            if (answer == 1) ProgramUpdate.OpenReleasesPage();
            if (answer != 0) return;
            if (Dialog.Ask(this, "This cannot be undone",
                    $"The new version replaces {AppInfo.DisplayVersion}, and there is no Undo for that. To go back later, " +
                    "download the old version from the releases page.", "Update", "Cancel") != 0) return;

            Cursor = System.Windows.Input.Cursors.Wait;
            await ProgramUpdate.InstallAsync(release);
            App.Quit(0); // the new copy is running now (ground rule 14)
        }
        catch (UpdateException ex)
        {
            Log.Warn("update", ex.InnerException?.GetType().Name ?? "no update");
            Dialog.Message(this, "The update did not work", ex.Message + "\n\nNothing was changed.");
        }
        finally
        {
            Cursor = null;
        }
    }

    private void ShowAbout() => CreateAbout().ShowAndWait();

    internal Dialog CreateAbout()
    {
        var dialog = new Dialog(this, "About Sergeant Startup", 540);
        dialog.AddContent(AboutHeader());
        dialog.AddText("It shows the apps that start with Windows and turns off the ones you pick, with the same switch as " +
                       "Task Manager. It deletes nothing, keeps the old setting for Undo, and asks for admin rights only when you start Admin Mode.", 14.5);
        dialog.AddText("Privacy: it works Offline. Online, it connects only when you click Send in Report a Bug or Request a " +
                       "Feature (it sends only the text you see), Check for Updates or Learn the Enemy. Your app list, settings, change list, " +
                       "start times and logs stay on this PC.", 14.5);
        dialog.AddText("Fonts: Black Ops One, Saira and Press Start 2P, under the SIL Open Font License 1.1.", 13.5, "MutedBrush");
        dialog.AddButton("OK", primary: true);
        return dialog;
    }

    /// <summary>Sgt. Bootstrap's bust (in costume on a holiday) next to the version line.</summary>
    private static UIElement AboutHeader()
    {
        var bust = Art.Bust;
        var image = new System.Windows.Controls.Image
        {
            Source = bust,
            Width = bust.PixelWidth * 2,
            Height = bust.PixelHeight * 2,
            Stretch = System.Windows.Media.Stretch.Fill,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 0, 16, 0),
        };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(image, System.Windows.Media.BitmapScalingMode.NearestNeighbor);

        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(Ui.Text(AppInfo.DisplayVersion, 17, strong: true));
        var free = Ui.Text("Free and portable: one .exe, no installer.", 15);
        free.Margin = new Thickness(0, 4, 0, 0);
        lines.Children.Add(free);

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = true };
        DockPanel.SetDock(image, Dock.Left);
        header.Children.Add(image);
        header.Children.Add(lines);
        return header;
    }

    private static ChangeHistory DemoHistory()
    {
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sergeant-startup-demo-" + Environment.ProcessId, "changes.json");
        var history = new ChangeHistory(file);
        if (history.All.Count == 0)
        {
            var now = DateTime.UtcNow;
            history.Add(new ChangeRecord
            {
                Time = now.AddDays(-1).AddHours(-2), ItemId = "CurrentUser/Registry/com.squirrel.Teams.Teams", Name = "Microsoft Teams",
                TurnedOn = false, NewValue = Convert.ToBase64String(ApprovedState.Off(now)),
            });
            var undone = new ChangeRecord
            {
                Time = now.AddHours(-3), ItemId = "CurrentUser/Registry/OneDrive", Name = "OneDrive",
                TurnedOn = false, NewValue = Convert.ToBase64String(ApprovedState.Off(now)),
            };
            history.Add(undone);
            history.MarkUndone(undone);
            history.Add(new ChangeRecord
            {
                Time = now.AddDays(-1).AddHours(-3), ItemId = "CurrentUser/Registry/OneDrive", Name = "OneDrive",
                TurnedOn = false, NewValue = Convert.ToBase64String(ApprovedState.Off(now)),
                Kind = ChangeRecord.StartLaterKind, DelayMinutes = 2, TaskName = StartLater.TaskPrefix + "OneDrive (demo)",
            });
        }
        return history;
    }
}
