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
