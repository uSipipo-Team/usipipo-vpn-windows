using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class TunnelCommandsTests
{
    [Theory]
    [InlineData("usipipo")]
    [InlineData("wg0")]
    [InlineData("mi-vpn_1.2+x=y")]
    public void ValidName_Acepta(string name) => Assert.True(TunnelCommands.IsValidName(name));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("con espacio")]
    [InlineData("a\"b")]
    [InlineData("a&calc")]
    [InlineData("..\\evil")]
    [InlineData("a/b")]
    [InlineData("nombre-demasiado-largo-de-33-chars-xx")]
    public void ValidName_Rechaza(string name) => Assert.False(TunnelCommands.IsValidName(name));

    [Fact]
    public void Install_UsaRutaEntreComillas()
    {
        var c = TunnelCommands.Install(@"C:\Users\x y\usipipo.conf");
        Assert.Equal("wireguard.exe", c.File);
        Assert.Equal("/installtunnelservice \"C:\\Users\\x y\\usipipo.conf\"", c.Arguments);
    }

    [Fact]
    public void Install_NombreDeArchivoInvalido_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Install(@"C:\t\a&b.conf"));

    [Fact]
    public void Install_SinExtensionConf_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Install(@"C:\t\usipipo.txt"));

    [Fact]
    public void Uninstall_UsaNombre() =>
        Assert.Equal("/uninstalltunnelservice usipipo", TunnelCommands.Uninstall("usipipo").Arguments);

    [Fact]
    public void Dump_UsaWg() =>
        Assert.Equal(("wg.exe", "show usipipo dump"), (TunnelCommands.Dump("usipipo").File, TunnelCommands.Dump("usipipo").Arguments));

    [Fact]
    public void Uninstall_NombreInvalido_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Uninstall("a b"));

    [Fact]
    public void ServiceName_EsElDeWireGuard() =>
        Assert.Equal("WireGuardTunnel$usipipo", TunnelCommands.ServiceName("usipipo"));
}
