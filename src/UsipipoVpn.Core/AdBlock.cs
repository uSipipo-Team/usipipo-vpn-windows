namespace UsipipoVpn.Core;

/// <summary>Lista de bloqueo por DNS: un resolvedor público que filtra dominios con sus propias listas.</summary>
public sealed record AdBlockList(string Id, string Title, string Description, string Dns);

/// <summary>Bloqueo de anuncios y rastreadores por DNS: se sustituye el DNS del .conf por uno que filtra con listas de bloqueo.</summary>
public static class AdBlock
{
    /// <summary>AdGuard DNS (público, con las listas de bloqueo de anuncios y rastreadores de AdGuard).</summary>
    public const string Dns = "94.140.14.14, 94.140.15.15";

    public const string CustomId = "custom";

    public static IReadOnlyList<AdBlockList> Lists { get; } =
    [
        new("adguard", "AdGuard DNS", "Anuncios y rastreadores (listas de AdGuard).", Dns),
        new("adguard-family", "AdGuard Familia", "Anuncios, rastreadores y contenido para adultos.", "94.140.14.15, 94.140.15.16"),
        new("cloudflare-security", "Cloudflare Seguridad", "Solo malware y phishing; no bloquea anuncios.", "1.1.1.2, 1.0.0.2"),
        new("quad9", "Quad9", "Solo dominios maliciosos; no bloquea anuncios.", "9.9.9.9, 149.112.112.112"),
    ];

    /// <summary>Id de lista válido (o "custom") o AdGuard: nunca se confía en un valor guardado sin comprobarlo.</summary>
    public static string NormalizeId(string? id) => id == CustomId || Lists.Any(l => l.Id == id) ? id! : Lists[0].Id;

    /// <summary>DNS que se escribe en el .conf: el de la lista elegida, o el propio del usuario si es válido (si no, AdGuard).</summary>
    public static string DnsFor(string? id, string? custom)
    {
        if (id == CustomId && NormalizeCustom(custom) is { } own) return own;
        return (Lists.FirstOrDefault(l => l.Id == id) ?? Lists[0]).Dns;
    }

    /// <summary>Una o dos IP (IPv4 o IPv6) separadas por coma o espacio, devueltas como "a, b"; si algo no es una IP, nulo.</summary>
    /// <remarks>Se valida en el límite de confianza: el valor acaba dentro del .conf que lee el servicio del túnel.</remarks>
    public static string? NormalizeCustom(string? text)
    {
        var parts = (text ?? "").Split([',', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length is 1 or 2 && parts.All(IsIp) ? string.Join(", ", parts) : null;
    }

    // TryParse acepta "1" o "1.1": se exige la forma completa. Sin '%' (ámbito IPv6), que no tiene sentido en un DNS de túnel.
    private static bool IsIp(string s) =>
        !s.Contains('%') && (s.Contains(':') || s.Count(c => c == '.') == 3) && System.Net.IPAddress.TryParse(s, out _);
}
