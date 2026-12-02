using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace OptimizerPro.App.Views;

public partial class StartupView : UserControl
{
    public StartupView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
