using System.Net;
using System.Text.Json;

namespace UsipipoVpn.Core;

/// <summary>País y coordenadas del servidor VPN (respuesta de ipwho.is).</summary>
public sealed record GeoPoint(string Country, string CountryCode, double Latitude, double Longitude);

/// <summary>Datos del endpoint del servidor: host sin puerto y geolocalización para iluminar su región en el mapa.</summary>
public static class ServerInfo
{
    /// <summary>"1.2.3.4:51820" → "1.2.3.4"; "[::1]:51820" → "::1"; sin endpoint → nulo.</summary>
    public static string? Host(string? endpoint)
    {
        var e = endpoint?.Trim();
        if (string.IsNullOrEmpty(e)) return null;

        if (e[0] == '[')
        {
            var close = e.IndexOf(']');
            return close > 1 ? e[1..close] : null;
        }

        var colon = e.LastIndexOf(':');
        return colon > 0 && e.IndexOf(':') == colon ? e[..colon] : e;
    }

    /// <summary>URL de consulta solo para una IP completa (nunca un dominio ni texto libre: evita inyectar rutas en la URL).</summary>
    public static string? GeoUrl(string host) =>
        IPAddress.TryParse(host, out var ip) && ip.ToString() == host
            ? $"https://ipwho.is/{host}?fields=success,country,country_code,latitude,longitude"
            : null;

    public static GeoPoint? ParseGeo(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object
                || !r.TryGetProperty("success", out var ok) || ok.ValueKind != JsonValueKind.True
                || !r.TryGetProperty("latitude", out var lat) || !lat.TryGetDouble(out var la)
                || !r.TryGetProperty("longitude", out var lon) || !lon.TryGetDouble(out var lo)) return null;

            return new GeoPoint(Text(r, "country"), Text(r, "country_code"), la, lo);
        }
        catch (JsonException) { return null; }
    }

    private static string Text(JsonElement r, string name) =>
        r.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

/// <summary>Bloqueo de anuncios y rastreadores por DNS: se sustituye el DNS del .conf por uno que filtra con listas de bloqueo.</summary>
public static class AdBlock
{
    // AdGuard DNS (público, con las listas de bloqueo de anuncios y rastreadores de AdGuard).
    public const string Dns = "94.140.14.14, 94.140.15.15";
}
