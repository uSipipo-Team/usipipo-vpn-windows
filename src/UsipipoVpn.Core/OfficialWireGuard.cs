namespace UsipipoVpn.Core;

/// <summary>Quién levanta el túnel: el motor propio (edición completa) o el WireGuard oficial instalado (edición lite).</summary>
public enum TunnelBackend { OwnEngine, OfficialWireGuard }

/// <summary>
/// WireGuard oficial (<c>wireguard.exe</c>, firmado por WireGuard LLC): lo bloquea menos Smart App Control que el motor propio sin firmar.
/// Contrapartida: <c>/installtunnelservice</c> exige administrador y no hay servicio auxiliar, así que cada conectar/desconectar pide UAC.
/// </summary>
public static class OfficialWireGuard
{
    public const string ExeName = "wireguard.exe";

    /// <summary>Ruta de la instalación oficial (carpeta protegida bajo Program Files), o null si no está instalado.</summary>
    public static string? Find(string programFiles, Func<string, bool> fileExists)
    {
        var exe = Path.Combine(programFiles, "WireGuard", ExeName);
        return fileExists(exe) ? exe : null;
    }

    public static Command Install(string confPath)
    {
        TunnelCommands.Install(confPath); // misma validación: .conf sin comillas y nombre de túnel válido
        return new(ExeName, $"/installtunnelservice \"{confPath}\"");
    }

    public static Command Uninstall(string name)
    {
        TunnelCommands.Uninstall(name); // valida el nombre
        return new(ExeName, $"/uninstalltunnelservice {name}");
    }
}
