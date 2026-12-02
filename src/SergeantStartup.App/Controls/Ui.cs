using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SergeantStartup.App.Controls;

/// <summary>
/// Small builders for the program's parts, so every page uses the same text sizes, cards, tags and buttons.
/// All colors are theme resources (they change at once with the theme).
/// </summary>
public static class Ui
{
    public static FontFamily Font(string key) => (FontFamily)Application.Current.Resources[key];

    public static T Color<T>(this T element, DependencyProperty property, string brushKey) where T : FrameworkElement
    {
        element.SetResourceReference(property, brushKey);
        return element;
    }

    /// <summary>Body text that wraps.</summary>
    public static TextBlock Text(string text, double size = 14, string brush = "TextBrush", bool strong = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = Font(strong ? "BodyStrongFont" : "BodyFont"),
        };
        return block.Color(TextBlock.ForegroundProperty, brush);
    }

    /// <summary>A stencil title.</summary>
    public static TextBlock Title(string text, double size = 28, string brush = "TextBrush")
    {
        var block = new TextBlock { Text = text, FontSize = size, FontFamily = Font("TitleFont"), TextWrapping = TextWrapping.Wrap };
        return block.Color(TextBlock.ForegroundProperty, brush);
    }

    /// <summary>The (i) mark: details on hover, so the page itself stays short.</summary>
    /// <summary>
    /// An on/off switch like on a phone: knob on the right and green = on, knob on the left and grey = off, with the
    /// word next to it. The click only asks for the change; the switch shows the new state after the change is done.
    /// </summary>
    public static Button Switch(bool on, RoutedEventHandler click, string tooltip)
    {
        var knob = new Ellipse
        {
            Width = 18,
            Height = 18,
            Margin = new Thickness(3, 0, 3, 0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left,
        };
        knob.Color(Shape.FillProperty, on ? "OnAccentBrush" : "MutedBrush");
        var track = new Border
        {
            Width = 50,
            Height = 28,
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1.5),
            Child = knob,
            VerticalAlignment = VerticalAlignment.Center,
        };
        track.Color(Border.BackgroundProperty, on ? "AccentBrush" : "InputBrush")
             .Color(Border.BorderBrushProperty, on ? "AccentBrush" : "LineBrush");

        var label = Text(on ? "On" : "Off", 14, on ? "TextBrush" : "MutedBrush", strong: true);
        label.Width = 30;
        label.TextAlignment = TextAlignment.Right;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(0, 0, 10, 0);

        var content = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent };
        content.Children.Add(label);
        content.Children.Add(track);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
        var button = new Button
        {
            Content = content,
            Template = template,
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = tooltip,
            VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(button, on ? "On" : "Off");
        button.Click += click;
        return button;
    }

    public static ContentControl Info(string tooltip)
    {
        var mark = new ContentControl { ToolTip = tooltip };
        mark.SetResourceReference(FrameworkElement.StyleProperty, "InfoMark");
        return mark;
    }

    public static Border Card(UIElement child, Thickness? padding = null)
    {
        var card = new Border
        {
            Child = child,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(4),
            Padding = padding ?? new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 0, 0, 10),
        };
        card.Color(Border.BackgroundProperty, "CardBrush").Color(Border.BorderBrushProperty, "LineBrush");
        return card;
    }

    /// <summary>A small labeled tag. Every tag explains itself on hover.</summary>
    public static Border Tag(string text, string foreground, string background, string tooltip)
    {
        var label = new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontSize = 11,
            FontFamily = Font("TitleFont"),
            VerticalAlignment = VerticalAlignment.Center,
        }.Color(TextBlock.ForegroundProperty, foreground);
        var tag = new Border
        {
            Child = label,
            CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 6, 6),
            ToolTip = tooltip,
            Cursor = System.Windows.Input.Cursors.Help,
        };
        ToolTipService.SetInitialShowDelay(tag, 150);
        ToolTipService.SetShowDuration(tag, 60000);
        return tag.Color(Border.BackgroundProperty, background).Color(Border.BorderBrushProperty, foreground);
    }

    public static Button Button(string text, RoutedEventHandler click, string style = "BaseButton", string? tooltip = null)
    {
        var button = new Button { Content = text, ToolTip = tooltip };
        button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += click;
        return button;
    }

    /// <summary>Buttons wrap to the next line when there is no room.</summary>
    public static WrapPanel Buttons(params UIElement[] buttons)
    {
        var panel = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in buttons) panel.Children.Add(b);
        return panel;
    }

    /// <summary>A heading with its (i) mark and one short line under it.</summary>
    public static StackPanel Header(string title, string info, TextBlock subtitle)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Title(title, 30));
        row.Children.Add(Info(info));
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        header.Children.Add(new WrapPanel { Children = { row } });
        subtitle.Margin = new Thickness(0, 4, 0, 0);
        header.Children.Add(subtitle);
        return header;
    }

    /// <summary>A gear drawn from simple shapes (8 teeth and a hole), in the given brush.</summary>
    public static Path Gear(double size, string brush)
    {
        const int teeth = 8;
        double c = size / 2, outer = size / 2, inner = size * 0.36;
        var figure = new PathFigure { IsClosed = true, IsFilled = true };
        var first = true;
        for (var t = 0; t < teeth; t++)
        {
            var a = t * 360.0 / teeth;
            foreach (var (angle, radius) in new[] { (a - 15, inner), (a - 8, outer), (a + 8, outer), (a + 15, inner) })
            {
                var rad = angle * Math.PI / 180;
                var point = new Point(c + radius * Math.Cos(rad), c + radius * Math.Sin(rad));
                if (first) { figure.StartPoint = point; first = false; }
                else figure.Segments.Add(new LineSegment(point, true));
            }
        }
        var body = new PathGeometry(new[] { figure });
        var hole = new EllipseGeometry(new Point(c, c), size * 0.15, size * 0.15);
        var gear = new CombinedGeometry(GeometryCombineMode.Exclude, body, hole);
        gear.Freeze();
        var path = new Path { Data = gear, Width = size, Height = size, Stretch = Stretch.None };
        return path.Color(Shape.FillProperty, brush);
    }
}
