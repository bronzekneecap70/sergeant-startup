using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace SergeantStartup.App.Services;

/// <summary>The user's theme choice. "Windows" follows the Windows light/dark setting for apps.</summary>
public enum ThemeChoice { Windows, Dark, Light }

/// <summary>
/// "Night watch" (dark) and "Parade ground" (light). Every brush is used as a DynamicResource, so the whole program
/// changes color at once. The program only READS the Windows setting; it never changes it.
/// </summary>
public static class Theme
{
    private static readonly Dictionary<string, string> Dark = new()
    {
        ["BgBrush"] = "#141A0E", ["SidebarBrush"] = "#182010", ["CardBrush"] = "#222B17", ["InputBrush"] = "#2A3420",
        ["HoverBrush"] = "#46542E", ["LineBrush"] = "#3A4626", ["TextBrush"] = "#EEF0E2", ["MutedBrush"] = "#A3AC8A",
        ["AccentBrush"] = "#8FA63E", ["AccentHoverBrush"] = "#A3BA52", ["OnAccentBrush"] = "#10140A", ["KhakiBrush"] = "#B8B07A",
        ["OkBrush"] = "#8FCB6A", ["WarnBrush"] = "#E0C24A", ["BadBrush"] = "#E0605A",
        ["OkTagBrush"] = "#26361C", ["WarnTagBrush"] = "#3A3418", ["BadTagBrush"] = "#3E2220", ["KhakiTagBrush"] = "#33331F",
        ["BubbleBrush"] = "#F4F4EC", ["InkBrush"] = "#16190F",
        ["Stripe1Brush"] = "#1E2612", ["Stripe2Brush"] = "#556B2F", ["Stripe3Brush"] = "#8FA63E", ["Stripe4Brush"] = "#B8B07A",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["BgBrush"] = "#E6E9DA", ["SidebarBrush"] = "#DCE0CB", ["CardBrush"] = "#F8F9F1", ["InputBrush"] = "#EEF0E4",
        ["HoverBrush"] = "#CBD2B2", ["LineBrush"] = "#BDC4A2", ["TextBrush"] = "#1E2612", ["MutedBrush"] = "#58623E",
        ["AccentBrush"] = "#556B2F", ["AccentHoverBrush"] = "#647C38", ["OnAccentBrush"] = "#FFFFFF", ["KhakiBrush"] = "#7D7442",
        ["OkBrush"] = "#3E7D2E", ["WarnBrush"] = "#8A6D08", ["BadBrush"] = "#B23A33",
        ["OkTagBrush"] = "#E1EED8", ["WarnTagBrush"] = "#F3EBCF", ["BadTagBrush"] = "#F6E0DE", ["KhakiTagBrush"] = "#ECE9D6",
        ["BubbleBrush"] = "#FFFFFF", ["InkBrush"] = "#16190F",
        ["Stripe1Brush"] = "#1E2612", ["Stripe2Brush"] = "#556B2F", ["Stripe3Brush"] = "#8FA63E", ["Stripe4Brush"] = "#B8B07A",
    };

    /// <summary>Raised on the UI thread after the colors change.</summary>
    public static event Action? Changed;

    public static ThemeChoice Choice { get; private set; } =
        Enum.TryParse<ThemeChoice>(Settings.Current.Theme, out var saved) ? saved : ThemeChoice.Windows;

    /// <summary>True when the program shows the light colors now.</summary>
    public static bool IsLight { get; private set; }

    public static string ChoiceText => Choice switch
    {
        ThemeChoice.Light => "Light",
        ThemeChoice.Dark => "Dark",
        _ => "Same as Windows",
    };

    /// <summary>Sets the colors before the first window opens and follows Windows when the choice is "Windows".</summary>
    public static void Start()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && Choice == ThemeChoice.Windows)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
        Apply();
    }

    /// <summary>Same as Windows, then Dark, then Light.</summary>
    public static void Next() => Set(Choice switch
    {
        ThemeChoice.Windows => ThemeChoice.Dark,
        ThemeChoice.Dark => ThemeChoice.Light,
        _ => ThemeChoice.Windows,
    });

    public static void Set(ThemeChoice choice, bool save = true)
    {
        Choice = choice;
        if (save)
        {
            Settings.Current.Theme = choice.ToString();
            Settings.Current.Save();
        }
        Apply();
    }

    private static void Apply()
    {
        IsLight = Choice switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => WindowsUsesLightApps(),
        };
        var resources = Application.Current.Resources;
        foreach (var (key, hex) in IsLight ? Light : Dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            resources[key] = brush;
        }
        foreach (Window window in Application.Current.Windows) ColorTitleBar(window);
        Changed?.Invoke();
    }

    /// <summary>Reads (only reads) the Windows setting "Choose your default app mode". Missing = dark.</summary>
    public static bool WindowsUsesLightApps()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>
    /// The Windows title bar in the program's background color (Windows 11), or at least dark/light to match
    /// (Windows 10). Called when a window opens and when the theme changes.
    /// </summary>
    public static void ColorTitleBar(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        try
        {
            var dark = IsLight ? 0 : 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (19 on older Windows 10 builds).
            if (DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref dark, sizeof(int));
            var colors = IsLight ? Light : Dark;
            var caption = ColorRef(colors["BgBrush"]);
            var text = ColorRef(colors["TextBrush"]);
            var border = ColorRef(colors["BgBrush"]);
            DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));    // DWMWA_TEXT_COLOR
            DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));  // DWMWA_BORDER_COLOR
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    /// <summary>"#RRGGBB" to a Windows COLORREF (0x00BBGGRR).</summary>
    private static int ColorRef(string hex)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        return c.R | (c.G << 8) | (c.B << 16);
    }
}
