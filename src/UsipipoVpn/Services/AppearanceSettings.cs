using CommunityToolkit.Mvvm.ComponentModel;
using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>Apariencia y datos que el usuario elige en Ajustes: paleta, estilo de gráfica, tarjetas visibles de Inicio y lista del bloqueador. Una sola instancia (App.Look).</summary>
public sealed partial class AppearanceSettings : ObservableObject
{
    [ObservableProperty]
    public partial string PaletteId { get; set; } = Palettes.Default;

    /// <summary>0 = línea, 1 = área.</summary>
    [ObservableProperty]
    public partial int ChartStyle { get; set; }

    [ObservableProperty]
    public partial bool ShowElapsed { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowTraffic { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowChart { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowServer { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowAdBlock { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowRoutes { get; set; } = true;

    [ObservableProperty]
    public partial string AdBlockList { get; set; } = Core.AdBlock.Lists[0].Id;

    [ObservableProperty]
    public partial string? CustomDns { get; set; }

    partial void OnPaletteIdChanged(string value) => PaletteSetting.Apply(value);

    /// <summary>DNS que se escribe en el .conf temporal cuando el bloqueo de anuncios está activo.</summary>
    public string AdBlockDns => Core.AdBlock.DnsFor(AdBlockList, CustomDns);

    /// <summary>Máscara de <see cref="HomeCards"/> con las tarjetas visibles (lo que se guarda en el estado).</summary>
    public int Cards =>
        (ShowElapsed ? (int)HomeCards.Elapsed : 0) | (ShowTraffic ? (int)HomeCards.Traffic : 0) | (ShowChart ? (int)HomeCards.Chart : 0)
        | (ShowServer ? (int)HomeCards.Server : 0) | (ShowAdBlock ? (int)HomeCards.AdBlock : 0) | (ShowRoutes ? (int)HomeCards.Routes : 0);

    public void Load(AppState s)
    {
        var cards = (HomeCards)s.Cards;
        PaletteId = s.Palette;
        ChartStyle = s.ChartStyle;
        ShowElapsed = cards.HasFlag(HomeCards.Elapsed);
        ShowTraffic = cards.HasFlag(HomeCards.Traffic);
        ShowChart = cards.HasFlag(HomeCards.Chart);
        ShowServer = cards.HasFlag(HomeCards.Server);
        ShowAdBlock = cards.HasFlag(HomeCards.AdBlock);
        ShowRoutes = cards.HasFlag(HomeCards.Routes);
        AdBlockList = s.AdBlockList;
        CustomDns = s.CustomDns;
    }
}
