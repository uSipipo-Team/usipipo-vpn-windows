using System.Text;
using System.Text.RegularExpressions;

namespace UsipipoVpn.Core;

/// <summary>Comando que copia las tres piezas del motor a la carpeta protegida (solo admin escribe ahí) y verifica su SHA-256.</summary>
/// <remarks>
/// El script se pasa con <c>-EncodedCommand</c> (UTF-16 en base64): las rutas van entre comillas simples y
/// escapadas, así nada se interpreta como código. Los hashes esperados deben venir de la propia app (recurso incrustado),
/// no de la carpeta de origen: quien pueda cambiar la DLL de origen también cambiaría un archivo de sumas junto a ella.
/// Se verifica la COPIA (no el origen) para que no haya ventana entre comprobar y copiar; si no coincide, se borra y falla.
/// </remarks>
public static partial class EngineInstall
{
    // El exe va el último: EngineLocator.Find solo lo mira a él, así que un fallo de hash a mitad no deja un motor "instalado".
    private static readonly string[] Files = ["tunnel.dll", "wireguard.dll", "usipipo-engine.exe"];

    public static Command CopyCommand(string sourceDir, string destDir, IReadOnlyDictionary<string, string> sha256ByFile)
    {
        var pairs = string.Join(",", Files.Select(f => $"@({Quote(f)},{Quote(HashFor(sha256ByFile, f))})"));
        var script = $"$ErrorActionPreference='Stop'; New-Item -ItemType Directory -Force {Quote(destDir)} | Out-Null; " +
                     $"foreach($p in @({pairs})){{ $d=Join-Path {Quote(destDir)} $p[0]; " +
                     $"Copy-Item -LiteralPath (Join-Path {Quote(sourceDir)} $p[0]) -Destination $d -Force; " +
                     "if((Get-FileHash -Algorithm SHA256 -LiteralPath $d).Hash -ne $p[1]){ Remove-Item -LiteralPath $d -Force; throw 'hash' } }";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        return new("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {encoded}");
    }

    /// <summary>Lee un SHA256SUMS.txt (<c>HASH  nombre</c> por línea) a nombre → hash en mayúsculas.</summary>
    public static Dictionary<string, string> ParseSums(string text)
    {
        var sums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var m = SumLine().Match(line);
            if (!m.Success) throw new FormatException("Línea de hashes del motor mal formada.");
            sums[m.Groups[2].Value] = m.Groups[1].Value.ToUpperInvariant();
        }

        return sums;
    }

    private static string HashFor(IReadOnlyDictionary<string, string> sums, string file)
    {
        if (!sums.TryGetValue(file, out var hash)) throw new ArgumentException($"Falta el hash de {file}.", nameof(sums));
        if (!Sha256Hex().IsMatch(hash)) throw new FormatException($"El hash de {file} no es SHA-256.");
        return hash.ToUpperInvariant();
    }

    private static string Quote(string s) => "'" + s.Replace("'", "''") + "'";

    [GeneratedRegex(@"^([0-9A-Fa-f]{64})\s+(\S+)$")]
    private static partial Regex SumLine();

    [GeneratedRegex(@"^[0-9A-Fa-f]{64}$")]
    private static partial Regex Sha256Hex();
}
