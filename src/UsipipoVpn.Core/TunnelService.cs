namespace UsipipoVpn.Core;

public sealed record RunResult(int ExitCode, string Output);

/// <summary>Ejecuta un <see cref="Command"/>. La implementación real (en la app) pide UAC cuando <c>elevated</c> es true.</summary>
public interface IProcessRunner
{
    Task<RunResult> RunAsync(Command command, bool elevated, CancellationToken ct = default);
}

public sealed record WireGuardPaths(string WireGuardExe, string WgExe);

public static class WireGuardLocator
{
    /// <summary>Busca la instalación oficial de WireGuard; null si falta alguno de los dos ejecutables.</summary>
    public static WireGuardPaths? Find(string programFiles, Func<string, bool> fileExists)
    {
        var dir = Path.Combine(programFiles, "WireGuard");
        var wireguard = Path.Combine(dir, "wireguard.exe");
        var wg = Path.Combine(dir, "wg.exe");
        return fileExists(wireguard) && fileExists(wg) ? new WireGuardPaths(wireguard, wg) : null;
    }
}

/// <summary>Conecta/desconecta instalando el servicio de túnel de WireGuard y lee las estadísticas.</summary>
/// <remarks>Los errores solo incluyen el código de salida: la salida de los procesos puede contener claves.</remarks>
public sealed class TunnelService(IProcessRunner runner)
{
    public Task ConnectAsync(string confPath, CancellationToken ct = default) =>
        RunOrThrow(TunnelCommands.Install(confPath), ct);

    public Task DisconnectAsync(string name, CancellationToken ct = default) =>
        RunOrThrow(TunnelCommands.Uninstall(name), ct);

    public async Task<WgStats> GetStatsAsync(string name, CancellationToken ct = default)
    {
        var r = await runner.RunAsync(TunnelCommands.Dump(name), elevated: true, ct);
        return r.ExitCode == 0 ? WgDump.Parse(r.Output) : throw Failed(r.ExitCode);
    }

    private async Task RunOrThrow(Command cmd, CancellationToken ct)
    {
        var r = await runner.RunAsync(cmd, elevated: true, ct);
        if (r.ExitCode != 0) throw Failed(r.ExitCode);
    }

    private static InvalidOperationException Failed(int code) => new($"WireGuard terminó con código {code}.");
}
