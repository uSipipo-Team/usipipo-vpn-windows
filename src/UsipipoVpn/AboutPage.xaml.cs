using System.Reflection;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel;

namespace UsipipoVpn;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = $"Versión {ReadVersion()}";
    }

    // Una sola fuente: la version del paquete (Package.appxmanifest). Sin paquete (p. ej. pruebas) cae al ensamblado.
    private static string ReadVersion()
    {
        try
        {
            var p = Package.Current.Id.Version;
            return $"{p.Major}.{p.Minor}.{p.Build}";
        }
        catch
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }
}