using System.Text;
using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class EngineInstallTests
{
    private static string Script(Command c)
    {
        Assert.Equal("powershell.exe", c.File);
        const string prefix = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand ";
        Assert.StartsWith(prefix, c.Arguments);
        return Encoding.Unicode.GetString(Convert.FromBase64String(c.Arguments[prefix.Length..]));
    }

    [Fact]
    public void CopyCommand_CopiaSoloLasTresPiezasDelMotor()
    {
        var s = Script(EngineInstall.CopyCommand(@"C:\App\engine", @"C:\Program Files\uSipipo VPN\engine"));
        Assert.Contains(@"'C:\App\engine'", s);
        Assert.Contains(@"'C:\Program Files\uSipipo VPN\engine'", s);
        Assert.Contains("usipipo-engine.exe", s);
        Assert.Contains("tunnel.dll", s);
        Assert.Contains("wireguard.dll", s);
        Assert.Contains("$ErrorActionPreference='Stop'", s);
    }

    [Fact]
    public void CopyCommand_EscapaLasComillasSimples()
    {
        var s = Script(EngineInstall.CopyCommand(@"C:\it's", @"C:\d"));
        Assert.Contains(@"'C:\it''s'", s);
    }
}
