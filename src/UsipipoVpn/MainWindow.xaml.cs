using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using UsipipoVpn.Core;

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

        // Por debajo de ~760 px Inicio se rompe (panel del mapa aplastado, pestanas ocultas, S26): se fija un minimo (escalado por DPI).
        if (AppWindow.Presenter is OverlappedPresenter presenter && Content is FrameworkElement root)
            root.Loaded += (_, _) =>
            {
                var scale = root.XamlRoot.RasterizationScale;
                presenter.PreferredMinimumWidth = (int)(760 * scale);
                presenter.PreferredMinimumHeight = (int)(560 * scale);
            };

        Nav.SelectedItem = Nav.Items[0];
        InitTray();
        _ = CheckForUpdateAsync();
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
        Nav.SelectedItem = Nav.Items.First(i => (string)i.Tag == tag);

    // Acerca de y Ajustes viven en el lado derecho de la barra: no son pestañas, así que se quita la selección.
    private void Extra_Click(object sender, RoutedEventArgs e)
    {
        Nav.SelectedItem = null;
        ContentFrame.Navigate((string)((Button)sender).Tag == "about" ? typeof(AboutPage) : typeof(SettingsPage));
    }

    private void Nav_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var page = (sender.SelectedItem?.Tag as string) switch
        {
            "home" => typeof(HomePage),
            "routes" => typeof(RoutesPage),
            "logs" => typeof(LogsPage),
            _ => null,
        };
        if (page is not null) ContentFrame.Navigate(page);
    }
    // Aviso (no automatico): si hay una release mas nueva se muestra; el usuario decide si abrir la pagina de descarga.
    private string _updateUrl = UpdateCheck.ReleasesPage;

    private async Task CheckForUpdateAsync()
    {
        var info = await Services.UpdateService.CheckAsync();
        if (info is null) return;
        _updateUrl = info.Url;
        UpdateBar.Title = "Hay una actualización disponible";
        UpdateBar.Message = $"uSipipo VPN {info.Version} ya está disponible (tienes la {Services.UpdateService.Current()}).";
        UpdateBar.IsOpen = true;
        App.Log.Info($"Actualización disponible: {info.Version}");
    }

    private async void Update_Click(object sender, RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri(_updateUrl));
}
