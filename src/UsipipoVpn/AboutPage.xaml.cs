using System.Reflection;
using Microsoft.UI.Xaml.Controls;

namespace UsipipoVpn;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = v is null ? "" : $"Versión {v.Major}.{v.Minor}.{v.Build}";
    }
}
