using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class TunnelServiceTests
{
    private sealed class FakeRunner(int exit = 0, string output = "") : IProcessRunner
    {
        public List<(Command Cmd, bool Elevated)> Calls { get; } = [];
        public Task<RunResult> RunAsync(Command cmd, bool elevated, CancellationToken ct = default)
        {
            Calls.Add((cmd, elevated));
            return Task.FromResult(new RunResult(exit, output));
        }
    }

    [Fact]
    public async Task Connect_InstalaConElevacion()
    {
        var r = new FakeRunner();
        await new TunnelService(r).ConnectAsync(@"C:\t\usipipo.conf");
        var (cmd, elevated) = Assert.Single(r.Calls);
        Assert.Equal("wireguard.exe", cmd.File);
        Assert.True(elevated);
    }

    [Fact]
    public async Task Connect_CodigoDistintoDeCero_Lanza_SinFiltrarLaSalida()
    {
        var r = new FakeRunner(exit: 1, output: "PrivateKey = SECRETO");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TunnelService(r).ConnectAsync(@"C:\t\usipipo.conf"));
        Assert.DoesNotContain("SECRETO", ex.Message);
        Assert.Contains("1", ex.Message);
    }

    [Fact]
    public async Task Disconnect_Desinstala()
    {
        var r = new FakeRunner();
        await new TunnelService(r).DisconnectAsync("usipipo");
        Assert.Equal("/uninstalltunnelservice usipipo", r.Calls[0].Cmd.Arguments);
        Assert.True(r.Calls[0].Elevated);
    }

    [Fact]
    public async Task GetStats_ParseaElDump()
    {
        var dump = "priv\tpub\t51820\toff\nPEER\t(none)\t1.2.3.4:5\t0.0.0.0/0\t0\t10\t20\toff\n";
        var stats = await new TunnelService(new FakeRunner(output: dump)).GetStatsAsync("usipipo");
        Assert.Equal(10, stats.TotalRx);
        Assert.Equal(20, stats.TotalTx);
    }

    [Fact]
    public async Task GetStats_Fallo_Lanza()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TunnelService(new FakeRunner(exit: 1)).GetStatsAsync("usipipo"));
    }
}

public class WireGuardLocatorTests
{
    [Fact]
    public void Find_Instalado_DevuelveRutas()
    {
        var p = WireGuardLocator.Find(@"C:\Program Files", _ => true);
        Assert.Equal(@"C:\Program Files\WireGuard\wireguard.exe", p?.WireGuardExe);
        Assert.Equal(@"C:\Program Files\WireGuard\wg.exe", p?.WgExe);
    }

    [Fact]
    public void Find_FaltaUnExe_DevuelveNulo() =>
        Assert.Null(WireGuardLocator.Find(@"C:\Program Files", f => f.EndsWith("wg.exe")));
}
