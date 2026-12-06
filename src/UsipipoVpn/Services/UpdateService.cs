using System.Net.Http;
using System.Reflection;
using UsipipoVpn.Core;
using Windows.ApplicationModel;

namespace UsipipoVpn.Services;

/// <summary>
/// Consulta GitHub Releases al abrir la app. Privacidad: un GET anonimo a api.github.com (no se envia nada tuyo).
/// Si no hay red o falla, no pasa nada: simplemente no hay aviso.
/// </summary>
internal static class UpdateService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("uSipipoVPN-update-check"); // GitHub exige User-Agent
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    // Misma fuente que Acerca de: version del paquete; sin paquete, la del ensamblado. Siempre 3 partes (como las etiquetas).
    public static Version Current()
    {
        try
        {
            var p = Package.Current.Id.Version;
            return new Version(p.Major, p.Minor, p.Build);
        }
        catch
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? new Version(0, 0, 0) : new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }
    }

    public static async Task<UpdateInfo?> CheckAsync()
    {
        try { return UpdateCheck.Find(await Http.GetStringAsync(UpdateCheck.ReleasesApi), Current()); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return null; }
    }
}
