using System.Security.AccessControl;
using System.Security.Principal;

namespace UsipipoVpn.Services;

/// <summary>Carpeta del .conf temporal con rutas. Contiene la clave privada: solo tu usuario, SYSTEM y Administradores.</summary>
/// <remarks>
/// Está en ProgramData y no en AppData: la app va empaquetada (MSIX) y AppData se virtualiza,
/// así que el servicio de WireGuard (elevado) no vería el archivo. Se borra al desconectar.
/// </remarks>
public static class SecureRunDir
{
    public static string Dir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "uSipipoVpn", "run");

    /// <summary>Borra los .conf (con clave privada) que quedaron de una sesión cerrada estando conectada. Respeta los de un túnel aún activo.</summary>
    public static void CleanOrphans()
    {
        if (!Directory.Exists(Dir)) return;
        var adapters = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Select(n => n.Name);
        foreach (var path in Core.OrphanConf.Find(Directory.EnumerateFiles(Dir), adapters))
        {
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* se reintenta al próximo arranque */ }
        }
    }

    public static string Ensure()
    {
        Directory.CreateDirectory(Dir);

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        SecurityIdentifier[] allowed =
        [
            WindowsIdentity.GetCurrent().User!,
            new(WellKnownSidType.LocalSystemSid, null),
            new(WellKnownSidType.BuiltinAdministratorsSid, null),
        ];
        foreach (var sid in allowed)
            security.AddAccessRule(new FileSystemAccessRule(
                sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));

        new DirectoryInfo(Dir).SetAccessControl(security);
        return Dir;
    }
}
