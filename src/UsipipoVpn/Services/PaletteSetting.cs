using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>Aplica una paleta cambiando el Color de los pinceles de App.xaml: es la misma instancia, así que todos los ThemeResource se actualizan al instante.</summary>
public static class PaletteSetting
{
    /// <summary>False hasta OnLaunched: durante el constructor del App, Application.Resources lanza E_UNEXPECTED.</summary>
    public static bool Ready { get; set; }

    public static void Apply(string id)
    {
        if (!Ready) return;

        var palette = Palettes.Get(id);
        var themes = Application.Current.Resources.ThemeDictionaries;
        Paint((ResourceDictionary)themes["Dark"], palette.Dark);
        Paint((ResourceDictionary)themes["Light"], palette.Light);
    }

    private static void Paint(ResourceDictionary d, PaletteColors c)
    {
        var accent = Parse(c.Accent);
        Set(d, "UsipipoBgBrush", c.Bg is null ? Colors.Transparent : Parse(c.Bg)); // sin fondo propio se ve el Mica de Windows
        Set(d, "UsipipoAccentBrush", accent);
        Set(d, "UsipipoOnAccentBrush", Parse(c.OnAccent));
        Set(d, "UsipipoAccentHoverBrush", WithAlpha(accent, 0xD9));
        Set(d, "UsipipoAccentPressedBrush", WithAlpha(accent, 0xB3));
        Set(d, "UsipipoCardBrush", Parse(c.Card));
        Set(d, "UsipipoCardStrokeBrush", Parse(c.Stroke));
    }

    /// <summary>Pincel vivo de la paleta para el tema indicado (misma instancia que usan los ThemeResource, así que sigue a la paleta activa).</summary>
    public static SolidColorBrush Live(string key, ElementTheme theme)
    {
        var themes = Application.Current.Resources.ThemeDictionaries;
        return (SolidColorBrush)((ResourceDictionary)themes[theme == ElementTheme.Light ? "Light" : "Dark"])[key];
    }

    private static void Set(ResourceDictionary d, string key, Windows.UI.Color color) => ((SolidColorBrush)d[key]).Color = color;

    private static Windows.UI.Color WithAlpha(Windows.UI.Color c, byte alpha) => ColorHelper.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>#RRGGBB o #AARRGGBB. Los valores salen de Core/Palettes (formato comprobado por sus tests).</summary>
    public static Windows.UI.Color Parse(string hex)
    {
        var v = Convert.ToUInt32(hex[1..], 16);
        return hex.Length == 9
            ? ColorHelper.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v)
            : ColorHelper.FromArgb(0xFF, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}
