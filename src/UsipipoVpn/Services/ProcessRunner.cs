using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>
/// Ejecuta solo el motor propio instalado (<c>usipipo-engine.exe</c>) y el PowerShell de System32 (copia del motor).
/// Conectar y desconectar van primero por el servicio auxiliar que instala el instalador (sin UAC); si no está
/// (instalación de desarrollo o servicio parado) se cae a UAC. Con UAC no se captura la salida (no es posible con
/// runas): solo se devuelve el código de salida.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public const int UacCancelled = 1223;

    /// <summary>¿Existe la tubería del servicio auxiliar? Solo lista las tuberías (no se conecta). Si no se puede saber, true: no alarmar.</summary>
    public static bool HelperAvailable()
    {
        try { return Directory.EnumerateFiles(@"\\.\pipe\").Any(p => p.EndsWith(HelperProtocol.PipeName, StringComparison.OrdinalIgnoreCase)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }

    public async Task<RunResult> RunAsync(Command command, bool elevated, CancellationToken ct = default)
    {
        if (elevated && HelperProtocol.ToRequest(command, SecureRunDir.Dir) is { } request
            && await TryHelperAsync(request, ct) is { } code)
            return new RunResult(code, "");

        var exe = command.File switch
        {
            EngineLocator.ExeName => EngineLocator.Find(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), File.Exists)
                ?? throw new InvalidOperationException("El motor del túnel no está instalado."),
            OfficialWireGuard.ExeName => OfficialWireGuard.Find(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), File.Exists)
                ?? throw new InvalidOperationException("WireGuard no está instalado (https://www.wireguard.com/install/)."),
            "powershell.exe" => Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            _ => throw new ArgumentException("Ejecutable no permitido.", nameof(command)),
        };

        var psi = elevated
            ? new ProcessStartInfo(exe, command.Arguments) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }
            : new ProcessStartInfo(exe, command.Arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };

        try
        {
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("No se pudo iniciar el proceso.");
            var output = elevated ? Task.FromResult("") : p.StandardOutput.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            return new RunResult(p.ExitCode, await output);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UacCancelled)
        {
            return new RunResult(UacCancelled, "");
        }
    }

    /// <summary>Pide la operación al servicio auxiliar. Devuelve su código de salida, o null si no está disponible (→ UAC).</summary>
    private static async Task<int?> TryHelperAsync(string request, CancellationToken ct)
    {
        try
        {
            await using var pipe = new NamedPipeClientStream(".", HelperProtocol.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(1000, ct);   // sin servicio no existe la tubería: se agota enseguida
            await pipe.WriteAsync(Encoding.ASCII.GetBytes(request), ct);
            await pipe.FlushAsync(ct);

            // Instalar/quitar tarda unos segundos como mucho; el servicio responde y cierra.
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            using var reader = new StreamReader(pipe, Encoding.ASCII, leaveOpen: true);
            return HelperProtocol.ParseReply(await reader.ReadLineAsync(limit.Token));
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
    }
}
