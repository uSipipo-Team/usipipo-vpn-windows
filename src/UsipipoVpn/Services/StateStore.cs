using UsipipoVpn.Core;
using Windows.Storage;

namespace UsipipoVpn.Services;

/// <summary>Guarda y lee <see cref="AppState"/> en state.json dentro de LocalFolder. Sin claves: solo rutas elegidas y la ruta del último .conf.</summary>
/// <remarks>shortcut: sin cifrar y sin copiar el .conf; si el usuario mueve o borra el .conf hay que elegirlo otra vez (F3-2 lo resolverá con DPAPI).
/// Sin identidad de paquete (app sin empaquetar) no se persiste nada.</remarks>
public static class StateStore
{
    private static string? FilePath()
    {
        try { return Path.Combine(ApplicationData.Current.LocalFolder.Path, "state.json"); }
        catch (InvalidOperationException) { return null; }
    }

    public static AppState Load()
    {
        try { return FilePath() is { } p && File.Exists(p) ? AppState.Parse(File.ReadAllText(p)) : AppState.Default; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return AppState.Default; }
    }

    public static void Save(AppState state)
    {
        try { if (FilePath() is { } p) File.WriteAllText(p, state.ToJson()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* se reintenta en el siguiente cambio */ }
    }
}
