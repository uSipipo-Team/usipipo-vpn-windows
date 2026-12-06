namespace UsipipoVpn.Core;

public sealed record RunResult(int ExitCode, string Output);

/// <summary>Ejecuta un <see cref="Command"/>. La implementación real (en la app) pide UAC cuando <c>elevated</c> es true.</summary>
public interface IProcessRunner
{
    Task<RunResult> RunAsync(Command command, bool elevated, CancellationToken ct = default);
}

/// <summary>Localiza el motor propio instalado en una carpeta protegida (solo admin puede escribir ahi).</summary>
public static class EngineLocator
{
    public const string ExeName = "usipipo-engine.exe";

    /// <summary>Carpeta protegida donde se instala el motor (bajo Program Files: solo admin escribe ahi).</summary>
    public static string InstallDir(string programFiles) => Path.Combine(programFiles, "uSipipo VPN", "engine");

    /// <summary>Ruta del exe si el motor esta completo (exe + tunnel.dll + wireguard.dll); null si falta algo.</summary>
    public static string? Find(string programFiles, Func<string, bool> fileExists)
    {
        var dir = InstallDir(programFiles);
        var exe = Path.Combine(dir, ExeName);
        return fileExists(exe) && fileExists(Path.Combine(dir, "tunnel.dll")) && fileExists(Path.Combine(dir, "wireguard.dll"))
            ? exe : null;
    }
}

/// <summary>Conecta/desconecta con el motor propio (crea/borra el servicio del túnel).</summary>
/// <remarks>Los errores solo incluyen el código de salida: la salida de los procesos puede contener claves.</remarks>
public sealed class TunnelService(IProcessRunner runner, TunnelBackend backend = TunnelBackend.OwnEngine)
{
    public TunnelBackend Backend => backend;

    public Task ConnectAsync(string confPath, CancellationToken ct = default) =>
        RunOrThrow(backend == TunnelBackend.OfficialWireGuard ? OfficialWireGuard.Install(confPath) : TunnelCommands.Install(confPath), ct);

    public Task DisconnectAsync(string name, CancellationToken ct = default) =>
        RunOrThrow(backend == TunnelBackend.OfficialWireGuard ? OfficialWireGuard.Uninstall(name) : TunnelCommands.Uninstall(name), ct);

    /// <summary>Copia el motor a la carpeta protegida (pide UAC). Se hace una vez, antes de la primera conexión.</summary>
    public Task InstallEngineAsync(string sourceDir, string destDir, IReadOnlyDictionary<string, string> sha256ByFile, CancellationToken ct = default) =>
        RunOrThrow(EngineInstall.CopyCommand(sourceDir, destDir, sha256ByFile), ct);

    private async Task RunOrThrow(Command cmd, CancellationToken ct)
    {
        var r = await runner.RunAsync(cmd, elevated: true, ct);
        if (r.ExitCode != 0) throw Failed(r.ExitCode);
    }

    private static InvalidOperationException Failed(int code) =>

        new($"El motor del túnel terminó con código {code}{(EngineExitCodes.Describe(code) is { } why ? $": {why}" : "")}.");
}
