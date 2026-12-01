using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SergeantStartup.App.Controls;

/// <summary>
/// The Sergeant's speech: ALL CAPS pixel letters that type in one by one, and then keep shaking a little,
/// because he always yells. Each letter jumps by up to one art pixel every 50 ms. "Shaking text" in the gear menu
/// turns the shaking off (the letters still type in).
/// </summary>
public sealed class ShakyText : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(ShakyText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
            (d, _) => ((ShakyText)d).Restart()));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(ShakyText),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((ShakyText)d)._glyphs.Clear()));

    public static readonly DependencyProperty FontSizeProperty = DependencyProperty.Register(
        nameof(FontSize), typeof(double), typeof(ShakyText),
        new FrameworkPropertyMetadata(11.0, FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((ShakyText)d)._glyphs.Clear()));

    private const int CharsPerTick = 2;

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Dictionary<char, FormattedText> _glyphs = new();
    private List<string> _lines = new();
    private int _shown;
    private int _tick;
    private bool _shake = true;

    public ShakyText()
    {
        _timer.Tick += (_, _) => OnTick();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>False keeps the letters still.</summary>
    public bool Shake
    {
        get => _shake;
        set
        {
            _shake = value;
            if (IsLoaded) _timer.Start();
            InvalidateVisual();
        }
    }

    /// <summary>Shows the whole text at once (used for screenshots).</summary>
    public void Finish()
    {
        _shown = int.MaxValue;
        InvalidateVisual();
    }

    private string Upper => (Text ?? "").ToUpperInvariant();

    private void Restart()
    {
        _shown = 0;
        if (IsLoaded) _timer.Start();
    }

    private void OnTick()
    {
        _tick++;
        var typing = _shown < Upper.Length;
        if (typing) _shown += CharsPerTick;
        if (!typing && !_shake)
        {
            _timer.Stop();
            InvalidateVisual();
            return;
        }
        InvalidateVisual();
    }

    private double Advance => Glyph('M').WidthIncludingTrailingWhitespace;

    private double LineHeight => Math.Round(FontSize * 1.8);

    private FormattedText Glyph(char c)
    {
        if (_glyphs.TryGetValue(c, out var glyph)) return glyph;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        glyph = new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Ui.Font("PixelFont"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), FontSize, Foreground, dpi);
        _glyphs[c] = glyph;
        return glyph;
    }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? 280 : available.Width;
        var perLine = Math.Max(4, (int)Math.Floor(width / Advance));
        _lines = Wrap(Upper, perLine);
        var longest = _lines.Count == 0 ? 0 : _lines.Max(l => l.Length);
        return new Size(longest * Advance, _lines.Count * LineHeight);
    }

    /// <summary>Word wrap for a fixed-width font. A word longer than a line is cut.</summary>
    public static List<string> Wrap(string text, int perLine)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = "";
            foreach (var raw in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var word = raw;
                while (word.Length > perLine)
                {
                    if (line.Length > 0) { lines.Add(line); line = ""; }
                    lines.Add(word[..perLine]);
                    word = word[perLine..];
                }
                if (line.Length == 0) line = word;
                else if (line.Length + 1 + word.Length <= perLine) line += " " + word;
                else { lines.Add(line); line = word; }
            }
            lines.Add(line);
        }
        return lines;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var advance = Advance;
        var unit = Math.Max(1, Math.Round(FontSize / 8)); // one pixel of the 8x8 pixel font
        var index = 0;
        for (var row = 0; row < _lines.Count; row++)
        {
            var line = _lines[row];
            for (var col = 0; col < line.Length; col++, index++)
            {
                if (index >= _shown) return;
                var c = line[col];
                if (c == ' ') continue;
                double dx = 0, dy = 0;
                if (_shake)
                {
                    var hash = unchecked((uint)(index * 7919 + (_tick + index) * 104729) * 2654435761u);
                    dx = ((int)(hash % 3) - 1) * unit * 0.4;
                    dy = ((int)((hash >> 8) % 3) - 1) * unit * 0.6;
                }
                dc.DrawText(Glyph(c), new Point(col * advance + dx, row * LineHeight + dy));
            }
            index++; // the line break counts as one step of the typewriter
        }
    }
}
