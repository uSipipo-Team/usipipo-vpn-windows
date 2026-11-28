using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using UsipipoVpn.ViewModels;
using Windows.System;

namespace UsipipoVpn;

public sealed partial class RoutesPage : Page
{
    // Un solo ViewModel para toda la sesión: Inicio lo lee al conectar.
    public RoutesViewModel ViewModel { get; } = App.Routes;

    public RoutesPage()
    {
        InitializeComponent();
    }

    public static string Heading(int count) => count == 0 ? "Destinos" : $"Destinos ({count})";

    public static Visibility EmptyVisible(int count) => count == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void Entry_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) ViewModel.AddCommand.Execute(null);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string entry) ViewModel.RemoveCommand.Execute(entry);
    }
}
