using System.Runtime.InteropServices;
using Windows.ApplicationModel;

namespace UsipipoVpn.Services;

/// <summary>"Iniciar con Windows" mediante la tarea de inicio del paquete MSIX (declarada en Package.appxmanifest). Nunca lanza.</summary>
public static class StartupSetting
{
    private const string TaskId = "UsipipoVpnStartup";

    /// <summary>Estado actual; nulo si no se puede consultar (por ejemplo, la app no está empaquetada).</summary>
    public static async Task<StartupTaskState?> GetStateAsync()
    {
        try { return (await StartupTask.GetAsync(TaskId)).State; }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or COMException or FileNotFoundException) { return null; }
    }

    public static bool IsOn(StartupTaskState? state) => state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;

    /// <summary>Activa o desactiva y devuelve el estado resultante. Si el usuario lo desactivó en Windows (Configuración → Aplicaciones → Inicio), no se puede reactivar desde aquí.</summary>
    public static async Task<StartupTaskState?> SetAsync(bool on)
    {
        try
        {
            var task = await StartupTask.GetAsync(TaskId);
            if (on) return await task.RequestEnableAsync();
            task.Disable();
            return task.State;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or COMException or FileNotFoundException) { return null; }
    }
}
