using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
        InitTray();

        // El elemento integrado toma el texto del idioma de recursos (inglés, no hay .resw): se fija en español.
        Nav.Loaded += (_, _) => { if (Nav.SettingsItem is NavigationViewItem s) { s.Content = "Ajustes"; AutomationProperties.SetName(s, "Ajustes"); } };
    }

    // Cerrar la ventana la oculta a la bandeja; solo "Salir" del menú la cierra de verdad.
    // Salir con el túnel activo no lo desconecta: SyncWithAdapter lo recupera al reabrir la app.
    private bool _exiting;

    private void InitTray()
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        var tray = new Services.TrayIcon(hwnd, Path.Combine(assets, "AppIcon.ico"), Path.Combine(assets, "TrayConnected.ico"),
            onOpen: () => { AppWindow.Show(); Activate(); },
            onExit: () => { _exiting = true; Close(); });

        var home = App.Home;
        void Refresh() => tray.Update(home.IsConnected,
            home.IsConnected && home.Traffic.Length > 0 ? $"uSipipo VPN · {home.Status}\n{home.Traffic}" : $"uSipipo VPN · {home.Status}");
        home.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(home.IsConnected) or nameof(home.Status) or nameof(home.Traffic)) Refresh();
        };
        Refresh();

        AppWindow.Closing += (_, a) => { if (!_exiting) { a.Cancel = true; AppWindow.Hide(); } };
        Closed += (_, _) => tray.Dispose();
    }

    /// <summary>Navega a una sección por su Tag (lo usa la tarjeta de Rutas de Inicio).</summary>
    public void GoTo(string tag) =>
        Nav.SelectedItem = Nav.MenuItems.OfType<NavigationViewItem>().First(i => (string)i.Tag == tag);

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
