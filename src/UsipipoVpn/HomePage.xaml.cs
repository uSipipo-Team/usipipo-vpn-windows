using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using UsipipoVpn.ViewModels;

namespace UsipipoVpn;

public sealed partial class HomePage : Page
{
    // Un solo ViewModel para toda la sesión: navegar a otra sección no debe perder el estado de la conexión.
    public HomeViewModel ViewModel { get; } = App.Home;
    public RoutesViewModel Routes { get; } = App.Routes;

    /// <summary>Los anillos del mapa se ven fuertes solo con el túnel activo.</summary>
    public static double RingOpacity(bool connected) => connected ? 0.7 : 0.15;

    private void Routes_Click(object sender, RoutedEventArgs e) => ((MainWindow)App.Window).GoTo("routes");

    public HomePage()
    {
        InitializeComponent();

        // Mapa de puntos de fondo: una sola geometría vectorial (celda = 1 unidad; el Viewbox la escala).
        var dots = new Microsoft.UI.Xaml.Media.GeometryGroup();
        foreach (var (column, row) in Core.WorldMap.LandCells())
            dots.Children.Add(new Microsoft.UI.Xaml.Media.EllipseGeometry
            {
                Center = new Windows.Foundation.Point(column + 0.5, row + 0.5),
                RadiusX = 0.25,
                RadiusY = 0.25,
            });
        MapDots.Data = dots;

        // Sondeo de 1 s solo mientras la página está visible (consumo mínimo).
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) => ViewModel.Tick();
        Loaded += (_, _) => timer.Start();
        Unloaded += (_, _) => timer.Stop();
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsConnected || ViewModel.IsBusy) return;

        var picker = new FileOpenPicker(App.Window.AppWindow.Id) { FileTypeFilter = { ".conf" } };
        var result = await picker.PickSingleFileAsync();
        if (result is not null) ViewModel.ConfPath = result.Path;
    }
}
