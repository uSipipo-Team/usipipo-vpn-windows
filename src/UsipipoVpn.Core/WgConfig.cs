using System.Globalization;

namespace UsipipoVpn.Core;

public sealed record WgPeer(
    string PublicKey,
    string? PresharedKey,
    string? Endpoint,
    string? AllowedIps,
    int? PersistentKeepalive,
    IReadOnlyList<KeyValuePair<string, string>> Extra);

/// <summary>Configuración WireGuard (.conf): parser, serializador y vista con secretos ocultos.</summary>
/// <remarks>Los mensajes de error nunca incluyen valores (podrían ser claves).</remarks>
public sealed record WgConfig(
    string PrivateKey,
    string? Address,
    string? Dns,
    int? Mtu,
    int? ListenPort,
    IReadOnlyList<WgPeer> Peers,
    IReadOnlyList<KeyValuePair<string, string>> Extra)
{
    public const string Hidden = "(oculta)";

    public static WgConfig Parse(string text)
    {
        List<KeyValuePair<string, string>>? iface = null;
        var peers = new List<List<KeyValuePair<string, string>>>();
        List<KeyValuePair<string, string>>? cur = null;
        var n = 0;

        foreach (var raw in (text ?? "").Split('\n'))
        {
            n++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line[0] == '[')
            {
                switch (line.ToLowerInvariant())
                {
                    case "[interface]":
                        if (iface is not null) throw new FormatException($"Línea {n}: [Interface] repetido.");
                        cur = iface = [];
                        break;
                    case "[peer]":
                        cur = [];
                        peers.Add(cur);
                        break;
                    default:
                        throw new FormatException($"Línea {n}: sección desconocida.");
                }
                continue;
            }

            var eq = line.IndexOf('=');
            if (cur is null || eq <= 0) throw new FormatException($"Línea {n}: formato no válido.");
            cur.Add(new(line[..eq].Trim(), line[(eq + 1)..].Trim()));
        }

        if (iface is null) throw new FormatException("Falta la sección [Interface].");

        var (known, extra) = Split(iface, "PrivateKey", "Address", "DNS", "MTU", "ListenPort");
        var priv = Key(known, "PrivateKey") ?? throw new FormatException("Falta PrivateKey.");

        return new WgConfig(priv, known.GetValueOrDefault("Address"), known.GetValueOrDefault("DNS"),
            Int(known, "MTU"), Int(known, "ListenPort"), peers.Select(ParsePeer).ToList(), extra);
    }

    private static WgPeer ParsePeer(List<KeyValuePair<string, string>> kv)
    {
        var (known, extra) = Split(kv, "PublicKey", "PresharedKey", "Endpoint", "AllowedIPs", "PersistentKeepalive");
        var pub = Key(known, "PublicKey") ?? throw new FormatException("Falta PublicKey en un [Peer].");
        return new WgPeer(pub, Key(known, "PresharedKey"), known.GetValueOrDefault("Endpoint"),
            known.GetValueOrDefault("AllowedIPs"), Int(known, "PersistentKeepalive"), extra);
    }

    private static (Dictionary<string, string> Known, List<KeyValuePair<string, string>> Extra) Split(
        List<KeyValuePair<string, string>> kv, params string[] names)
    {
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var extra = new List<KeyValuePair<string, string>>();
        foreach (var p in kv)
        {
            if (names.Contains(p.Key, StringComparer.OrdinalIgnoreCase)) known[p.Key] = p.Value;
            else extra.Add(p);
        }
        return (known, extra);
    }

    private static string? Key(Dictionary<string, string> d, string name)
    {
        if (!d.TryGetValue(name, out var v)) return null;
        var buf = new byte[33];
        if (v.Length != 44 || !Convert.TryFromBase64String(v, buf, out var len) || len != 32)
            throw new FormatException($"{name} no es una clave WireGuard válida.");
        return v;
    }

    private static int? Int(Dictionary<string, string> d, string name)
    {
        if (!d.TryGetValue(name, out var v)) return null;
        return int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var i)
            ? i : throw new FormatException($"{name} debe ser un número.");
    }

    /// <summary>Copia con otro AllowedIPs en todos los peers (resultado de <see cref="SplitTunnel"/>).</summary>
    public WgConfig WithAllowedIps(string allowedIps) =>
        this with { Peers = Peers.Select(p => p with { AllowedIps = allowedIps }).ToList() };

    /// <summary>Copia con otro DNS (bloqueo de anuncios por DNS: <see cref="AdBlock.ProxyDns"/>).</summary>
    public WgConfig WithDns(string dns) => this with { Dns = dns };

    public string Serialize() => Write(false);

    /// <summary>Igual que <see cref="Serialize"/> pero con PrivateKey y PresharedKey ocultas (seguro para logs y UI).</summary>
    public string Masked() => Write(true);

    private string Write(bool mask)
    {
        var sb = new System.Text.StringBuilder("[Interface]\n");
        void Line(string k, object? v) { if (v is not null) sb.Append(k).Append(" = ").Append(v).Append('\n'); }

        Line("PrivateKey", mask ? Hidden : PrivateKey);
        Line("Address", Address);
        Line("DNS", Dns);
        Line("MTU", Mtu);
        Line("ListenPort", ListenPort);
        foreach (var e in Extra) Line(e.Key, e.Value);

        foreach (var p in Peers)
        {
            sb.Append("\n[Peer]\n");
            Line("PublicKey", p.PublicKey);
            Line("PresharedKey", p.PresharedKey is null ? null : mask ? Hidden : p.PresharedKey);
            Line("Endpoint", p.Endpoint);
            Line("AllowedIPs", p.AllowedIps);
            Line("PersistentKeepalive", p.PersistentKeepalive);
            foreach (var e in p.Extra) Line(e.Key, e.Value);
        }
        return sb.ToString();
    }
}
