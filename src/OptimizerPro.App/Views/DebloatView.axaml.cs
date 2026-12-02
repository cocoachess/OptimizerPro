using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace OptimizerPro.App.Views;

public partial class DebloatView : UserControl
{
    public DebloatView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
