using System.Net.NetworkInformation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsipipoVpn.Core;

namespace UsipipoVpn.ViewModels;

public partial class HomeViewModel(TunnelService? tunnel, RoutesViewModel routes, LogBuffer log) : ObservableObject
{
    private string? tempConf;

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
                log.Info($"Desconectando «{name}»");
                await tunnel.DisconnectAsync(name);
                DeleteTempConf();
                IsConnected = false;
                Status = "Desconectado";
                log.Info("Desconectado");
            }
            else
            {
                Status = "Conectando…";
                log.Info($"Conectando «{name}» ({(routes.IsFullTunnel ? "todo el tráfico" : "con rutas personalizadas")})");
                await tunnel.ConnectAsync(await PrepareConfAsync(ConfPath));
                IsConnected = true;
                Status = "Conectado";
                log.Info("Conectado");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
        {
            // El mensaje del Core nunca incluye salida de procesos ni claves.
            if (!IsConnected) DeleteTempConf();
            Status = ex.Message;
            log.Error(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!IsConnected) DeleteTempConf();
            Status = "No se pudo leer o escribir la configuración.";
            log.Error(Status);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Sin excepciones de ruta, se usa el .conf original. Si no, se genera uno temporal con el AllowedIPs calculado
    // (mismo nombre de archivo = mismo nombre de túnel). Contiene la clave privada: carpeta protegida y borrado al desconectar.
    // shortcut: si la app se cierra conectada, el temporal queda en ProgramData\uSipipoVpn\run hasta la próxima desconexión.
    private async Task<string> PrepareConfAsync(string confPath)
    {
        if (routes.IsFullTunnel) return confPath;

        var cfg = WgConfig.Parse(await File.ReadAllTextAsync(confPath));
        var allowed = await routes.BuildAllowedIpsAsync(cfg.Peers.FirstOrDefault()?.Endpoint);

        tempConf = Path.Combine(Services.SecureRunDir.Ensure(), Path.GetFileName(confPath));
        await File.WriteAllTextAsync(tempConf, cfg.WithAllowedIps(allowed).Serialize());
        return tempConf;
    }

    private void DeleteTempConf()
    {
        if (tempConf is null) return;
        try { File.Delete(tempConf); } catch (IOException) { /* se reintenta en la siguiente desconexión */ }
        tempConf = null;
    }
}
