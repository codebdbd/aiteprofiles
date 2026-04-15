using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AiteProfiles.Views.Components;

public sealed partial class StartActionBar : UserControl
{
    public StartActionBar()
    {
        this.InitializeComponent();
    }

    public event RoutedEventHandler? StartClick;

    private void HandleStartClick(object sender, RoutedEventArgs e) => StartClick?.Invoke(sender, e);
}
