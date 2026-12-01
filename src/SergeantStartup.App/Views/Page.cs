using System.Windows;
using System.Windows.Controls;
using SergeantStartup.App.Controls;

namespace SergeantStartup.App.Views;

/// <summary>A page (tab) of the main window: its content, its footer line and its footer buttons.</summary>
public abstract class Page
{
    protected Page(MainWindow host)
    {
        Host = host;
        FooterLine.TextTrimming = TextTrimming.None;
    }

    protected MainWindow Host { get; }

    public abstract string Name { get; }

    /// <summary>The page itself (header and list).</summary>
    public Grid Content { get; } = new();

    /// <summary>One short line on the left of the footer.</summary>
    public TextBlock FooterLine { get; } = Ui.Text("", 13.5, "MutedBrush");

    /// <summary>The footer buttons (right side, they wrap).</summary>
    public WrapPanel FooterButtons { get; } = new() { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, -8, 0) };

    /// <summary>Called when the page opens. Returns what the Sergeant says.</summary>
    public abstract string Open();

    /// <summary>A page body: header on top, list below that scrolls.</summary>
    protected static Grid Layout(UIElement header, UIElement list)
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(header);
        var scroll = new ScrollViewer
        {
            Content = list,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 8, 0),
            Focusable = false,
        };
        Grid.SetRow(scroll, 1);
        grid.Children.Add(scroll);
        return grid;
    }
}
