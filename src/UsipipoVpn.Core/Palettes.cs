namespace UsipipoVpn.Core;

/// <summary>Colores de una paleta en un modo (oscuro o claro). Bg nulo = se ve el fondo Mica de Windows. Formato #RRGGBB o #AARRGGBB.</summary>
public sealed record PaletteColors(string? Bg, string Card, string Stroke, string Accent, string OnAccent);

/// <summary>Paleta de color: la de uSipipo y las 9 de Tasalo (mismos ids que Android y taso-ext). Swatches = 4 muestras para el selector.</summary>
public sealed record Palette(string Id, string Title, string Description, PaletteColors Dark, PaletteColors Light, IReadOnlyList<string> Swatches);

/// <summary>Datos que se pueden mostrar u ocultar en Inicio (máscara de bits que se guarda en el estado).</summary>
[Flags]
public enum HomeCards
{
    Elapsed = 1,
    Traffic = 2,
    Chart = 4,
    Server = 8,
    AdBlock = 16,
    Routes = 32,
    All = 63,
}

public static class Palettes
{
    public const string Default = "usipipo";

    public static IReadOnlyList<Palette> All { get; } =
    [
        new(Default, "uSipipo", "Azules pastel de la app Android de uSipipo.",
            new(null, "#5914386B", "#244A7C", "#A8CCFF", "#0B2545"),
            new(null, "#B3FFFFFF", "#D6E6FB", "#4A6283", "#FFFFFF"),
            ["#0B2545", "#A8CCFF", "#F4F8FF", "#4A6283"]),
        Tasalo("clasica", "Clásica", "Verde azulado sobre azul pizarra.",
            new("#0E1621", "#16212F", "#3DD6C0", "#06201C", "#E8EEF5"), new("#E6EEF1", "#EEF4F6", "#09665B", "#FFFFFF", "#1B2A33")),
        Tasalo("soft", "Soft Glass", "Marfil y carbón cálido con amarillo.",
            new("#14130F", "#211F1A", "#F0C94A", "#1F1A06", "#F1EEE4"), new("#EDEBE6", "#FBF9F4", "#6B5000", "#FFFFFF", "#1F1D18")),
        Tasalo("oceano", "Óceano", "Azules apagados, de la noche al humo.",
            new("#06141B", "#11212D", "#CCD0CF", "#06141B", "#CCD0CF"), new("#D9DDDC", "#E7EAE9", "#253745", "#FFFFFF", "#06141B")),
        Tasalo("amber", "Amber Walnut", "Nogal y arcilla sobre gris verdoso.",
            new("#272220", "#362F2B", "#CE9C7D", "#1E1510", "#EBEFEE"), new("#EBEFEE", "#F4F6F5", "#945535", "#FFFFFF", "#4A413C")),
        Tasalo("calcite", "Calcite", "Gris cálido con naranja vivo.",
            new("#202326", "#2F3438", "#FD8C5A", "#1E1008", "#DDDCDB"), new("#DDDCDB", "#E9E8E7", "#8E4524", "#FFFFFF", "#3C4044")),
        Tasalo("sapphire", "Sapphire Ash", "Azul zafiro con rosa y ceniza.",
            new("#0F1C23", "#1A2F3A", "#E5AEA9", "#1A0F0E", "#F5F5F5"), new("#EEF0F0", "#F7F8F8", "#35627A", "#FFFFFF", "#17303C")),
        Tasalo("opaline", "Opaline", "Grises perlados con un toque de coral.",
            new("#141416", "#232326", "#FF634A", "#1E0A06", "#F4F4F6"), new("#ECECEE", "#F4F4F6", "#AB4232", "#FFFFFF", "#1F2023")),
        Tasalo("lemon", "Lemon Granite", "Limón sobre granito y azul petróleo.",
            new("#10202A", "#1D3340", "#F3E308", "#121E26", "#EEF1F2"), new("#E8ECED", "#F1F4F5", "#2C4C5C", "#FFFFFF", "#1B2F3A")),
        Tasalo("arctic", "Arctic", "Azules de hielo con blanco polar.",
            new("#111D26", "#1D3140", "#7FA8C2", "#0B1820", "#F4FCFB"), new("#E6EFEF", "#F4FCFB", "#3F6985", "#FFFFFF", "#243C4C")),
    ];

    /// <summary>Paleta válida o la de uSipipo: nunca se confía en un valor guardado sin comprobarlo.</summary>
    public static string Normalize(string? id) => All.Any(p => p.Id == id) ? id! : Default;

    public static Palette Get(string? id) => All.First(p => p.Id == Normalize(id));

    // Valores de palettes.css de taso-ext (fuente única de las paletas de Tasalo). El trazo es el texto al 20 %.
    private sealed record Tone(string Bg, string Card, string Accent, string On, string Text);

    private static Palette Tasalo(string id, string title, string description, Tone dark, Tone light) => new(
        id, title, description,
        new(dark.Bg, dark.Card, Alpha(dark.Text), dark.Accent, dark.On),
        new(light.Bg, light.Card, Alpha(light.Text), light.Accent, light.On),
        [dark.Bg, dark.Accent, light.Bg, light.Accent]);

    private static string Alpha(string rgb) => $"#33{rgb[1..]}";
}
