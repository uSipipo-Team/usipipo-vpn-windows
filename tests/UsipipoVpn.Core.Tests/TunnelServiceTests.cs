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
        Assert.Equal("usipipo-engine.exe", cmd.File);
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
        Assert.Equal("/uninstall usipipo", r.Calls[0].Cmd.Arguments);
        Assert.True(r.Calls[0].Elevated);
    }

    private static readonly Dictionary<string, string> FakeHashes = new()
    {
        ["usipipo-engine.exe"] = new string('A', 64), ["tunnel.dll"] = new string('B', 64), ["wireguard.dll"] = new string('C', 64),
    };

    [Fact]
    public async Task InstallEngine_CopiaConElevacion()
    {
        var r = new FakeRunner();
        await new TunnelService(r).InstallEngineAsync(@"C:\App\engine", @"C:\Program Files\uSipipo VPN\engine", FakeHashes);
        var (cmd, elevated) = Assert.Single(r.Calls);
        Assert.Equal("powershell.exe", cmd.File);
        Assert.True(elevated);
    }

    [Fact]
    public async Task InstallEngine_CodigoDistintoDeCero_Lanza()
    {
        var r = new FakeRunner(exit: 1223);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TunnelService(r).InstallEngineAsync(@"C:\a", @"C:\b", FakeHashes));
        Assert.Contains("1223", ex.Message);
    }
}

public class EngineLocatorTests
{
    private const string Exe = @"C:\Program Files\uSipipo VPN\engine\usipipo-engine.exe";

    [Fact]
    public void Find_MotorCompleto_DevuelveLaRutaDelExe() =>
        Assert.Equal(Exe, EngineLocator.Find(@"C:\Program Files", _ => true));

    [Theory]
    [InlineData("usipipo-engine.exe")]
    [InlineData("tunnel.dll")]
    [InlineData("wireguard.dll")]
    public void Find_FaltaUnaPieza_DevuelveNulo(string missing) =>
        Assert.Null(EngineLocator.Find(@"C:\Program Files", f => !f.EndsWith(missing)));
}
