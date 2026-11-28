using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class HelperProtocolTests
{
    private const string Run = @"C:\ProgramData\uSipipoVpn\run";

    [Fact]
    public void Install_EnLaCarpetaDeEjecucion_PideI()
    {
        var cmd = TunnelCommands.Install(Run + @"\wg0-client.conf");
        Assert.Equal("I wg0-client\n", HelperProtocol.ToRequest(cmd, Run));
    }

    [Fact]
    public void Install_ConBarraFinalEnLaCarpeta_TambienSirve()
    {
        var cmd = TunnelCommands.Install(Run + @"\wg0.conf");
        Assert.Equal("I wg0\n", HelperProtocol.ToRequest(cmd, Run + @"\"));
    }

    [Fact]
    public void Install_FueraDeLaCarpeta_NoSeEnvia()
    {
        var cmd = TunnelCommands.Install(@"C:\Users\x\Downloads\wg0.conf");
        Assert.Null(HelperProtocol.ToRequest(cmd, Run));
    }

    [Fact]
    public void Uninstall_PideU() =>
        Assert.Equal("U wg0\n", HelperProtocol.ToRequest(TunnelCommands.Uninstall("wg0"), Run));

    [Theory]
    [InlineData("/install \"C:\\ProgramData\\uSipipoVpn\\run\\a b.conf\"")]
    [InlineData("/uninstall a&b")]
    [InlineData("/uninstall ")]
    [InlineData("/service x")]
    [InlineData("")]
    public void ArgumentosRaros_NoSeEnvian(string args) =>
        Assert.Null(HelperProtocol.ToRequest(new Command(EngineLocator.ExeName, args), Run));

    [Fact]
    public void OtroEjecutable_NoSeEnvia() =>
        Assert.Null(HelperProtocol.ToRequest(new Command("powershell.exe", "/uninstall wg0"), Run));

    [Theory]
    [InlineData("0\n", 0)]
    [InlineData("21\r\n", 21)]
    [InlineData("  7 ", 7)]
    public void Respuesta_Valida(string text, int code) => Assert.Equal(code, HelperProtocol.ParseReply(text));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1 2")]
    [InlineData(null)]
    public void Respuesta_Invalida(string? text) => Assert.Null(HelperProtocol.ParseReply(text));
}
