using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using UsipipoVpn.Core;
using UsipipoVpn.Services;

namespace UsipipoVpn;

/// <summary>Ajustes: paleta, estilo de gráfica, datos visibles en Inicio y lista del bloqueador. El tema claro/oscuro está en Inicio.</summary>
public sealed partial class SettingsPage : Page
{
    public AppearanceSettings Look { get; } = App.Look;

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

            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = palette.Title });
            text.Children.Add(new TextBlock
            {
                Text = palette.Description, FontSize = 12, Opacity = 0.7,
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(swatches);
            row.Children.Add(text);
            PaletteList.Items.Add(new ListViewItem { Content = row, Tag = palette.Id });
        }
        PaletteList.SelectedIndex = Math.Max(0, Palettes.All.ToList().FindIndex(p => p.Id == Look.PaletteId));

        foreach (var list in AdBlock.Lists) ListChoice.Items.Add(list.Title);
        ListChoice.Items.Add("DNS propio");
        ListChoice.SelectedIndex = Look.AdBlockList == AdBlock.CustomId
            ? AdBlock.Lists.Count
            : Math.Max(0, AdBlock.Lists.ToList().FindIndex(l => l.Id == Look.AdBlockList));
        CustomDnsBox.Text = Look.CustomDns ?? "";
        ShowListDetail();
    }

    private void Palette_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PaletteList.SelectedItem is ListViewItem { Tag: string id }) Look.PaletteId = id;
    }

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var i = ListChoice.SelectedIndex;
        if (i < 0) return;
        Look.AdBlockList = i < AdBlock.Lists.Count ? AdBlock.Lists[i].Id : AdBlock.CustomId;
        ShowListDetail();
    }

    private void ShowListDetail()
    {
        var custom = Look.AdBlockList == AdBlock.CustomId;
        CustomDnsBox.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        ListInfo.Text = custom
            ? "Usa tu propio resolvedor (por ejemplo un AdGuard Home o Pi-hole en tu servidor)."
            : AdBlock.Lists.FirstOrDefault(l => l.Id == Look.AdBlockList)?.Description ?? "";
        if (!custom) CustomDnsError.Visibility = Visibility.Collapsed;
    }

    private void CustomDns_TextChanged(object sender, TextChangedEventArgs e)
    {
        var valid = AdBlock.NormalizeCustom(CustomDnsBox.Text);
        // Solo se guarda un valor válido: el texto acaba dentro del .conf que lee el servicio del túnel.
        if (valid is not null) Look.CustomDns = valid;
        CustomDnsError.Visibility = valid is null && CustomDnsBox.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
