using System.Text.RegularExpressions;

namespace UsipipoVpn.Core;

/// <summary>Comando externo a ejecutar (sin shell: el llamador debe usar ProcessStartInfo con UseShellExecute según corresponda).</summary>
public sealed record Command(string File, string Arguments);

/// <summary>Construye los comandos de <c>wireguard.exe</c> / <c>wg.exe</c>. Valida nombres para evitar inyección de argumentos.</summary>
public static partial class TunnelCommands
{
    // Misma regla que WireGuard para nombres de túnel.
    [GeneratedRegex("^[A-Za-z0-9_=+.-]{1,32}$")]
    private static partial Regex NameRegex();

    public static bool IsValidName(string? name) => name is not null && NameRegex().IsMatch(name);

    public static string ServiceName(string name) => $"WireGuardTunnel${Checked(name)}";

    public static Command Install(string confPath)
    {
        if (confPath is null || confPath.Contains('"')
            || !string.Equals(Path.GetExtension(confPath), ".conf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("La ruta debe ser un archivo .conf sin comillas.", nameof(confPath));

        Checked(Path.GetFileNameWithoutExtension(confPath));
        return new("wireguard.exe", $"/installtunnelservice \"{confPath}\"");
    }

    public static Command Uninstall(string name) => new("wireguard.exe", $"/uninstalltunnelservice {Checked(name)}");

    public static Command Dump(string name) => new("wg.exe", $"show {Checked(name)} dump");

    private static string Checked(string name) =>
        IsValidName(name) ? name : throw new ArgumentException("Nombre de túnel no válido.", nameof(name));
}
