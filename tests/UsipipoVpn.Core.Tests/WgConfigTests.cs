using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class WgConfigTests
{
    // Claves FALSAS (32 bytes de relleno en base64). Nunca usar claves reales en tests.
    private static readonly string K1 = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray());
    private static readonly string K2 = Convert.ToBase64String(Enumerable.Repeat((byte)2, 32).ToArray());
    private static readonly string K3 = Convert.ToBase64String(Enumerable.Repeat((byte)3, 32).ToArray());

    private static string Sample() => $"""
        # comentario
        [Interface]
        PrivateKey = {K1}
        Address = 10.8.0.2/32
        DNS = 1.1.1.1, 8.8.8.8
        MTU = 1380

        [Peer]
        PublicKey = {K2}
        PresharedKey = {K3}
        Endpoint = vpn.example.com:51820
        AllowedIPs = 0.0.0.0/0
        PersistentKeepalive = 25
        """;

    [Fact]
    public void Parse_LeeInterfazYPeer()
    {
        var c = WgConfig.Parse(Sample());
        Assert.Equal(K1, c.PrivateKey);
        Assert.Equal("10.8.0.2/32", c.Address);
        Assert.Equal("1.1.1.1, 8.8.8.8", c.Dns);
        Assert.Equal(1380, c.Mtu);
        var p = Assert.Single(c.Peers);
        Assert.Equal(K2, p.PublicKey);
        Assert.Equal(K3, p.PresharedKey);
        Assert.Equal("vpn.example.com:51820", p.Endpoint);
        Assert.Equal("0.0.0.0/0", p.AllowedIps);
        Assert.Equal(25, p.PersistentKeepalive);
    }

    [Fact]
    public void Serialize_RoundTrip_ConservaTodo()
    {
        var a = WgConfig.Parse(Sample());
        var b = WgConfig.Parse(a.Serialize());
        Assert.Equal(a.Serialize(), b.Serialize());
        Assert.Equal(a.Peers[0].Endpoint, b.Peers[0].Endpoint);
    }

    [Fact]
    public void Parse_ConservaClavesDesconocidas()
    {
        var text = Sample().Replace("MTU = 1380", "MTU = 1380\nPostUp = echo hola");
        Assert.Contains("PostUp = echo hola", WgConfig.Parse(text).Serialize());
    }

    [Fact]
    public void Masked_OcultaClavesPrivadaYPreCompartida()
    {
        var m = WgConfig.Parse(Sample()).Masked();
        Assert.DoesNotContain(K1, m);
        Assert.DoesNotContain(K3, m);
        Assert.Contains(K2, m); // la pública no es secreta
    }

    [Fact]
    public void WithAllowedIps_ReemplazaEnTodosLosPeers()
    {
        var c = WgConfig.Parse(Sample()).WithAllowedIps("10.0.0.0/8");
        Assert.Equal("10.0.0.0/8", c.Peers[0].AllowedIps);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[Peer]\nPublicKey = AAAA")]                                  // sin [Interface]
    [InlineData("[Interface]\nAddress = 10.0.0.2/32")]                        // sin PrivateKey
    [InlineData("[Interface]\nPrivateKey = no-es-base64\nAddress = 10.0.0.2/32")]
    [InlineData("[Interface]\nlinea sin igual")]
    [InlineData("[Otra]\nA = 1")]
    public void Parse_Invalido_LanzaFormatException(string text) =>
        Assert.Throws<FormatException>(() => WgConfig.Parse(text));

    [Fact]
    public void Parse_MtuNoNumerico_LanzaFormatException()
    {
        var text = Sample().Replace("MTU = 1380", "MTU = abc");
        Assert.Throws<FormatException>(() => WgConfig.Parse(text));
    }

    [Fact]
    public void Parse_ToleraEspaciosYCRLF()
    {
        var text = Sample().Replace("\n", "\r\n").Replace(" = ", "=");
        Assert.Equal(K1, WgConfig.Parse(text).PrivateKey);
    }
}
