using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UsipipoVpn.Core;
using UsipipoVpn.Services;
using Windows.ApplicationModel;

namespace UsipipoVpn;

/// <summary>Ajustes: paleta, estilo de gráfica, datos visibles en Inicio, bloqueo de anuncios (varias listas + reglas propias) y sistema (inicio con Windows, conexión automática). El tema claro/oscuro está en Inicio.</summary>
public sealed partial class SettingsPage : Page
{
    public AppearanceSettings Look { get; } = App.Look;

    // true mientras se carga el estado o se aplica un cambio: evita que Toggled se reentre al fijar IsOn por código.
    private bool loading = true;

    public SettingsPage()
    {
        InitializeComponent();

        // Selector de paletas: muestras de 4 colores + título y descripción (construido en código para no necesitar conversores).
        foreach (var palette in Palettes.All)
        {
            var swatches = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            foreach (var hex in palette.Swatches)
                swatches.Children.Add(new Border
                {
                    Width = 18, Height = 18, CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(PaletteSetting.Parse(hex)),
                    BorderBrush = PaletteSetting.Live("UsipipoCardStrokeBrush", ActualTheme), BorderThickness = new Thickness(1),
                });

            var tile = new StackPanel { Spacing = 6 };
            tile.Children.Add(swatches);
            tile.Children.Add(new TextBlock { Text = palette.Title });
            tile.Children.Add(new TextBlock { Text = palette.Description, FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
            PaletteList.Items.Add(new GridViewItem { Content = tile, Tag = palette.Id, Padding = new Thickness(12) });
        }
        PaletteList.SelectedIndex = Math.Max(0, Palettes.All.ToList().FindIndex(p => p.Id == Look.PaletteId));

        // Una casilla por lista: se pueden activar varias a la vez (el filtro une todas).
        foreach (var source in AdBlock.Sources)
        {
            var label = new StackPanel { Spacing = 0 };
            label.Children.Add(new TextBlock { Text = source.Title });
            label.Children.Add(new TextBlock { Text = source.Description, FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
            var box = new CheckBox { IsChecked = Look.IsSourceOn(source.Id), Tag = source.Id, Content = label };
            AutomationProperties.SetAutomationId(box, "SettingsAdBlockSource_" + source.Id);
            AutomationProperties.SetName(box, source.Title);
            box.Click += Source_Click;
            SourceList.Children.Add(box);
        }
        RulesBox.MaxLength = AdBlock.MaxRulesLength;
        RulesBox.Text = Look.AdBlockRules ?? "";

        _ = LoadStartupAsync();
    }

    private void Palette_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PaletteList.SelectedItem is GridViewItem { Tag: string id }) Look.PaletteId = id;
    }

    private void Source_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: string id } box) Look.SetSource(id, box.IsChecked == true);
    }

    private void Rules_TextChanged(object sender, TextChangedEventArgs e) => Look.AdBlockRules = AdBlock.NormalizeRules(RulesBox.Text);

    // Descarga ahora las listas activas (sin esperar a los 3 días de la caché). El filtro en marcha no cambia hasta la próxima conexión.
    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        UpdateRing.IsActive = true;
        UpdateInfo.Text = "Descargando listas…";
        try
        {
            var filter = await BlocklistStore.BuildAsync(Look.AdBlockSources, Look.AdBlockRules, App.Log, refresh: true, force: true);
            UpdateInfo.Text = filter.Count == 0
                ? "No hay listas activas o no se pudo descargar ninguna (mira Registros)."
                : $"Listas al día: {filter.Count:N0} dominios en total. Se aplican en la próxima conexión.";
        }
        finally
        {
            UpdateRing.IsActive = false;
            UpdateButton.IsEnabled = true;
        }
    }

    private async Task LoadStartupAsync()
    {
        var state = await StartupSetting.GetStateAsync();
        StartupSwitch.IsEnabled = state is not null && state != StartupTaskState.DisabledByPolicy;
        StartupSwitch.IsOn = StartupSetting.IsOn(state);
        ShowStartupInfo(state);
        loading = false;
    }

    private async void Startup_Toggled(object sender, RoutedEventArgs e)
    {
        if (loading) return;
        loading = true;
        var state = await StartupSetting.SetAsync(StartupSwitch.IsOn);
        StartupSwitch.IsOn = StartupSetting.IsOn(state);
        ShowStartupInfo(state);
        loading = false;
    }

    private void ShowStartupInfo(StartupTaskState? state)
    {
        StartupInfo.Text = state switch
        {
            null => "Solo disponible en la aplicación instalada (MSIX).",
            StartupTaskState.DisabledByUser => "Windows lo tiene desactivado: actívalo en Configuración → Aplicaciones → Inicio.",
            StartupTaskState.DisabledByPolicy or StartupTaskState.EnabledByPolicy => "Lo gestiona la política de tu organización.",
            _ => "",
        };
        StartupInfo.Visibility = StartupInfo.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
