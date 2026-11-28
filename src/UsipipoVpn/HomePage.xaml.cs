using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.Windows.Storage.Pickers;
using UsipipoVpn.Core;
using UsipipoVpn.ViewModels;

namespace UsipipoVpn;

public sealed partial class HomePage : Page
{
    // Un solo ViewModel para toda la sesión: navegar a otra sección no debe perder el estado de la conexión.
    public HomeViewModel ViewModel { get; } = App.Home;
    public RoutesViewModel Routes { get; } = App.Routes;
    public Services.AppearanceSettings Look { get; } = App.Look;

    /// <summary>El estilo "área" (1) rellena bajo la línea; con "línea" (0) el relleno se oculta.</summary>
    public static Visibility AreaVisible(int chartStyle) => chartStyle == 1 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Cada pÃ¡gina crea su propia PointCollection: una instancia compartida entre la pÃ¡gina nueva y la anterior lanza ArgumentException (cierre 0xC000027B al volver a Inicio).</summary>
    public static PointCollection Pts((double X, double Y)[] points)
    {
        var collection = new PointCollection();
        foreach (var (x, y) in points) collection.Add(new Windows.Foundation.Point(x, y));
        return collection;
    }
    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        var index = int.Parse((string)((FrameworkElement)sender).Tag);
        Services.ThemeSetting.Save(index);
        Services.ThemeSetting.Apply(index);
        SyncTheme(index);
    }

    /// <summary>Hover y pulsado del botón de encendido con los pinceles vivos de la paleta (los estados del botón ignoran Background local).</summary>
    private void PowerBrushes()
    {
        var theme = ActualTheme;
        PowerButton.Resources["ButtonBackgroundPointerOver"] = Services.PaletteSetting.Live("UsipipoAccentHoverBrush", theme);
        PowerButton.Resources["ButtonBackgroundPressed"] = Services.PaletteSetting.Live("UsipipoAccentPressedBrush", theme);
        PowerButton.Resources["ButtonForegroundPointerOver"] = Services.PaletteSetting.Live("UsipipoOnAccentBrush", theme);
        PowerButton.Resources["ButtonForegroundPressed"] = Services.PaletteSetting.Live("UsipipoOnAccentBrush", theme);
    }

    private void SyncTheme(int index)
    {
        ThemeSystem.IsChecked = index == 0;
        ThemeLight.IsChecked = index == 1;
        ThemeDark.IsChecked = index == 2;
    }

    /// <summary>Los anillos fijos del mapa se ven algo más fuertes con el túnel activo (las ondas animadas hacen el resto).</summary>
    public static double RingOpacity(bool connected) => connected ? 0.3 : 0.12;

    private void Routes_Click(object sender, RoutedEventArgs e) => ((MainWindow)App.Window).GoTo("routes");

    // Animaciones: solo corren con la página visible y respetan "Mostrar animaciones" de Windows (consumo mínimo).
    private const double RegionRadiusDegrees = 22;
    private readonly bool animate = new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
    private readonly Storyboard[] ripples;
    private readonly Storyboard breathing, pinPulse;
    private Storyboard? regionFade;
    private bool ripplesOn, breathingOn;

    public HomePage()
    {
        InitializeComponent();
        SyncTheme(Services.ThemeSetting.Load());
        PowerBrushes();
        ActualThemeChanged += (_, _) => PowerBrushes();

        // Mapa de puntos de fondo: una sola geometría vectorial (celda = 1 unidad; el Viewbox la escala).
        var dots = new GeometryGroup();
        foreach (var (column, row) in WorldMap.LandCells())
            dots.Children.Add(new EllipseGeometry
            {
                Center = new Windows.Foundation.Point(column + 0.5, row + 0.5),
                RadiusX = 0.25,
                RadiusY = 0.25,
            });
        MapDots.Data = dots;

        // Ondas que salen del botón (una cada segundo), "respiración" del botón mientras conecta y latido del pin del servidor.
        ripples = [Ripple(RippleA, 0), Ripple(RippleB, 1), Ripple(RippleC, 2)];
        breathing = new Storyboard { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
        var power = ScaleOf(PowerButton);
        Animate(breathing, power, "ScaleX", 1, 1.1, 0.7);
        Animate(breathing, power, "ScaleY", 1, 1.1, 0.7);
        pinPulse = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        var pulse = ScaleOf(MapPulse);
        Animate(pinPulse, pulse, "ScaleX", 0.3, 1.6, 1.8);
        Animate(pinPulse, pulse, "ScaleY", 0.3, 1.6, 1.8);
        Animate(pinPulse, MapPulse, "Opacity", 0.8, 0, 1.8);

        // Sondeo de 1 s solo mientras la página está visible (consumo mínimo).
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += (_, _) => ViewModel.Tick();
        Loaded += (_, _) =>
        {
            timer.Start();
            ViewModel.PropertyChanged += OnViewModelChanged;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            timer.Stop();
            ViewModel.PropertyChanged -= OnViewModelChanged;
            foreach (var r in ripples) r.Stop();
            breathing.Stop();
            pinPulse.Stop();
            ripplesOn = breathingOn = false;
        };
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HomeViewModel.IsConnected) or nameof(HomeViewModel.IsBusy) or nameof(HomeViewModel.Geo)) Refresh();
    }

    private void Refresh()
    {
        var wantRipples = animate && ViewModel.IsConnected;
        if (wantRipples != ripplesOn)
        {
            foreach (var r in ripples) { if (wantRipples) r.Begin(); else r.Stop(); }
            ripplesOn = wantRipples;
        }

        var wantBreathing = animate && ViewModel.IsBusy;
        if (wantBreathing != breathingOn)
        {
            if (wantBreathing) breathing.Begin(); else breathing.Stop();
            breathingOn = wantBreathing;
        }

        UpdateRegion();
    }

    // Ilumina la región del servidor (celdas de tierra cercanas) y marca su posición con un pin que late.
    private void UpdateRegion()
    {
        regionFade?.Stop();
        pinPulse.Stop();

        if (ViewModel is not { IsConnected: true, Geo: { } geo })
        {
            MapRegion.Opacity = 0;
            MapPin.Opacity = 0;
            MapRegion.Data = null;
            return;
        }

        var region = new GeometryGroup();
        foreach (var (column, row) in WorldMap.NearLand(geo.Latitude, geo.Longitude, RegionRadiusDegrees))
            region.Children.Add(new EllipseGeometry
            {
                Center = new Windows.Foundation.Point(column + 0.5, row + 0.5),
                RadiusX = 0.42,
                RadiusY = 0.42,
            });
        MapRegion.Data = region;

        var (x, y) = ((geo.Longitude + 180) / 5, (90 - geo.Latitude) / 5); // celdas de 5°, como la rejilla del mapa
        Canvas.SetLeft(MapPin, x - 0.5);
        Canvas.SetTop(MapPin, y - 0.5);
        Canvas.SetLeft(MapPulse, x - 1.5);
        Canvas.SetTop(MapPulse, y - 1.5);
        MapPin.Opacity = 1;

        if (!animate) { MapRegion.Opacity = 0.55; return; }

        regionFade = new Storyboard();
        Animate(regionFade, MapRegion, "Opacity", 0, 0.55, 0.8);
        regionFade.Begin();
        pinPulse.Begin();
    }

    private static Storyboard Ripple(UIElement ring, double delaySeconds)
    {
        var board = new Storyboard { BeginTime = TimeSpan.FromSeconds(delaySeconds), RepeatBehavior = RepeatBehavior.Forever };
        var scale = ScaleOf(ring);
        Animate(board, scale, "ScaleX", 0.35, 1, 3);
        Animate(board, scale, "ScaleY", 0.35, 1, 3);
        Animate(board, ring, "Opacity", 0.6, 0, 3);
        return board;
    }

    private static ScaleTransform ScaleOf(UIElement element)
    {
        var scale = new ScaleTransform { ScaleX = 1, ScaleY = 1 };
        element.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        element.RenderTransform = scale;
        return scale;
    }

    private static void Animate(Storyboard board, DependencyObject target, string property, double from, double to, double seconds)
    {
        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = TimeSpan.FromSeconds(seconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        board.Children.Add(animation);
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsConnected || ViewModel.IsBusy) return;

        var picker = new FileOpenPicker(App.Window.AppWindow.Id) { FileTypeFilter = { ".conf" } };
        var result = await picker.PickSingleFileAsync();
        if (result is not null) ViewModel.ConfPath = result.Path;
    }
}
