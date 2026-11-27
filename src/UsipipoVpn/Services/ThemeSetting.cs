using Microsoft.UI.Xaml;
using Windows.Storage;

namespace UsipipoVpn.Services;

/// <summary>Tema de la app: 0 = Sistema, 1 = Claro, 2 = Oscuro. Se guarda en LocalSettings.</summary>
/// <remarks>shortcut: si LocalSettings no está disponible (app sin empaquetar) el tema no se recuerda entre sesiones.</remarks>
public static class ThemeSetting
{
    private const string Key = "theme";

    public static int Load()
    {
        try { return ApplicationData.Current.LocalSettings.Values[Key] is int i and >= 0 and <= 2 ? i : 0; }
        catch (InvalidOperationException) { return 0; }
    }

    public static void Save(int index)
    {
        try { ApplicationData.Current.LocalSettings.Values[Key] = index; }
        catch (InvalidOperationException) { /* sin identidad de paquete: no se persiste */ }
    }

    public static void Apply(int index)
    {
        if (App.Window.Content is FrameworkElement root)
            root.RequestedTheme = index switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
    }
}
