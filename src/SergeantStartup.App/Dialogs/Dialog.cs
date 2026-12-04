using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SergeantStartup.App.Controls;
using SergeantStartup.App.Services;

namespace SergeantStartup.App.Dialogs;

/// <summary>
/// The program's pop-up: themed, centered on its owner window, sized to fit its text (it grows; text never gets
/// cut off), buttons in a row that wraps. It has no Windows title bar, so it always matches the theme. It is not
/// animated (only the Sergeant's speech bubble is).
/// </summary>
public class Dialog : Window
{
    private readonly StackPanel _body = new();
    private readonly WrapPanel _buttons = new() { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, -8, -8) };

    /// <summary>The index of the clicked button, or -1 for Esc.</summary>
    public int Result { get; private set; } = -1;

    public Dialog(Window? owner, string title, double width = 500)
    {
        Owner = owner is { IsLoaded: true } ? owner : null;
        WindowStartupLocation = Owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = Owner is null;
        SizeToContent = SizeToContent.Height;
        Width = width;
        MaxHeight = SystemParameters.WorkArea.Height * 0.92;
        Title = title;
        UseLayoutRounding = true;
        FontFamily = Ui.Font("BodyFont");
        this.Color(BackgroundProperty, "BgBrush").Color(ForegroundProperty, "TextBrush");

        var stripe = new UniformGrid4();
        var titleBlock = Ui.Title(title, 22);
        titleBlock.Margin = new Thickness(0, 0, 0, 12);

        var content = new StackPanel { Margin = new Thickness(26, 20, 26, 22) };
        content.Children.Add(titleBlock);
        content.Children.Add(new ScrollViewer
        {
            Content = _body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = SystemParameters.WorkArea.Height * 0.65,
        });
        content.Children.Add(_buttons);

        var layout = new DockPanel();
        DockPanel.SetDock(stripe, Dock.Top);
        layout.Children.Add(stripe);
        layout.Children.Add(content);

        var frame = new Border { Child = layout, BorderThickness = new Thickness(2) };
        frame.Color(Border.BorderBrushProperty, "AccentBrush");
        Content = frame;

        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    public void AddText(string text, double size = 15, string brush = "TextBrush")
    {
        var block = Ui.Text(text, size, brush);
        block.Margin = new Thickness(0, 0, 0, 8);
        block.LineHeight = size * 1.45;
        _body.Children.Add(block);
    }

    public void AddContent(UIElement element) => _body.Children.Add(element);

    /// <summary>Adds a button. The first button is the main one and gets the keyboard focus.</summary>
    public Button AddButton(string text, bool primary = false, Func<bool>? beforeClose = null)
    {
        var index = _buttons.Children.Count;
        var button = Ui.Button(text, (_, _) =>
        {
            if (beforeClose is not null && !beforeClose()) return;
            Result = index;
            Close();
        }, primary ? "PrimaryButton" : "BaseButton");
        _buttons.Children.Add(button);
        if (index == 0) Loaded += (_, _) => button.Focus();
        return button;
    }

    /// <summary>The title for the log when the real title holds an app name (the log never lists the user's apps).</summary>
    public string? LogTitle { get; set; }

    public int ShowAndWait()
    {
        Log.Info("dialog", LogTitle ?? Title);
        ShowDialog();
        return Result;
    }

    /// <summary>A message with one OK button.</summary>
    public static void Message(Window? owner, string title, string text)
    {
        var dialog = new Dialog(owner, title);
        dialog.AddText(text);
        dialog.AddButton("OK", primary: true);
        dialog.ShowAndWait();
    }

    /// <summary>A question. Returns the index of the clicked button (0 = the first), or -1.</summary>
    public static int Ask(Window? owner, string title, string text, params string[] buttons) =>
        AskLogged(owner, title, null, text, buttons);

    /// <summary>
    /// A question whose title holds an app name: <paramref name="logTitle"/> goes to the log instead. It has its own
    /// name on purpose: as a second "Ask" with one more text, C# picked it for plain questions too, so the question
    /// text became a log title and every button moved one place (Cancel then did what the first button does).
    /// </summary>
    public static int AskLogged(Window? owner, string title, string? logTitle, string text, params string[] buttons)
    {
        var dialog = new Dialog(owner, title) { LogTitle = logTitle };
        dialog.AddText(text);
        for (var i = 0; i < buttons.Length; i++) dialog.AddButton(buttons[i], primary: i == 0);
        return dialog.ShowAndWait();
    }
}

/// <summary>The four-color family stripe at the top of every window.</summary>
public sealed class UniformGrid4 : System.Windows.Controls.Primitives.UniformGrid
{
    public UniformGrid4(double height = 3)
    {
        Rows = 4;
        Columns = 1;
        foreach (var key in new[] { "Stripe1Brush", "Stripe2Brush", "Stripe3Brush", "Stripe4Brush" })
            Children.Add(new Border { Height = height }.Color(Border.BackgroundProperty, key));
    }
}
