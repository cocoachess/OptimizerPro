using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace OptimizerPro.App.Views;

public partial class PerformanceView : UserControl
{
    public PerformanceView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
