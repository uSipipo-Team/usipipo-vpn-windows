using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class SplitTunnelTests
{
    // Direcciones cubiertas por una lista de CIDR (permite verificar sin depender del orden).
    private static long Covered(IEnumerable<Cidr> cidrs) => cidrs.Sum(c => 1L << (32 - c.Prefix));

    [Fact]
    public void AllExcept_sin_exclusiones_es_todo_IPv4()
    {
        Assert.Equal("0.0.0.0/0", SplitTunnel.ToAllowedIps(SplitTunnel.AllExcept([])));
    }

    [Fact]
    public void AllExcept_un_host_cubre_todo_menos_ese_host()
    {
        var host = Cidr.Parse("1.1.1.1");
        var r = SplitTunnel.AllExcept([host]);

        Assert.Equal((1L << 32) - 1, Covered(r));
        Assert.DoesNotContain(r, c => c.Contains(host));
        Assert.Equal(32, r.Count);
    }

    [Fact]
    public void AllExcept_exclusiones_solapadas_no_restan_dos_veces()
    {
        var r = SplitTunnel.AllExcept([Cidr.Parse("10.0.0.0/8"), Cidr.Parse("10.1.2.3")]);

        Assert.Equal((1L << 32) - (1L << 24), Covered(r));
    }

    [Fact]
    public void Only_devuelve_solo_lo_pedido_sin_duplicados()
    {
        var r = SplitTunnel.Only([Cidr.Parse("8.8.8.8"), Cidr.Parse("8.8.8.8"), Cidr.Parse("9.9.9.0/24")]);

        Assert.Equal("8.8.8.8/32, 9.9.9.0/24", SplitTunnel.ToAllowedIps(r));
    }

    [Theory]
    [InlineData("1.2.3.4", "1.2.3.4/32")]
    [InlineData("10.1.2.3/8", "10.0.0.0/8")] // normaliza los bits de host
    public void Parse_normaliza(string entrada, string esperado) => Assert.Equal(esperado, Cidr.Parse(entrada).ToString());

    [Theory]
    [InlineData("")]
    [InlineData("256.1.1.1")]
    [InlineData("1.2.3.4/33")]
    [InlineData("example.com")]
    public void Parse_rechaza_basura(string entrada) => Assert.Throws<FormatException>(() => Cidr.Parse(entrada));
}
