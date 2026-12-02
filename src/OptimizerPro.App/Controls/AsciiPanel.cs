using Avalonia;
using Avalonia.Controls;

namespace OptimizerPro.App.Controls;

/// <summary>
/// A single-line box-drawn panel whose title sits inside the top border, the way btop,
/// lazygit and k9s draw their panels. The frame uses box-drawing glyphs at the corners and
/// hairlines along the edges, so it stays crisp at any width.
/// </summary>
public class AsciiPanel : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<AsciiPanel, string?>(nameof(Title));

    /// <summary>Optional right-aligned note in the top border, e.g. a size or a count.</summary>
    public static readonly StyledProperty<string?> MetaProperty =
        AvaloniaProperty.Register<AsciiPanel, string?>(nameof(Meta));

    public static readonly DirectProperty<AsciiPanel, bool> HasTitleProperty =
        AvaloniaProperty.RegisterDirect<AsciiPanel, bool>(nameof(HasTitle), o => o.HasTitle);

    public static readonly DirectProperty<AsciiPanel, bool> HasMetaProperty =
        AvaloniaProperty.RegisterDirect<AsciiPanel, bool>(nameof(HasMeta), o => o.HasMeta);

    private bool _hasTitle;
    private bool _hasMeta;

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Meta
    {
        get => GetValue(MetaProperty);
        set => SetValue(MetaProperty, value);
    }

    public bool HasTitle
    {
        get => _hasTitle;
        private set => SetAndRaise(HasTitleProperty, ref _hasTitle, value);
    }

    public bool HasMeta
    {
        get => _hasMeta;
        private set => SetAndRaise(HasMetaProperty, ref _hasMeta, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TitleProperty) HasTitle = !string.IsNullOrEmpty(Title);
        if (change.Property == MetaProperty) HasMeta = !string.IsNullOrEmpty(Meta);
    }
}
