using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SergeantStartup.App.Services;

namespace SergeantStartup.App;

/// <summary>
/// Layout check for test builds: "SergeantStartup.exe --screenshots &lt;folder&gt;" opens each page with example apps
/// at three sizes (normal window, full screen wide, full screen tall) in dark and light, saves a PNG of each, and
/// closes. It reads and changes nothing on the PC (example data only) and makes no connections.
/// </summary>
public sealed partial class MainWindow
{
    public static string? ScreenshotFolder { get; set; }

    private static readonly (string Name, int Width, int Height)[] ShotSizes =
    {
        ("1-window", 1280, 800),
        ("2-wide", 1920, 1040),
        ("3-tall", 1080, 1880),
    };

    private async Task TakeScreenshotsAsync(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            // Windows does not let a window grow bigger than the build machine's screen. So the content is moved into
            // a Canvas (no size limit, no clip) and gets the test size itself.
            var root = RootGrid;
            Content = null;
            var canvas = new Canvas();
            canvas.Children.Add(root);
            Content = canvas;

            var pages = new (string Name, Action Show)[]
            {
                ("apps", () => _tabButtons[_apps].IsChecked = true),
                ("changes", () => _tabButtons[_changes].IsChecked = true),
                ("boot", () => _tabButtons[_boot].IsChecked = true),
            };

            // With --holiday=<name>: only the costume check (window size, both themes, plus About with the bust).
            var costume = Art.Preview is { } h0 && h0 != Core.Holiday.None ? Core.Holidays.Slug(h0) : null;
            var sizes = costume is null ? ShotSizes : ShotSizes.Take(1).ToArray();
            if (costume is not null) pages = pages.Take(1).ToArray();
            var prefix = costume is null ? "" : $"5-{costume}-";

            foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
            {
                Theme.Set(theme, save: false);
                foreach (var (sizeName, w, h) in sizes)
                {
                    root.Width = w;
                    root.Height = h;
                    foreach (var (page, show) in pages)
                    {
                        show();
                        await Task.Delay(1500); // layout and the bubble pop-in
                        _mascot.Settle();
                        await Task.Delay(300);
                        Save(root, Path.Combine(folder, $"{prefix}{sizeName}-{ThemeName(theme)}-{page}.png"));
                    }
                    if (costume is not null) continue;

                    // The gear menu open, on the first page.
                    _tabButtons[_apps].IsChecked = true;
                    RefreshMenu();
                    _menu.IsOpen = true;
                    await Task.Delay(800);
                    _mascot.Settle();
                    Save(root, Path.Combine(folder, $"{sizeName}-{ThemeName(theme)}-menu.png"));
                    _menu.IsOpen = false;
                }

                if (costume is not null)
                {
                    await SaveDialogAsync(CreateAbout(), Path.Combine(folder, $"{prefix}about-{ThemeName(theme)}.png"));
                    continue;
                }

                // The pop-ups, once per theme: the question before a change, Report a Bug and About.
                var confirm = new Dialogs.Dialog(this, "Turn off 3 apps?");
                confirm.AddText("•  Steam\n•  Discord\n•  Spotify\n\nThey will not start with Windows any more. " +
                                "They still open when you click them. Undo is on My Changes.");
                confirm.AddButton("Turn Off", primary: true);
                confirm.AddButton("Cancel");
                await SaveDialogAsync(confirm, Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-confirm.png"));
                await SaveDialogAsync(Dialogs.ReportDialog.Create(this, isBug: true, Core.Pages.StartupApps),
                    Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-report.png"));
                await SaveDialogAsync(CreateAbout(), Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-about.png"));
                await SaveDialogAsync(CreateWhatsNew(), Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-whatsnew.png"));
                var later = new Dialogs.Dialog(this, "Start OneDrive later?");
                later.AddText(Views.AppsPage.StartLaterText("OneDrive"));
                later.AddButton("1 Minute Later", primary: true);
                later.AddButton("2 Minutes Later");
                later.AddButton("Cancel");
                await SaveDialogAsync(later, Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-startlater.png"));
                await SaveDialogAsync(AdminMode.CreateQuestion(this, "Epic Games Launcher starts for every user of this PC."),
                    Path.Combine(folder, $"4-dialog-{ThemeName(theme)}-admin.png"));
            }
            Log.Info("screenshots", "Done");
        }
        catch (Exception ex)
        {
            Log.Error("screenshots", ex);
        }
        Application.Current.Shutdown(0);
    }

    private static string ThemeName(ThemeChoice theme) => theme.ToString().ToLowerInvariant();

    /// <summary>The page on the window background, with the gear menu drawn on top when it is open (a popup is its own window).</summary>
    private void Save(FrameworkElement element, string path)
    {
        UpdateLayout();
        var size = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        var page = Render(element, size.Width, size.Height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background, null, size);
            dc.DrawImage(page, size);
            if (_menu.IsOpen && _menu.Child is FrameworkElement menu && menu.ActualWidth > 0)
            {
                var at = _gear.TranslatePoint(new Point(0, _gear.ActualHeight + _menu.VerticalOffset), element);
                dc.DrawImage(Render(menu, menu.ActualWidth, menu.ActualHeight), new Rect(at, new Size(menu.ActualWidth, menu.ActualHeight)));
            }
        }
        var bitmap = Render(visual, size.Width, size.Height);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private async Task SaveDialogAsync(Window dialog, string path)
    {
        dialog.ShowActivated = false;
        dialog.Show();
        Theme.ColorTitleBar(dialog);
        await Task.Delay(700);
        if (dialog.Content is FrameworkElement content)
        {
            dialog.UpdateLayout();
            var size = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(dialog.Background, null, size);
                dc.DrawImage(Render(content, size.Width, size.Height), size);
            }
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(Render(visual, size.Width, size.Height)));
            using var file = File.Create(path);
            encoder.Save(file);
        }
        dialog.Close();
    }

    private static RenderTargetBitmap Render(Visual visual, double width, double height)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }
}
