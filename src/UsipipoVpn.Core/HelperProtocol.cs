using System.Globalization;

namespace UsipipoVpn.Core;

/// <summary>
/// Protocolo con el servicio auxiliar de uSipipo VPN (<c>usipipo-engine.exe /helper</c>, corre como SYSTEM y lo instala el instalador).
/// Evita pedir UAC en cada conectar/desconectar: la app le manda una línea ASCII y recibe el código de salida.
/// </summary>
/// <remarks>
/// Solo viaja el nombre del túnel (validado con la regla de WireGuard): el servicio arma él mismo la ruta del .conf
/// dentro de <c>%ProgramData%\uSipipoVpn\run</c>, así que el mensaje nunca puede apuntar a otro archivo.
/// </remarks>
public static class HelperProtocol
{
    public const string PipeName = "usipipo-helper";

    /// <summary>Línea de petición (<c>I nombre\n</c> instalar, <c>U nombre\n</c> quitar) o null si el comando no es de los que atiende el servicio.</summary>
    public static string? ToRequest(Command command, string runDir)
    {
        if (command.File != EngineLocator.ExeName) return null;
        var args = command.Arguments;

        const string uninstall = "/uninstall ";
        if (args.StartsWith(uninstall, StringComparison.Ordinal))
        {
            var name = args[uninstall.Length..];
            return TunnelCommands.IsValidName(name) ? $"U {name}\n" : null;
        }

        const string install = "/install \"";
        if (args.StartsWith(install, StringComparison.Ordinal) && args.EndsWith('"') && args.Length > install.Length)
        {
            var path = args[install.Length..^1];
            if (path.Contains('"') || !string.Equals(Path.GetExtension(path), ".conf", StringComparison.OrdinalIgnoreCase)) return null;
            var dir = Path.GetDirectoryName(path);
            if (dir is null || !string.Equals(dir.TrimEnd('\\'), runDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return null;
            var name = Path.GetFileNameWithoutExtension(path);
            return TunnelCommands.IsValidName(name) ? $"I {name}\n" : null;
        }

        return null;
    }

    /// <summary>Código de salida que devuelve el servicio (<c>"0\n"</c>); null si la respuesta no es un entero.</summary>
    public static int? ParseReply(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var code) ? code : null;
}
