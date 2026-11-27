using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using UsipipoVpn.ViewModels;

namespace UsipipoVpn;

public sealed partial class HomePage : Page
{
    // Un solo ViewModel para toda la sesión: navegar a otra sección no debe perder el estado de la conexión.
    public HomeViewModel ViewModel { get; } = App.Home;

    public HomePage()
    {
        InitializeComponent();
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsConnected || ViewModel.IsBusy) return;

        var picker = new FileOpenPicker(App.Window.AppWindow.Id) { FileTypeFilter = { ".conf" } };
        var result = await picker.PickSingleFileAsync();
        if (result is not null) ViewModel.ConfPath = result.Path;
    }
}
