using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class PalettesTests
{
    [Fact]
    public void Hay_diez_paletas_y_la_de_usipipo_es_la_primera_y_la_de_defecto()
    {
        Assert.Equal(10, Palettes.All.Count);
        Assert.Equal("usipipo", Palettes.Default);
        Assert.Equal(Palettes.Default, Palettes.All[0].Id);
    }

    [Fact]
    public void Los_ids_son_unicos_y_en_minusculas()
    {
        Assert.Equal(Palettes.All.Count, Palettes.All.Select(p => p.Id).Distinct().Count());
        Assert.All(Palettes.All, p => Assert.Equal(p.Id.ToLowerInvariant(), p.Id));
    }

    [Fact]
    public void Todos_los_colores_son_hex_validos()
    {
        foreach (var p in Palettes.All)
        {
            foreach (var c in new[] { p.Dark, p.Light })
            {
                var colors = new[] { c.Card, c.Stroke, c.Accent, c.OnAccent }.Concat(c.Bg is null ? Array.Empty<string>() : [c.Bg]);
                Assert.All(colors, hex => Assert.Matches("^#([0-9A-F]{6}|[0-9A-F]{8})$", hex));
            }

            Assert.Equal(4, p.Swatches.Count);
            Assert.All(p.Swatches, s => Assert.Matches("^#[0-9A-F]{6}$", s));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rosa")]
    public void Un_id_desconocido_vuelve_a_la_paleta_por_defecto(string? id) => Assert.Equal("usipipo", Palettes.Normalize(id));

    [Fact]
    public void Un_id_conocido_se_conserva_y_Get_devuelve_su_paleta()
    {
        Assert.Equal("oceano", Palettes.Normalize("oceano"));
        Assert.Equal("calcite", Palettes.Get("calcite").Id);
        Assert.Equal("usipipo", Palettes.Get("zzz").Id);
    }

    [Fact]
    public void La_de_usipipo_deja_ver_el_mica_y_las_demas_traen_fondo()
    {
        Assert.Null(Palettes.Get("usipipo").Dark.Bg);
        Assert.All(Palettes.All.Skip(1), p => { Assert.NotNull(p.Dark.Bg); Assert.NotNull(p.Light.Bg); });
    }
}

public class AppStateAppearanceTests
{
    [Fact]
    public void La_apariencia_se_guarda_y_se_recupera()
    {
        var cards = (int)(HomeCards.Elapsed | HomeCards.Server);
        var back = AppState.Parse(new AppState(0, [], null, true, "oceano", 1, cards, AdBlockSources: ["stevenblack", "oisd-small"], AdBlockRules: "a.test", AutoConnect: true).ToJson());

        Assert.Equal("oceano", back.Palette);
        Assert.Equal(1, back.ChartStyle);
        Assert.Equal(cards, back.Cards);
        Assert.Equal(["stevenblack", "oisd-small"], back.AdBlockSources);
        Assert.Equal("a.test", back.AdBlockRules);
        Assert.True(back.AutoConnect);
    }

    [Fact]
    public void Un_estado_antiguo_arranca_con_los_valores_por_defecto()
    {
        var s = AppState.Parse("""{"ModeIndex":0,"Entries":[],"ConfPath":null}""");

        Assert.Equal("usipipo", s.Palette);
        Assert.Equal(0, s.ChartStyle);
        Assert.Equal((int)HomeCards.All, s.Cards);
        Assert.Equal(["adguard"], s.AdBlockSources);
        Assert.Null(s.AdBlockRules); Assert.False(s.AutoConnect);
    }

    [Fact]
    public void Los_valores_invalidos_se_corrigen()
    {
        var s = AppState.Parse("""{"ModeIndex":0,"Entries":[],"ConfPath":null,"Palette":"x","ChartStyle":9,"Cards":-1,"AdBlockSources":["nope","oisd-small","oisd-small"],"AutoConnect":true}""");

        Assert.Equal("usipipo", s.Palette);
        Assert.Equal(0, s.ChartStyle);
        Assert.Equal((int)HomeCards.All, s.Cards);
        Assert.Equal(["oisd-small"], s.AdBlockSources);
        Assert.True(s.AutoConnect);
    }

    [Fact]
    public void Ocultar_todas_las_tarjetas_es_valido()
    {
        Assert.Equal(0, AppState.Parse("""{"ModeIndex":0,"Entries":[],"ConfPath":null,"Cards":0}""").Cards);
    }
}

public class SparklineAreaTests
{
    [Fact]
    public void El_area_cierra_la_linea_contra_la_base()
    {
        var line = Sparkline.Points([0, 5, 10], 100, 50);
        var area = Sparkline.Area(line, 50);

        Assert.Equal(line.Length + 2, area.Length);
        Assert.Equal((100.0, 50.0), area[^2]);
        Assert.Equal((0.0, 50.0), area[^1]);
        Assert.Empty(Sparkline.Area([], 50));
    }
}

public class PaletteContrastTests
{
    // Contraste WCAG entre dos colores #RRGGBB / #AARRGGBB (se ignora el alfa).
    private static double Luminance(string hex)
    {
        var h = hex[^6..];
        double Channel(int i)
        {
            var c = Convert.ToInt32(h.Substring(i, 2), 16) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }

    private static double Contrast(string a, string b)
    {
        var (hi, lo) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (hi + 0.05) / (lo + 0.05);
    }

    [Fact]
    public void El_icono_del_boton_de_encendido_contrasta_con_el_acento_en_todas_las_paletas()
    {
        foreach (var p in Palettes.All)
        {
            Assert.True(Contrast(p.Dark.Accent, p.Dark.OnAccent) >= 4.5, $"{p.Id} oscuro");
            Assert.True(Contrast(p.Light.Accent, p.Light.OnAccent) >= 4.5, $"{p.Id} claro");
        }
    }
}
