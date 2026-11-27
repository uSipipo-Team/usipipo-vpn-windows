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
    [InlineData("abc\n")]
    [InlineData("nombre-demasiado-largo-de-33-chars-xx")]
    public void ValidName_Rechaza(string name) => Assert.False(TunnelCommands.IsValidName(name));

    [Fact]
    public void Install_UsaRutaEntreComillas()
    {
        var c = TunnelCommands.Install(@"C:\Users\x y\usipipo.conf");
        Assert.Equal("usipipo-engine.exe", c.File);
        Assert.Equal("/install \"C:\\Users\\x y\\usipipo.conf\"", c.Arguments);
    }

    [Fact]
    public void Install_NombreDeArchivoInvalido_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Install(@"C:\t\a&b.conf"));

    [Fact]
    public void Install_SinExtensionConf_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Install(@"C:\t\usipipo.txt"));

    [Fact]
    public void Uninstall_UsaNombre() =>
        Assert.Equal(("usipipo-engine.exe", "/uninstall usipipo"), (TunnelCommands.Uninstall("usipipo").File, TunnelCommands.Uninstall("usipipo").Arguments));

    [Fact]
    public void Uninstall_NombreInvalido_Lanza() =>
        Assert.Throws<ArgumentException>(() => TunnelCommands.Uninstall("a b"));

    [Fact]
    public void ServiceName_EsElDeWireGuard() =>
        Assert.Equal("WireGuardTunnel$usipipo", TunnelCommands.ServiceName("usipipo"));
}

public class SafeNameTests
{
    [Theory]
    [InlineData("wg0-client-demo", "wg0-client-demo")]
    [InlineData("mi vpn (casa)", "mi-vpn-casa")]
    [InlineData("a&calc  \"x\"", "a-calc-x")]
    [InlineData("ñandú", "and")]
    [InlineData("---", "usipipo")]
    [InlineData("", "usipipo")]
    [InlineData("nombre-demasiado-largo-de-33-chars-xx", "nombre-demasiado-largo-de-33-cha")]
    public void SafeName_SiempreDevuelveUnNombreValido(string stem, string expected)
    {
        var name = TunnelCommands.SafeName(stem);
        Assert.Equal(expected, name);
        Assert.True(TunnelCommands.IsValidName(name));
    }
}
