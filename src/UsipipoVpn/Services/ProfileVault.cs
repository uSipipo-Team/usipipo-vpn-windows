using System.Security.Cryptography;
using System.Text;
using UsipipoVpn.Core;
using Windows.Storage;

namespace UsipipoVpn.Services;

/// <summary>Guarda los perfiles .conf cifrados con DPAPI (ámbito usuario) en LocalFolder\profiles, como hace el WireGuard oficial.
/// Solo se descifra en memoria para generar el .conf temporal al conectar. Los errores nunca incluyen el contenido.</summary>
/// <remarks>Ámbito de usuario (no de equipo): el servicio del túnel nunca lee esta copia, solo el .conf temporal protegido de SecureRunDir.
/// El .conf original del usuario no se toca ni se borra.</remarks>
public sealed class ProfileVault(string dir)
{
    private static readonly byte[] Entropy = "uSipipo VPN profile v1"u8.ToArray();

    /// <summary>null sin identidad de paquete (no hay LocalFolder).</summary>
    public static ProfileVault? Create()
    {
        try { return new ProfileVault(Path.Combine(ApplicationData.Current.LocalFolder.Path, "profiles")); }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>Valida y cifra un .conf; devuelve la ruta del perfil cifrado. Un .conf inválido lanza y no escribe nada.</summary>
    public string Import(string source)
    {
        var text = File.ReadAllText(source);
        WgConfig.Parse(text);
        Directory.CreateDirectory(dir);
        var dest = ProfilePath.VaultFile(dir, source);
        File.WriteAllBytes(dest, ProtectedData.Protect(Encoding.UTF8.GetBytes(text), Entropy, DataProtectionScope.CurrentUser));
        return dest;
    }

    /// <summary>Texto del perfil: descifra los .conf.dpapi y lee tal cual los .conf en claro.</summary>
    public string Read(string path)
    {
        if (!ProfilePath.IsProtected(path)) return File.ReadAllText(path);
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { throw new InvalidOperationException("No se pudo descifrar el perfil (¿otro usuario o equipo?)."); }
    }
}
