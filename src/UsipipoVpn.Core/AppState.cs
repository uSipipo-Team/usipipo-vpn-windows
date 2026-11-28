using System.Text.Json;
using System.Text.Json.Serialization;

namespace UsipipoVpn.Core;

/// <summary>Estado que se recuerda entre sesiones: modo de rutas, destinos, último .conf elegido y bloqueo de anuncios. Nunca contiene claves.</summary>
public sealed record AppState(int ModeIndex, IReadOnlyList<string> Entries, string? ConfPath, bool AdBlock = false)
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

        return new AppState(raw.ModeIndex is 1 ? 1 : 0, entries, string.IsNullOrWhiteSpace(raw.ConfPath) ? null : raw.ConfPath, raw.AdBlock);
    }
}

[JsonSerializable(typeof(AppState))]
internal sealed partial class AppStateJson : JsonSerializerContext
{
}
