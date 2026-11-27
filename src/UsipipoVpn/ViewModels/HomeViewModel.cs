using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsipipoVpn.Core;

namespace UsipipoVpn.ViewModels;

public partial class HomeViewModel(TunnelService? tunnel) : ObservableObject
{
    [ObservableProperty]
    public partial string Status { get; set; } = tunnel is null ? "WireGuard no está instalado" : "Desconectado";

    [ObservableProperty]
    public partial string? ConfPath { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial bool IsConnected { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public bool CanUse => tunnel is not null;

    public string ConfName => ConfPath is null ? "Sin configuración" : Path.GetFileName(ConfPath);

    public string ActionLabel => IsConnected ? "Desconectar" : "Conectar";

    partial void OnConfPathChanged(string? value) => OnPropertyChanged(nameof(ConfName));

    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (tunnel is null || IsBusy || ConfPath is null) return;

        IsBusy = true;
        try
        {
            var name = Path.GetFileNameWithoutExtension(ConfPath);
            if (IsConnected)
            {
                Status = "Desconectando…";
                await tunnel.DisconnectAsync(name);
                IsConnected = false;
                Status = "Desconectado";
            }
            else
            {
                Status = "Conectando…";
                await tunnel.ConnectAsync(ConfPath);
                IsConnected = true;
                Status = "Conectado";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            // El mensaje del Core nunca incluye salida de procesos ni claves.
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
