using Microsoft.UI.Xaml.Controls;
using UsipipoVpn.Services;

namespace UsipipoVpn;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        InitializeComponent();
        ThemeChoice.SelectedIndex = ThemeSetting.Load();
    }

    private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ThemeChoice.SelectedIndex < 0) return;
        ThemeSetting.Save(ThemeChoice.SelectedIndex);
        ThemeSetting.Apply(ThemeChoice.SelectedIndex);
    }
}
