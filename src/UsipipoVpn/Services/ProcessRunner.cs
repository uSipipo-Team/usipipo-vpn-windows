using System.ComponentModel;
using System.Diagnostics;
using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>
/// Ejecuta solo el motor propio instalado (<c>usipipo-engine.exe</c>) y el PowerShell de System32 (copia del motor).
/// Con <c>elevated</c> pide UAC y NO captura la salida (no es posible con runas): solo devuelve el código de salida.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    public const int UacCancelled = 1223;

    public async Task<RunResult> RunAsync(Command command, bool elevated, CancellationToken ct = default)
    {
        var exe = command.File switch
        {
            EngineLocator.ExeName => EngineLocator.Find(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), File.Exists)
                ?? throw new InvalidOperationException("El motor del túnel no está instalado."),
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
}
