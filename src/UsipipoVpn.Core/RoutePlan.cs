namespace UsipipoVpn.Core;

public enum RouteMode
{
    /// <summary>Todo el tráfico por la VPN excepto los destinos indicados.</summary>
    AllExcept,
    /// <summary>Solo los destinos indicados van por la VPN.</summary>
    Only
}

/// <summary>Convierte la lista del usuario (dominios, IPv4 o CIDR) en el AllowedIPs de WireGuard.</summary>
/// <remarks>
/// shortcut: los dominios se resuelven una sola vez al conectar; las CDN que cambian de IP pueden escapar. Reconectar para refrescar.
/// El endpoint del servidor VPN se excluye siempre: si entrase al túnel, la propia VPN dejaría de funcionar.
/// </remarks>
public static class RoutePlan
{
    public static string AllowedIps(
        RouteMode mode,
        IEnumerable<string> entries,
        string? endpoint,
        Func<string, IEnumerable<string>> resolve,
        Action<string>? skipped = null)
    {
        // Un destino que no resuelve (dominio caído, sin red) se omite y se avisa: no impide conectar. El servidor VPN sí es imprescindible.
        var wanted = entries.Select(e => e.Trim()).Where(e => e.Length > 0).ToList();
        var chosen = wanted
            .SelectMany(e =>
            {
                try { return ToCidrs(e, resolve); }
                catch (FormatException) { skipped?.Invoke(e); return []; }
            })
            .ToList();
        var server = endpoint is null ? [] : ToCidrs(HostOf(endpoint), resolve).ToList();

        if (mode == RouteMode.AllExcept)
            return SplitTunnel.ToAllowedIps(SplitTunnel.AllExcept(chosen.Concat(server)));

        if (chosen.Count == 0)
            throw new InvalidOperationException(wanted.Count == 0 ? "Añade al menos un destino." : "Ningún destino de la lista se pudo resolver.");
        return SplitTunnel.ToAllowedIps(SplitTunnel.Without(SplitTunnel.Only(chosen), server));
    }

    // shortcut: solo IPv4 ("host:puerto"); un endpoint IPv6 entre corchetes no está soportado.
    private static string HostOf(string endpoint)
    {
        var i = endpoint.LastIndexOf(':');
        return i < 0 ? endpoint : endpoint[..i];
    }

    private static IEnumerable<Cidr> ToCidrs(string entry, Func<string, IEnumerable<string>> resolve)
    {
        try { return [Cidr.Parse(entry)]; }
        catch (FormatException) { /* no es IP/CIDR: se trata como dominio */ }

        var found = resolve(entry).Select(Cidr.Parse).ToList();
        return found.Count > 0 ? found : throw new FormatException($"No se pudo resolver '{entry}'.");
    }
}
