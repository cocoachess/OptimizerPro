using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace OptimizerPro.App.Views;

public partial class StorageView : UserControl
{
    public StorageView()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
