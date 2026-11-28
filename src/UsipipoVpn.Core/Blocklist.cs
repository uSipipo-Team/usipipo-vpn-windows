using System.Net;

namespace UsipipoVpn.Core;

/// <summary>Dominios a bloquear y excepciones leídos de una lista (formato hosts, dominios sueltos o reglas de adblock de dominio).</summary>
public sealed record BlockRules(HashSet<string> Blocked, HashSet<string> Allowed);

/// <summary>Lector de listas de bloqueo. Solo entiende reglas de dominio (lo que un filtro DNS puede aplicar); el resto de reglas se ignora.</summary>
public static partial class Blocklist
{
    [System.Text.RegularExpressions.GeneratedRegex(@"#[@?$%]*#")]
    private static partial System.Text.RegularExpressions.Regex Cosmetic { get; }

    /// <summary>
    /// Admite: hosts (<c>0.0.0.0 dominio</c>), dominio suelto (también <c>*.dominio</c>), <c>||dominio^</c> y excepciones con <c>@@</c> delante.
    /// Se descartan comentarios, reglas con opciones (<c>$…</c>) o rutas, regex y nombres no válidos. Nunca lanza.
    /// </summary>
    public static BlockRules Parse(string? text)
    {
        HashSet<string> blocked = new(StringComparer.Ordinal), allowed = new(StringComparer.Ordinal);
        foreach (var raw in (text ?? "").Split('\n'))
        {
            var line = raw.Trim();
            var allow = line.StartsWith("@@", StringComparison.Ordinal);
            if (allow) line = line[2..];
            if (line.Length == 0 || line[0] is '#' or '!' or '[' or '/') continue;
            if (Cosmetic.IsMatch(line)) continue; // sitio##selector, #@#, #?#, #$#, #%#: ocultan elementos de UNA web, no bloquean ni permiten el dominio
            if (line.IndexOf('#') is > 0 and var hash) line = line[..hash].TrimEnd();

            string? domain = null;
            if (line.StartsWith("||", StringComparison.Ordinal))
            {
                var end = line.IndexOf('^');
                if (end > 2 && (end == line.Length - 1 || (line[end + 1] == '$' && CoversWholeDomain(line[(end + 2)..])))) domain = line[2..end];
            }
            else
            {
                var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 1) domain = parts[0];
                else if (parts.Length == 2 && IPAddress.TryParse(parts[0], out _)) domain = parts[1];
            }

            if (Normalize(domain) is { } d) (allow ? allowed : blocked).Add(d);
        }
        return new BlockRules(blocked, allowed);
    }

    // Un filtro DNS bloquea el dominio entero, así que solo valen las opciones que ya lo hacen (o que no lo restringen más);
    // $popup, $script, $image, $domain=… afectan a un tipo de recurso o a un sitio concreto y bloquear todo rompería webs.
    private static bool CoversWholeDomain(string options) =>
        options.Split(',').All(o => o.Trim() is "third-party" or "3p" or "document" or "doc" or "all" or "important");

    private static string? Normalize(string? name)
    {
        if (name is null) return null;
        var d = name.Trim().TrimStart('*').TrimStart('.').TrimEnd('.').ToLowerInvariant();
        if (d.Length is 0 or > 253) return null;

        var labels = d.Split('.');
        if (labels.Length < 2 || labels[^1].All(char.IsAsciiDigit)) return null; // sin punto, o una IP
        foreach (var l in labels)
        {
            if (l.Length is 0 or > 63 || l[0] == '-' || l[^1] == '-') return null;
            if (!l.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')) return null;
        }
        return d;
    }
}

/// <summary>Conjunto de dominios bloqueados: un dominio bloqueado cubre sus subdominios y una excepción gana a cualquier bloqueo.</summary>
public sealed class DomainFilter(IEnumerable<string> blocked, IEnumerable<string> allowed)
{
    private readonly HashSet<string> deny = new(blocked, StringComparer.Ordinal);
    private readonly HashSet<string> permit = new(allowed, StringComparer.Ordinal);

    public int Count => deny.Count;

    public bool IsBlocked(string name)
    {
        var n = name.TrimEnd('.').ToLowerInvariant();
        return n.Contains('.') && !Matches(permit, n) && Matches(deny, n);
    }

    private static bool Matches(HashSet<string> set, string name)
    {
        for (var s = name; ; )
        {
            if (set.Contains(s)) return true;
            var dot = s.IndexOf('.');
            if (dot < 0) return false;
            s = s[(dot + 1)..];
        }
    }
}
