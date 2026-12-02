using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace OptimizerPro.App.Controls;

/// <summary>
/// A checkbox drawn with text: <c>[x]</c> when on, <c>[ ]</c> when off — the terminal
/// convention for selection. Used for list selection and, with different labels, for the
/// on/off switches in Settings.
/// </summary>
public class AsciiCheck : ToggleButton
{
    public static readonly StyledProperty<string> OnTextProperty =
        AvaloniaProperty.Register<AsciiCheck, string>(nameof(OnText), "[x]");

    public static readonly StyledProperty<string> OffTextProperty =
        AvaloniaProperty.Register<AsciiCheck, string>(nameof(OffText), "[ ]");

    public static readonly DirectProperty<AsciiCheck, string> DisplayProperty =
        AvaloniaProperty.RegisterDirect<AsciiCheck, string>(nameof(Display), o => o.Display);

    private string _display = "[ ]";

    public string OnText
    {
        get => GetValue(OnTextProperty);
        set => SetValue(OnTextProperty, value);
    }

    public string OffText
    {
        get => GetValue(OffTextProperty);
        set => SetValue(OffTextProperty, value);
    }

    /// <summary>The label the template shows; changes with the checked state.</summary>
    public string Display
    {
        get => _display;
        private set => SetAndRaise(DisplayProperty, ref _display, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsCheckedProperty || change.Property == OnTextProperty || change.Property == OffTextProperty)
        {
            Display = IsChecked == true ? OnText : OffText;
        }
    }
}
