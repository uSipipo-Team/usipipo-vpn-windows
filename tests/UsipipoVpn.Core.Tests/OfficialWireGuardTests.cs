using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

/// <summary>Edición «lite»: el túnel lo levanta el WireGuard oficial instalado (firmado por WireGuard LLC), no el motor propio.</summary>
public class OfficialWireGuardTests
{
    private const string Exe = @"C:\Program Files\WireGuard\wireguard.exe";

    [Fact]
    public void Find_Instalado_DevuelveLaRutaDelExe() =>
        Assert.Equal(Exe, OfficialWireGuard.Find(@"C:\Program Files", f => f == Exe));

    [Fact]
    public void Find_NoInstalado_DevuelveNulo() =>
        Assert.Null(OfficialWireGuard.Find(@"C:\Program Files", _ => false));

    [Fact]
    public void Install_UsaInstallTunnelService()
    {
        var c = OfficialWireGuard.Install(@"C:\ProgramData\uSipipoVpn\run\usipipo.conf");
        Assert.Equal("wireguard.exe", c.File);
        Assert.Equal("/installtunnelservice \"C:\\ProgramData\\uSipipoVpn\\run\\usipipo.conf\"", c.Arguments);
    }

    [Theory]
    [InlineData("C:\\t\\a\".conf")]       // comillas: inyeccion de argumentos
    [InlineData("C:\\t\\usipipo.txt")]    // no es .conf
    [InlineData("C:\\t\\a b.conf")]       // nombre de tunel no valido
    public void Install_EntradaInvalida_Lanza(string path) =>
        Assert.Throws<ArgumentException>(() => OfficialWireGuard.Install(path));

    [Fact]
    public void Uninstall_UsaUninstallTunnelService() =>
        Assert.Equal("/uninstalltunnelservice usipipo", OfficialWireGuard.Uninstall("usipipo").Arguments);

    [Fact]
    public void Uninstall_NombreInvalido_Lanza() =>
        Assert.Throws<ArgumentException>(() => OfficialWireGuard.Uninstall("a b"));

    [Fact]
    public void ElServicioAuxiliarNoAtiendeAlWireGuardOficial() =>
        // El servicio auxiliar solo conoce el motor propio: con el oficial se cae a UAC (wireguard.exe es el firmado, no hay otra vía).
        Assert.Null(HelperProtocol.ToRequest(OfficialWireGuard.Uninstall("usipipo"), @"C:\run"));
}

public class TunnelServiceOfficialTests
{
    private sealed class FakeRunner : IProcessRunner
    {
        public List<(Command Cmd, bool Elevated)> Calls { get; } = [];
        public Task<RunResult> RunAsync(Command cmd, bool elevated, CancellationToken ct = default)
        {
            Calls.Add((cmd, elevated));
            return Task.FromResult(new RunResult(0, ""));
        }
    }

    [Fact]
    public async Task Connect_ConElWireGuardOficial_UsaWireguardExeConElevacion()
    {
        var r = new FakeRunner();
        await new TunnelService(r, TunnelBackend.OfficialWireGuard).ConnectAsync(@"C:\t\usipipo.conf");
        var (cmd, elevated) = Assert.Single(r.Calls);
        Assert.Equal("wireguard.exe", cmd.File);
        Assert.True(elevated);
    }

    [Fact]
    public async Task Disconnect_ConElWireGuardOficial_UsaUninstallTunnelService()
    {
        var r = new FakeRunner();
        await new TunnelService(r, TunnelBackend.OfficialWireGuard).DisconnectAsync("usipipo");
        Assert.Equal("/uninstalltunnelservice usipipo", r.Calls[0].Cmd.Arguments);
    }

    [Fact]
    public async Task PorDefectoSigueSiendoElMotorPropio()
    {
        var r = new FakeRunner();
        await new TunnelService(r).DisconnectAsync("usipipo");
        Assert.Equal("usipipo-engine.exe", r.Calls[0].Cmd.File);
    }
}
