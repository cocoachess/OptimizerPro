using Avalonia;
using Avalonia.Controls.Primitives;
using OptimizerPro.Core.Models;

namespace OptimizerPro.App.Controls;

/// <summary>
/// The one-line safety signal every operation carries: <c>[ safe ]</c>, <c>[ caution ]</c>
/// or <c>[ protected ]</c>, optionally followed by a short plain-language note. Only the
/// colour changes between levels, so the chip stays as quiet as the rest of the interface.
/// </summary>
public class RiskChip : TemplatedControl
{
    public static readonly StyledProperty<RiskLevel> LevelProperty =
        AvaloniaProperty.Register<RiskChip, RiskLevel>(nameof(Level));

    /// <summary>Optional trailing wording, e.g. "safe to turn off".</summary>
    public static readonly StyledProperty<string> NoteProperty =
        AvaloniaProperty.Register<RiskChip, string>(nameof(Note), string.Empty);

    public static readonly DirectProperty<RiskChip, string> DisplayProperty =
        AvaloniaProperty.RegisterDirect<RiskChip, string>(nameof(Display), o => o.Display);

    public static readonly DirectProperty<RiskChip, bool> HasNoteProperty =
        AvaloniaProperty.RegisterDirect<RiskChip, bool>(nameof(HasNote), o => o.HasNote);

    private string _display = "[ safe ]";
    private bool _hasNote;

    public RiskLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public string Note
    {
        get => GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    /// <summary>The bracket label the template shows for the current level.</summary>
    public string Display
    {
        get => _display;
        private set => SetAndRaise(DisplayProperty, ref _display, value);
    }

    public bool HasNote
    {
        get => _hasNote;
        private set => SetAndRaise(HasNoteProperty, ref _hasNote, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == LevelProperty) Update();
        if (change.Property == NoteProperty) HasNote = !string.IsNullOrWhiteSpace(Note);
    }

    private void Update()
    {
        Display = Level switch
        {
            RiskLevel.Safe => "[ safe ]",
            RiskLevel.Caution => "[ caution ]",
            _ => "[ protected ]",
        };

        SetClass(":safe", Level == RiskLevel.Safe);
        SetClass(":caution", Level == RiskLevel.Caution);
        SetClass(":protected", Level == RiskLevel.Protected);
    }

    private void SetClass(string name, bool on)
    {
        if (on) PseudoClasses.Add(name);
        else PseudoClasses.Remove(name);
    }
}
