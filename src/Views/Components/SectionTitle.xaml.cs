using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AiteProfiles.Views.Components;

public sealed partial class SectionTitle : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(string),
        typeof(SectionTitle),
        new PropertyMetadata(string.Empty));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public SectionTitle()
    {
        this.InitializeComponent();
    }
}
