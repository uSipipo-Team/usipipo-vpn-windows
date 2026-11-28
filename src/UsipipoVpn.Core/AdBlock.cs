namespace UsipipoVpn.Core;

/// <summary>Una lista de bloqueo descargable. Solo se usan sus reglas de dominio.</summary>
public sealed record AdBlockSource(string Id, string Title, string Description, string Url);

/// <summary>
/// Bloqueo de anuncios y rastreadores. La app descarga las listas elegidas (se pueden activar varias a la vez), las une y
/// resuelve el DNS en local: lo bloqueado recibe 0.0.0.0 y el resto se reenvía por DNS sobre HTTPS. El túnel usa ese
/// resolvedor local como DNS (<see cref="ProxyDns"/>).
/// </summary>
public static class AdBlock
{
    /// <summary>DNS que se escribe en el .conf temporal: el filtro local de esta app (escucha en el puerto 53 del bucle local).</summary>
    public const string ProxyDns = "127.0.0.1";

    /// <summary>Resolvedores DoH a los que se reenvía lo no bloqueado, por IP (no hace falta resolver su nombre). Se prueban en orden.</summary>
    public static IReadOnlyList<string> Upstreams { get; } = ["https://1.1.1.1/dns-query", "https://1.0.0.1/dns-query"];

    public static IReadOnlyList<AdBlockSource> Sources { get; } =
    [
        new("adguard", "AdGuard DNS filter", "Anuncios y rastreadores. Equilibrada: la opción recomendada.",
            "https://adguardteam.github.io/AdGuardSDNSFilter/Filters/filter.txt"),
        new("oisd-small", "OISD small", "Anuncios, rastreadores y malware, pensada para no romper webs.",
            "https://small.oisd.nl/domainswild2"),
        new("stevenblack", "StevenBlack Unified", "Anuncios y malware (lista hosts muy extendida).",
            "https://raw.githubusercontent.com/StevenBlack/hosts/master/hosts"),
        new("peterlowe", "Peter Lowe", "Servidores de anuncios y rastreo, lista corta y conservadora.",
            "https://pgl.yoyo.org/adservers/serverlist.php?hostformat=hosts&showintro=0&mimetype=plaintext"),
        new("antimalware", "Anti-Malware (DandelionSprout)", "Solo malware y phishing; no bloquea anuncios.",
            "https://raw.githubusercontent.com/DandelionSprout/adfilt/master/Alternate%20versions%20Anti-Malware%20List/AntiMalwareHosts.txt"),
        new("easylist", "EasyList", "La lista de anuncios más usada. Solo se aplican sus reglas de dominio (unas 45 000).",
            "https://easylist.to/easylist/easylist.txt"),
        new("easyprivacy", "EasyPrivacy", "Rastreadores y analítica. Solo reglas de dominio.",
            "https://easylist.to/easylist/easyprivacy.txt"),
        new("ublock-filters", "uBlock filters (uAssets)", "Anuncios y molestias de uBlock Origin. Solo reglas de dominio.",
            "https://ublockorigin.github.io/uAssets/filters/filters.txt"),
        new("ublock-badware", "uBlock badware (uAssets)", "Malware, phishing y estafas de uBlock Origin.",
            "https://ublockorigin.github.io/uAssets/filters/badware.txt"),
        new("urlhaus", "URLhaus (malware activo)", "Dominios que distribuyen malware ahora mismo (abuse.ch).",
            "https://malware-filter.gitlab.io/malware-filter/urlhaus-filter-domains.txt"),
    ];

    /// <summary>Ids válidos y sin repetir; nulo (nunca elegido) = AdGuard. Una selección vacía explícita se respeta: no se confía en lo guardado sin comprobarlo.</summary>
    public static IReadOnlyList<string> NormalizeIds(IEnumerable<string>? ids) =>
        ids is null
            ? [Sources[0].Id]
            : [.. ids.Where(id => !string.IsNullOrEmpty(id) && Sources.Any(s => s.Id == id)).Distinct()];

    /// <summary>Tope de las reglas propias: el texto acaba en state.json y se analiza en cada conexión.</summary>
    public const int MaxRulesLength = 20_000;

    public static string? NormalizeRules(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Length > MaxRulesLength ? text[..MaxRulesLength] : text;
}
