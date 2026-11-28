namespace UsipipoVpn.Core;

/// <summary>Causa legible de los códigos de salida del motor (src/engine-host/main.c) y de la copia elevada. Nunca incluye datos del túnel.</summary>
public static class EngineExitCodes
{
    public static string? Describe(int code) => code switch
    {
        10 => "no se pudo resolver la carpeta protegida de ejecución",
        11 => "la configuración no está en la carpeta protegida o no es un .conf",
        12 => "nombre de túnel no válido",
        13 => "no se pudo localizar el ejecutable del motor",
        20 => "no se pudo abrir el administrador de servicios de Windows",
        21 => "ya existe un servicio con ese túnel (¿sigue activo?)",
        22 => "no se pudo crear o eliminar el servicio del túnel",
        23 => "el servicio se creó pero no se pudo arrancar",
        24 => "no se pudo eliminar el servicio del túnel",
        1223 => "se canceló la solicitud de permisos (UAC)",
        _ => null,
    };
}
