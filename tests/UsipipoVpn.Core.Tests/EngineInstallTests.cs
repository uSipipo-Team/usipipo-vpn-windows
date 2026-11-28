using System.Text;
using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class EngineInstallTests
{
    private static readonly string HashExe = new('A', 64), HashTunnel = new('B', 64), HashWg = new('C', 64);

    private static readonly Dictionary<string, string> Hashes = new()
    {
        ["usipipo-engine.exe"] = HashExe, ["tunnel.dll"] = HashTunnel, ["wireguard.dll"] = HashWg,
    };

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
        var s = Script(EngineInstall.CopyCommand(@"C:\App\engine", @"C:\Program Files\uSipipo VPN\engine", Hashes));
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
        var s = Script(EngineInstall.CopyCommand(@"C:\it's", @"C:\d", Hashes));
        Assert.Contains(@"'C:\it''s'", s);
    }

    [Fact]
    public void CopyCommand_VerificaElHashDeLaCopiaYLaBorraSiNoCoincide()
    {
        // Se comprueba el DESTINO (solo admin escribe ahí): verificar el origen dejaría una ventana para cambiarlo antes de copiar.
        var s = Script(EngineInstall.CopyCommand(@"C:\s", @"C:\d", Hashes));
        Assert.Contains("Get-FileHash -Algorithm SHA256", s);
        Assert.Contains($"'{HashExe}'", s);
        Assert.Contains($"'{HashTunnel}'", s);
        Assert.Contains($"'{HashWg}'", s);
        Assert.Contains("Remove-Item", s);
        Assert.Contains("throw", s);
    }

    [Fact]
    public void CopyCommand_CopiaElExeElUltimo()
    {
        // EngineLocator.Find solo mira el exe: si un hash falla a mitad, no debe quedar un exe "instalado" sin sus DLL verificadas.
        var s = Script(EngineInstall.CopyCommand(@"C:\s", @"C:\d", Hashes));
        Assert.True(s.IndexOf("usipipo-engine.exe", StringComparison.Ordinal) > s.IndexOf("tunnel.dll", StringComparison.Ordinal));
        Assert.True(s.IndexOf("usipipo-engine.exe", StringComparison.Ordinal) > s.IndexOf("wireguard.dll", StringComparison.Ordinal));
    }

    [Fact]
    public void CopyCommand_SinHashDeUnaPiezaLanza()
    {
        var incompleto = new Dictionary<string, string> { ["tunnel.dll"] = HashTunnel };
        Assert.Throws<ArgumentException>(() => EngineInstall.CopyCommand(@"C:\s", @"C:\d", incompleto));
    }

    [Fact]
    public void CopyCommand_HashQueNoEsSha256Lanza()
    {
        // El hash va dentro del script elevado: nunca debe poder llevar nada que no sea hexadecimal.
        var malo = new Dictionary<string, string>(Hashes) { ["tunnel.dll"] = "x'; calc; '" };
        Assert.Throws<FormatException>(() => EngineInstall.CopyCommand(@"C:\s", @"C:\d", malo));
    }

    [Fact]
    public void ParseSums_LeeNombreYHashIgnorandoLineasVacias()
    {
        var text = $"{HashExe}  usipipo-engine.exe\r\n\r\n{HashTunnel.ToLowerInvariant()}  tunnel.dll\r\n";
        var sums = EngineInstall.ParseSums(text);
        Assert.Equal(HashExe, sums["usipipo-engine.exe"]);
        Assert.Equal(HashTunnel, sums["tunnel.dll"]); // se normaliza a mayúsculas
    }

    [Fact]
    public void ParseSums_LineaMalformadaLanza()
        => Assert.Throws<FormatException>(() => EngineInstall.ParseSums("esto no es un hash"));
}
