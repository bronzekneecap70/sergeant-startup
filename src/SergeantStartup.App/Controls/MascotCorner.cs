using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using SergeantStartup.App.Services;
using SergeantStartup.Core;

namespace SergeantStartup.App.Controls;

/// <summary>
/// Sgt. Bootstrap in the bottom-right corner: full body with an idle bounce, and his speech bubble above him.
/// The bubble pops in and the text types in (and shakes). He has his own column, so he never covers a button.
/// Size: about a quarter of the window height, 180 to 300 units, at a whole pixel scale (family rule).
/// </summary>
public sealed class MascotCorner : Grid
{
    private const double BubbleWidth = 290;

    private readonly Image _body = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
    private readonly TranslateTransform _bounce = new();
    private readonly Border _bubble;
    private readonly ShakyText _speech = new() { FontSize = 12 };
    private readonly Path _tail;
    private readonly ScaleTransform _pop = new(1, 1);
    private readonly DispatcherTimer _idle = new();
    private readonly Random _random = new();
    private int _scale = 3;

    public MascotCorner()
    {
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Bottom;
        RenderOptions.SetBitmapScalingMode(_body, BitmapScalingMode.NearestNeighbor);
        _body.RenderTransform = _bounce;
        _body.HorizontalAlignment = HorizontalAlignment.Right;
        _body.ToolTip = "Sgt. Bootstrap, your drill sergeant for startup apps. He yells, but he only suggests: you give the orders.";

        _speech.SetResourceReference(ShakyText.ForegroundProperty, "InkBrush");
        _speech.Shake = Settings.Current.ShakingText;
        _bubble = new Border
        {
            Child = _speech,
            BorderThickness = new Thickness(3),
            Padding = new Thickness(14, 12, 14, 8),
            MaxWidth = BubbleWidth,
            HorizontalAlignment = HorizontalAlignment.Right,
            RenderTransform = _pop,
            RenderTransformOrigin = new Point(0.85, 1),
        };
        _bubble.Color(Border.BackgroundProperty, "BubbleBrush").Color(Border.BorderBrushProperty, "AccentBrush");

        _tail = new Path
        {
            Data = Geometry.Parse("M 0,0 L 20,0 L 4,16 Z"),
            StrokeThickness = 3,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, -3, 0, 4),
        };
        _tail.Color(Shape.FillProperty, "BubbleBrush").Color(Shape.StrokeProperty, "AccentBrush");

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        stack.Children.Add(_bubble);
        stack.Children.Add(_tail);
        stack.Children.Add(_body);
        Children.Add(stack);

        _idle.Tick += (_, _) => SayIdle();
        Loaded += (_, _) => { StartBounce(); RestartIdle(); };
        Unloaded += (_, _) => _idle.Stop();
        Refresh();
    }

    /// <summary>The width the corner needs (bubble or body, whichever is wider).</summary>
    public double NeededWidth => Math.Max(BubbleWidth, Art.Size.Width * _scale);

    /// <summary>Sizes the body for the window's inner height.</summary>
    public void FitTo(double innerHeight)
    {
        var scale = MascotSize.Scale(innerHeight, Art.Size.SpriteHeight);
        if (scale == _scale && _body.Width > 0) return;
        _scale = scale;
        Refresh();
        StartBounce();
    }

    /// <summary>Loads the body for the costume of today and the current size.</summary>
    public void Refresh()
    {
        _body.Source = Art.FullBody;
        _body.Width = Art.Size.Width * _scale;
        _body.Height = Art.Size.Height * _scale;
        // The tail points at his head.
        _tail.Margin = new Thickness(0, -3, Math.Max(0, (Art.Size.Width - Art.Size.HeadCenterX) * _scale - 6), 2);
        _speech.Shake = Settings.Current.ShakingText;
    }

    /// <summary>He says something: the bubble pops in and the text types in.</summary>
    public void Say(string text)
    {
        _speech.Text = text;
        var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 };
        var grow = new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease };
        _pop.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        _pop.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        _bubble.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        RestartIdle();
    }

    /// <summary>Shows the whole bubble at once, without animation (screenshots).</summary>
    public void Settle()
    {
        _pop.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _pop.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _bubble.BeginAnimation(OpacityProperty, null);
        _bounce.BeginAnimation(TranslateTransform.YProperty, null);
        _speech.Finish();
    }

    /// <summary>The greeting: the holiday line in costume, otherwise the catchphrase.</summary>
    public string Greeting => Art.Holiday != Holiday.None ? Sayings.ForHoliday(Art.Holiday)[0] : Sayings.Catchphrase;

    private void SayIdle()
    {
        var holiday = Art.Holiday;
        var lines = holiday != Holiday.None && _random.Next(2) == 0 ? Sayings.ForHoliday(holiday) : Sayings.Idle;
        var line = lines[_random.Next(lines.Count)];
        if (line == _speech.Text) line = lines[(Array.IndexOf(lines.ToArray(), line) + 1) % lines.Count];
        Say(line);
    }

    private void RestartIdle()
    {
        _idle.Stop();
        _idle.Interval = TimeSpan.FromSeconds(30 + _random.Next(31)); // one saying every 30 to 60 seconds
        if (IsLoaded) _idle.Start();
    }

    private void StartBounce()
    {
        // A one-pixel idle bounce, in whole art pixels so the pixel art stays sharp.
        var bounce = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromMilliseconds(1200) };
        bounce.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        bounce.KeyFrames.Add(new DiscreteDoubleKeyFrame(-_scale, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600))));
        _bounce.BeginAnimation(TranslateTransform.YProperty, bounce);
    }
}
