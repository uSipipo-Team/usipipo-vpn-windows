namespace UsipipoVpn.Services;

/// <summary>
/// Edición de la compilación. Completa = motor propio + servicio auxiliar (conecta sin UAC, pero el motor va sin firmar y
/// Smart App Control puede bloquearlo). Lite (<c>-p:Edition=Lite</c>) = usa el WireGuard oficial ya instalado; mismos
/// ajustes (rutas, bloqueador, perfiles), pero cada conectar/desconectar pide UAC.
/// </summary>
public static class Edition
{
    // No es const: con const el compilador marca como inaccesible la rama de la otra edición (CS0162, error con -warnaserror).
#if LITE
    public static bool IsLite { get; } = true;
#else
    public static bool IsLite { get; } = false;
#endif

    public static Core.TunnelBackend Backend => IsLite ? Core.TunnelBackend.OfficialWireGuard : Core.TunnelBackend.OwnEngine;
}
