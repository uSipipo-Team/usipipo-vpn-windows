using System.Net.NetworkInformation;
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

    [ObservableProperty]
    public partial string Traffic { get; set; } = "";

    private TrafficSample? last;

    public bool CanUse => tunnel is not null;

    /// <summary>Lee los contadores del adaptador del túnel (mismo nombre que el .conf). No requiere admin ni toca claves.</summary>
    public void Tick()
    {
        if (!IsConnected || ConfPath is null) { last = null; Traffic = ""; return; }

        var name = Path.GetFileNameWithoutExtension(ConfPath);
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == name);
        if (nic is null) return; // shortcut: el adaptador tarda en aparecer tras conectar; se reintenta en el siguiente tick

        var s = nic.GetIPStatistics();
        var now = new TrafficSample(s.BytesReceived, s.BytesSent, DateTimeOffset.UtcNow);
        var rate = last is { } p ? TrafficSample.RateBetween(p, now) : default;
        last = now;

        Traffic = $"↓ {TrafficSample.FormatBytes(now.RxBytes)} ({TrafficSample.FormatBytes(rate.RxPerSecond)}/s)   " +
                  $"↑ {TrafficSample.FormatBytes(now.TxBytes)} ({TrafficSample.FormatBytes(rate.TxPerSecond)}/s)";
    }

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
