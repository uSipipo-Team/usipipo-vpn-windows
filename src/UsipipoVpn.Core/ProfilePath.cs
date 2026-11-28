namespace UsipipoVpn.Core;

/// <summary>Rutas de perfiles: un .conf en claro (importado) o su copia cifrada con DPAPI (.conf.dpapi), como hace el WireGuard oficial.</summary>
public static class ProfilePath
{
    private const string Conf = ".conf";
    private const string Protected = ".conf.dpapi";

    public static bool IsProfile(string path) => path.EndsWith(Conf, StringComparison.OrdinalIgnoreCase) || IsProtected(path);

    public static bool IsProtected(string path) => path.EndsWith(Protected, StringComparison.OrdinalIgnoreCase);

    /// <summary>Nombre del perfil sin carpeta ni extensiones (.conf / .conf.dpapi).</summary>
    public static string Name(string path)
    {
        var file = Path.GetFileName(path);
        if (file.EndsWith(Protected, StringComparison.OrdinalIgnoreCase)) return file[..^Protected.Length];
        return file.EndsWith(Conf, StringComparison.OrdinalIgnoreCase) ? file[..^Conf.Length] : file;
    }

    /// <summary>Ruta cifrada dentro de <paramref name="vaultDir"/> para el perfil importado desde <paramref name="source"/> (nombre saneado: sin rutas ni caracteres raros).</summary>
    public static string VaultFile(string vaultDir, string source) =>
        Path.Combine(vaultDir, TunnelCommands.SafeName(Name(source)) + Protected);
}
