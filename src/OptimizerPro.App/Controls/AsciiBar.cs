using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OptimizerPro.App.Controls;

/// <summary>
/// A progress indicator drawn as literal ASCII: <c>[####........]</c>. No shapes, no
/// animation, one text run per frame, so it costs almost nothing to redraw.
/// </summary>
public class AsciiBar : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<AsciiBar, double>(nameof(Value), 0d);

    public static readonly StyledProperty<int> CellsProperty =
        AvaloniaProperty.Register<AsciiBar, int>(nameof(Cells), 20);

    public static readonly StyledProperty<string> FilledGlyphProperty =
        AvaloniaProperty.Register<AsciiBar, string>(nameof(FilledGlyph), "#");

    public static readonly StyledProperty<string> EmptyGlyphProperty =
        AvaloniaProperty.Register<AsciiBar, string>(nameof(EmptyGlyph), ".");

    public static readonly StyledProperty<IBrush?> BarForegroundProperty =
        AvaloniaProperty.Register<AsciiBar, IBrush?>(nameof(BarForeground));

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        AvaloniaProperty.Register<AsciiBar, FontFamily>(nameof(FontFamily), FontFamily.Default);

    public static readonly StyledProperty<double> FontSizeProperty =
        AvaloniaProperty.Register<AsciiBar, double>(nameof(FontSize), 12d);

    static AsciiBar()
    {
        AffectsRender<AsciiBar>(ValueProperty, CellsProperty, FilledGlyphProperty, EmptyGlyphProperty,
            BarForegroundProperty, FontFamilyProperty, FontSizeProperty);
        AffectsMeasure<AsciiBar>(CellsProperty, FilledGlyphProperty, EmptyGlyphProperty, FontFamilyProperty, FontSizeProperty);
    }

    /// <summary>Progress between 0 and 1.</summary>
    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>How many character cells wide the bar is, excluding the brackets.</summary>
    public int Cells
    {
        get => GetValue(CellsProperty);
        set => SetValue(CellsProperty, value);
    }

    public string FilledGlyph
    {
        get => GetValue(FilledGlyphProperty);
        set => SetValue(FilledGlyphProperty, value);
    }

    public string EmptyGlyph
    {
        get => GetValue(EmptyGlyphProperty);
        set => SetValue(EmptyGlyphProperty, value);
    }

    public IBrush? BarForeground
    {
        get => GetValue(BarForegroundProperty);
        set => SetValue(BarForegroundProperty, value);
    }

    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    private string BuildText()
    {
        int cells = Math.Clamp(Cells, 1, 200);
        double value = double.IsNaN(Value) ? 0 : Math.Clamp(Value, 0, 1);
        int filled = (int)Math.Round(value * cells, MidpointRounding.AwayFromZero);

        var text = new System.Text.StringBuilder(cells + 2);
        text.Append('[');
        for (int i = 0; i < cells; i++)
        {
            text.Append(i < filled ? FilledGlyph : EmptyGlyph);
        }

        text.Append(']');
        return text.ToString();
    }

    private FormattedText BuildFormattedText()
    {
        var brush = BarForeground ?? Brushes.Gray;
        return new FormattedText(BuildText(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily), FontSize, brush);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var text = BuildFormattedText();
        return new Size(Math.Ceiling(text.Width), Math.Ceiling(text.Height));
    }

    public override void Render(DrawingContext context)
    {
        context.DrawText(BuildFormattedText(), new Point(0, 0));
    }
}
