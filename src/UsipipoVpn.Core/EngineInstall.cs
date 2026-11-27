using System.Text;

namespace UsipipoVpn.Core;

/// <summary>Comando que copia las tres piezas del motor a la carpeta protegida (solo admin escribe ahí).</summary>
/// <remarks>
/// El script se pasa con <c>-EncodedCommand</c> (UTF-16 en base64): las rutas van entre comillas simples y
/// escapadas, así nada se interpreta como código.
/// shortcut: copia sin verificar hashes; el origen debe ser de solo lectura (paquete MSIX), no una carpeta del usuario.
/// </remarks>
public static class EngineInstall
{
    private static readonly string[] Files = ["usipipo-engine.exe", "tunnel.dll", "wireguard.dll"];

    public static Command CopyCommand(string sourceDir, string destDir)
    {
        var list = string.Join(",", Files.Select(Quote));
        var script = $"$ErrorActionPreference='Stop'; New-Item -ItemType Directory -Force {Quote(destDir)} | Out-Null; " +
                     $"foreach($f in {list}){{ Copy-Item -LiteralPath (Join-Path {Quote(sourceDir)} $f) -Destination {Quote(destDir)} -Force }}";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        return new("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}");
    }

    private static string Quote(string s) => "'" + s.Replace("'", "''") + "'";
}
