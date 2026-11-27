using System.Globalization;

namespace UsipipoVpn.Core;

public sealed record WgPeerStats(
    string PublicKey,
    string? Endpoint,
    string? AllowedIps,
    DateTimeOffset? LatestHandshake,
    long RxBytes,
    long TxBytes);

public sealed record WgStats(IReadOnlyList<WgPeerStats> Peers)
{
    public long TotalRx => Peers.Sum(p => p.RxBytes);
    public long TotalTx => Peers.Sum(p => p.TxBytes);
}

/// <summary>Parser de la salida de <c>wg show &lt;interfaz&gt; dump</c> (campos separados por tabulador).</summary>
/// <remarks>Descarta a propósito la clave privada y la pre-compartida: nunca llegan a la UI ni a los logs.</remarks>
public static class WgDump
{
    public static WgStats Parse(string text)
    {
        var lines = (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // La primera línea es la interfaz; el resto son peers.
        var peers = lines.Skip(1).Select((l, i) => ParsePeer(l, i + 2)).ToList();
        return new WgStats(peers);
    }

    private static WgPeerStats ParsePeer(string line, int n)
    {
        var f = line.Split('\t');
        if (f.Length < 7) throw new FormatException($"Línea {n}: se esperaban al menos 7 campos.");

        var hs = Num(f[4], n);
        return new WgPeerStats(f[0], Opt(f[2]), Opt(f[3]),
            hs == 0 ? null : DateTimeOffset.FromUnixTimeSeconds(hs), Num(f[5], n), Num(f[6], n));
    }

    private static string? Opt(string v) => v is "(none)" or "" ? null : v;

    private static long Num(string v, int n) =>
        long.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var i)
            ? i : throw new FormatException($"Línea {n}: número no válido.");
}
