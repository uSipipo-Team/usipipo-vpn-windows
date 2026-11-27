using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace UsipipoVpn;

/// <summary>Ventana principal: barra de título, navegación lateral y el marco que aloja las páginas.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        Nav.SelectedItem = Nav.MenuItems[0];
    }

    // SelectionChanged (no ItemInvoked): es la forma fiable de navegar con NavigationView.
    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var page = args.IsSettingsSelected ? typeof(SettingsPage) : (args.SelectedItem as NavigationViewItem)?.Tag switch
        {
            "home" => typeof(HomePage),
            "routes" => typeof(RoutesPage),
            "logs" => typeof(LogsPage),
            "about" => typeof(AboutPage),
            _ => null,
        };
        if (page is not null) ContentFrame.Navigate(page);
    }
}
