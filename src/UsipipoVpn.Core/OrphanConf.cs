namespace UsipipoVpn.Core;

/// <summary>.conf temporales (con clave privada) que quedaron en la carpeta protegida sin un túnel activo que los use.</summary>
public static class OrphanConf
{
    public static IReadOnlyList<string> Find(IEnumerable<string> confPaths, IEnumerable<string> activeAdapters)
    {
        var active = new HashSet<string>(activeAdapters, StringComparer.OrdinalIgnoreCase);
        return confPaths
            .Where(p => p.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
            .Where(p => !active.Contains(Path.GetFileNameWithoutExtension(p)))
            .ToList();
    }
}
