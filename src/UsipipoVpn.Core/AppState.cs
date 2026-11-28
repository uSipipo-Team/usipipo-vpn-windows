using System.Text.Json;
using System.Text.Json.Serialization;

namespace UsipipoVpn.Core;

/// <summary>
/// Estado que se recuerda entre sesiones: rutas, último .conf, bloqueo de anuncios (y su lista) y apariencia
/// (paleta, estilo de gráfica y tarjetas visibles de Inicio). Nunca contiene claves.
/// </summary>
/// <remarks>ChartStyle: 0 = línea, 1 = área. Cards: máscara de <see cref="HomeCards"/>. AdBlockSources = ids de listas activas (varias a la vez); AdBlockRules = reglas propias (una por linea, @@ = excepcion).</remarks>
public sealed record AppState(
    int ModeIndex,
    IReadOnlyList<string> Entries,
    string? ConfPath,
    bool AdBlock = false,
    string Palette = Palettes.Default,
    int ChartStyle = 0,
    int Cards = (int)HomeCards.All,
    IReadOnlyList<string>? Profiles = null,
    IReadOnlyList<string>? AdBlockSources = null,
    string? AdBlockRules = null,
    bool AutoConnect = false)
{
    public static AppState Default { get; } = new(0, [], null);

    public string ToJson() => JsonSerializer.Serialize(this, AppStateJson.Default.AppState);

    /// <summary>Lee el estado guardado; ante cualquier dato ilegible o inválido devuelve valores por defecto sin lanzar.</summary>
    public static AppState Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Default;

        AppState? raw;
        try { raw = JsonSerializer.Deserialize(json, AppStateJson.Default.AppState); }
        catch (JsonException) { return Default; }
        if (raw is null) return Default;

        var entries = (raw.Entries ?? [])
            .Select(e => e?.Trim() ?? "")
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var conf = string.IsNullOrWhiteSpace(raw.ConfPath) ? null : raw.ConfPath;
        var profiles = (raw.Profiles ?? []).Append(conf ?? "")
            .Select(p => p?.Trim() ?? "")
            .Where(p => p.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new AppState(
            raw.ModeIndex is 1 ? 1 : 0,
            entries,
            conf,
            raw.AdBlock,
            Palettes.Normalize(raw.Palette),
            raw.ChartStyle is 1 ? 1 : 0,
            raw.Cards & (int)HomeCards.All,
            profiles,
            Core.AdBlock.NormalizeIds(raw.AdBlockSources),
            Core.AdBlock.NormalizeRules(raw.AdBlockRules),
            raw.AutoConnect);
    }
}

[JsonSerializable(typeof(AppState))]
internal sealed partial class AppStateJson : JsonSerializerContext
{
}
