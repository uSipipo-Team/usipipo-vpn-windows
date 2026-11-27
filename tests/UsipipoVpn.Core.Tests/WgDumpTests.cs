using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class WgDumpTests
{
    private const string Pub = "PUBPUBPUBPUBPUBPUBPUBPUBPUBPUBPUBPUBPUBPUB=";

    // Formato real de `wg show <if> dump`: separado por tabuladores; la 1.ª línea es la interfaz.
    private static string Dump(string handshake = "1700000000", string rx = "1024", string tx = "2048") =>
        "PRIVPRIVPRIV\tIFPUB\t51820\toff\n" +
        $"{Pub}\tPSKSECRET\t203.0.113.5:51820\t0.0.0.0/0\t{handshake}\t{rx}\t{tx}\t25\n";

    [Fact]
    public void Parse_LeeBytesYHandshake()
    {
        var s = WgDump.Parse(Dump());
        var p = Assert.Single(s.Peers);
        Assert.Equal(Pub, p.PublicKey);
        Assert.Equal("203.0.113.5:51820", p.Endpoint);
        Assert.Equal(1024, p.RxBytes);
        Assert.Equal(2048, p.TxBytes);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1700000000), p.LatestHandshake);
    }

    [Fact]
    public void Parse_HandshakeCero_EsNulo() =>
        Assert.Null(WgDump.Parse(Dump(handshake: "0")).Peers[0].LatestHandshake);

    [Fact]
    public void Parse_SumaTotales()
    {
        var text = Dump() + $"{Pub}\t(none)\t(none)\t10.0.0.0/8\t0\t1\t2\toff\n";
        var s = WgDump.Parse(text);
        Assert.Equal(1025, s.TotalRx);
        Assert.Equal(2050, s.TotalTx);
        Assert.Null(s.Peers[1].Endpoint);
    }

    [Fact]
    public void Parse_NoExponeClavesSecretas() =>
        Assert.DoesNotContain("SECRET", string.Join("|", WgDump.Parse(Dump()).Peers.Select(p => p.ToString())));

    [Theory]
    [InlineData("")]
    [InlineData("solo-interfaz\tx\t1\toff\n")]  // sin peers no es error: ver test aparte
    public void Parse_SinPeers_DevuelveListaVacia(string text) =>
        Assert.Empty(WgDump.Parse(text).Peers);

    [Fact]
    public void Parse_LineaDePeerCorta_LanzaFormatException() =>
        Assert.Throws<FormatException>(() => WgDump.Parse("a\tb\t1\toff\nPUB\tx\ty\n"));

    [Fact]
    public void Parse_NumeroInvalido_LanzaFormatException() =>
        Assert.Throws<FormatException>(() => WgDump.Parse(Dump(rx: "abc")));
}
