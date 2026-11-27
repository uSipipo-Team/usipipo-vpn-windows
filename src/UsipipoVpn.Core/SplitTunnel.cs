using System.Net;
using System.Net.Sockets;

namespace UsipipoVpn.Core;

/// <summary>Bloque IPv4 normalizado (bits de host a cero).</summary>
public readonly record struct Cidr
{
    public uint Address { get; }
    public int Prefix { get; }

    public Cidr(uint address, int prefix)
    {
        Prefix = prefix;
        Address = address & Mask(prefix);
    }

    private static uint Mask(int prefix) => prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);

    public bool Contains(Cidr other) => Prefix <= other.Prefix && (other.Address & Mask(Prefix)) == Address;

    public static Cidr Parse(string text)
    {
        var parts = (text ?? "").Trim().Split('/');
        if (parts.Length > 2
            || !IPAddress.TryParse(parts[0], out var ip)
            || ip.AddressFamily != AddressFamily.InterNetwork
            || parts[0].Count(c => c == '.') != 3)
            throw new FormatException($"IPv4/CIDR no válido: '{text}'");

        var prefix = 32;
        if (parts.Length == 2 && (!int.TryParse(parts[1], out prefix) || prefix is < 0 or > 32))
            throw new FormatException($"Prefijo no válido: '{text}'");

        var b = ip.GetAddressBytes();
        return new Cidr((uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]), prefix);
    }

    public override string ToString() =>
        $"{Address >> 24}.{(Address >> 16) & 255}.{(Address >> 8) & 255}.{Address & 255}/{Prefix}";
}

/// <summary>Calcula el AllowedIPs de WireGuard para el split tunneling.</summary>
/// <remarks>shortcut: solo IPv4; con exclusiones el tráfico IPv6 no entra al túnel. Ampliar si algún servidor lo exige.</remarks>
public static class SplitTunnel
{
    /// <summary>Todo el espacio IPv4 menos <paramref name="excluded"/> (VPN para todo excepto estos destinos).</summary>
    public static IReadOnlyList<Cidr> AllExcept(IEnumerable<Cidr> excluded)
    {
        var result = new List<Cidr> { new(0, 0) };
        foreach (var ex in excluded.Distinct())
            result = result.SelectMany(c => Subtract(c, ex)).ToList();
        return result.OrderBy(c => c.Address).ThenBy(c => c.Prefix).ToList();
    }

    /// <summary>Solo estos destinos van por la VPN.</summary>
    public static IReadOnlyList<Cidr> Only(IEnumerable<Cidr> included) =>
        included.Distinct().OrderBy(c => c.Address).ThenBy(c => c.Prefix).ToList();

    public static string ToAllowedIps(IEnumerable<Cidr> cidrs) => string.Join(", ", cidrs);

    /// <summary>Quita <paramref name="excluded"/> de cada bloque de <paramref name="blocks"/>.</summary>
    public static IReadOnlyList<Cidr> Without(IEnumerable<Cidr> blocks, IEnumerable<Cidr> excluded)
    {
        var result = blocks.ToList();
        foreach (var ex in excluded.Distinct())
            result = result.SelectMany(c => Subtract(c, ex)).ToList();
        return result;
    }

    private static IEnumerable<Cidr> Subtract(Cidr block, Cidr ex)
    {
        if (ex.Contains(block)) yield break;                       // el bloque entero se excluye
        if (!block.Contains(ex)) { yield return block; yield break; } // sin solape

        var next = block.Prefix + 1;                               // ex está dentro: partir en dos mitades
        foreach (var half in new[] { new Cidr(block.Address, next), new Cidr(block.Address | 1u << (32 - next), next) })
            foreach (var r in Subtract(half, ex))
                yield return r;
    }
}
