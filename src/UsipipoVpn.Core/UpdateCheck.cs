using System.Text.Json;

namespace UsipipoVpn.Core;

/// <summary>Una version mas nueva publicada en GitHub Releases.</summary>
public sealed record UpdateInfo(Version Version, string Url);

/// <summary>
/// Decide si hay actualizacion a partir de la respuesta de la API de GitHub (lista de releases).
/// Solo lee: la app avisa y el usuario decide; nunca descarga ni instala nada sola.
/// </summary>
public static class UpdateCheck
{
    public const string ReleasesApi = "https://api.github.com/repos/uSipipo-Team/usipipo-vpn-windows/releases?per_page=10";
    public const string ReleasesPage = "https://github.com/uSipipo-Team/usipipo-vpn-windows/releases";

    // Las releases son pre-release (pruebas), asi que se usa la lista y no /releases/latest, que las ignora.
    public static UpdateInfo? Find(string json, Version current)
    {
        UpdateInfo? best = null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

            foreach (var r in doc.RootElement.EnumerateArray())
            {
                if (r.ValueKind != JsonValueKind.Object) continue;
                if (r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) continue;
                if (!r.TryGetProperty("tag_name", out var t) || t.GetString() is not { } tag) continue;
                if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v)) continue;
                if (v <= current || (best is not null && v <= best.Version)) continue;

                var url = r.TryGetProperty("html_url", out var u) ? u.GetString() : null;
                // Solo se abre un enlace del propio repo; cualquier otra cosa cae a la pagina de releases.
                if (url is null || !url.StartsWith(ReleasesPage[..^"releases".Length], StringComparison.Ordinal)) url = ReleasesPage;
                best = new UpdateInfo(v, url);
            }
        }
        catch (JsonException) { return null; }
        return best;
    }
}
