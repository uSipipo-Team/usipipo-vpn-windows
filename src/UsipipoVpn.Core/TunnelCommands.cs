using System.Text.RegularExpressions;

namespace UsipipoVpn.Core;

/// <summary>Comando externo a ejecutar (sin shell: el llamador debe usar ProcessStartInfo con UseShellExecute según corresponda).</summary>
public sealed record Command(string File, string Arguments);

/// <summary>Construye los comandos del motor propio (<c>usipipo-engine.exe</c>). Valida nombres para evitar inyección de argumentos.</summary>
public static partial class TunnelCommands
{
    // Misma regla que WireGuard para nombres de túnel.
    [GeneratedRegex("^[A-Za-z0-9_=+.-]{1,32}\\z")]
    private static partial Regex NameRegex();

    [GeneratedRegex("[^A-Za-z0-9_=+.-]+")]
    private static partial Regex InvalidRunRegex();

    public static bool IsValidName(string? name) => name is not null && NameRegex().IsMatch(name);

    /// <summary>Nombre de túnel válido derivado del nombre del archivo (caracteres raros → «-», máx. 32; «usipipo» si queda vacío).</summary>
    public static string SafeName(string? stem)
    {
        var s = InvalidRunRegex().Replace(stem ?? "", "-").Trim('-');
        if (s.Length > 32) s = s[..32].Trim('-');
        return s.Length == 0 ? "usipipo" : s;
    }

    public static string ServiceName(string name) => $"WireGuardTunnel${Checked(name)}";

    public static Command Install(string confPath)
    {
        if (confPath is null || confPath.Contains('"')
            || !string.Equals(Path.GetExtension(confPath), ".conf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("La ruta debe ser un archivo .conf sin comillas.", nameof(confPath));

        Checked(Path.GetFileNameWithoutExtension(confPath));
        return new(EngineLocator.ExeName, $"/install \"{confPath}\"");
    }

    public static Command Uninstall(string name) => new(EngineLocator.ExeName, $"/uninstall {Checked(name)}");

    private static string Checked(string name) =>
        IsValidName(name) ? name : throw new ArgumentException("Nombre de túnel no válido.", nameof(name));
}
