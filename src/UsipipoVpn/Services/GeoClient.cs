using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>
/// Ubica el servidor VPN (país y coordenadas) para iluminar su región en el mapa.
/// Privacidad: envía la IP DEL SERVIDOR (no la tuya) a ipwho.is por HTTPS, una vez por IP y sesión. Si falla, el mapa simplemente no resalta nada.
/// </summary>
internal static class GeoClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    private static readonly Dictionary<string, GeoPoint> Cache = [];

    public static async Task<GeoPoint?> LocateAsync(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return null;

        var ip = host;
        if (!IPAddress.TryParse(host, out _))
        {
            try
            {
                var addresses = await Dns.GetHostAddressesAsync(host);
                ip = (addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault())?.ToString();
            }
            catch (SocketException) { return null; }
        }

        if (ip is null || ServerInfo.GeoUrl(ip) is not { } url) return null;
        if (Cache.TryGetValue(ip, out var cached)) return cached;

        try
        {
            var geo = ServerInfo.ParseGeo(await Http.GetStringAsync(url));
            if (geo is not null) Cache[ip] = geo;
            return geo;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return null; }
    }
}
