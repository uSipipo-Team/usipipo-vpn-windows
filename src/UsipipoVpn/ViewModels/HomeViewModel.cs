using System.Net.NetworkInformation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
using UsipipoVpn.Core;

namespace UsipipoVpn.ViewModels;

public partial class HomeViewModel(TunnelService tunnel, RoutesViewModel routes, LogBuffer log) : ObservableObject
{
    private string? tempConf;

    [ObservableProperty]
    public partial string Status { get; set; } = "Desconectado";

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
    private DateTimeOffset? connectedSince;

    [ObservableProperty]
    public partial string Session { get; set; } = "";

    // Gráfica de los últimos 60 s (bajada y subida con la misma escala). Tamaño fijo = el del lienzo de HomePage.
    public const double ChartWidth = 240, ChartHeight = 60;
    private const int HistorySeconds = 60;
    private readonly List<long> rxHistory = [], txHistory = [];

    [ObservableProperty]
    public partial PointCollection RxPoints { get; set; } = new();

    [ObservableProperty]
    public partial PointCollection TxPoints { get; set; } = new();

    private void ClearChart()
    {
        rxHistory.Clear();
        txHistory.Clear();
        RxPoints = new();
        TxPoints = new();
    }

    private void UpdateChart(TrafficRate rate)
    {
        rxHistory.Add(rate.RxPerSecond);
        txHistory.Add(rate.TxPerSecond);
        if (rxHistory.Count > HistorySeconds) { rxHistory.RemoveAt(0); txHistory.RemoveAt(0); }

        var max = Math.Max(rxHistory.Max(), txHistory.Max());
        RxPoints = ToCollection(Sparkline.Points(rxHistory, ChartWidth, ChartHeight, max));
        TxPoints = ToCollection(Sparkline.Points(txHistory, ChartWidth, ChartHeight, max));
    }

    private static PointCollection ToCollection((double X, double Y)[] points)
    {
        var collection = new PointCollection();
        foreach (var (x, y) in points) collection.Add(new Windows.Foundation.Point(x, y));
        return collection;
    }

    /// <summary>Nombre del túnel = nombre del .conf saneado (el motor crea el adaptador con ese nombre).</summary>
    private string TunnelName => TunnelCommands.SafeName(Path.GetFileNameWithoutExtension(ConfPath));

    /// <summary>Lee los contadores del adaptador del túnel. No requiere admin ni toca claves.</summary>
    public void Tick()
    {
        if (!IsConnected || ConfPath is null) { last = null; Traffic = ""; connectedSince = null; Session = ""; if (rxHistory.Count > 0) ClearChart(); return; }

        var name = TunnelName;
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == name);
        if (nic is null) return; // shortcut: el adaptador tarda en aparecer tras conectar; se reintenta en el siguiente tick

        var s = nic.GetIPStatistics();
        var now = new TrafficSample(s.BytesReceived, s.BytesSent, DateTimeOffset.UtcNow);
        var rate = last is { } p ? TrafficSample.RateBetween(p, now) : default;
        last = now;
        UpdateChart(rate);
        connectedSince ??= now.At; // shortcut: la duración cuenta desde el primer sondeo con el adaptador activo (si se reabre la app con el túnel ya activo, desde la reapertura)
        Session = TrafficSample.FormatSession(now.At - connectedSince.Value, now.RxBytes, now.TxBytes);

        Traffic = $"↓ {TrafficSample.FormatBytes(now.RxBytes)} ({TrafficSample.FormatBytes(rate.RxPerSecond)}/s)   " +
                  $"↑ {TrafficSample.FormatBytes(now.TxBytes)} ({TrafficSample.FormatBytes(rate.TxPerSecond)}/s)";
    }

    /// <summary>Al reabrir la app: si el túnel de la configuración recordada sigue activo, refleja "Conectado" y recupera su .conf temporal para borrarlo al desconectar.</summary>
    public void SyncWithAdapter()
    {
        if (ConfPath is null || IsConnected) return;

        var name = TunnelName;
        var up = NetworkInterface.GetAllNetworkInterfaces()
            .Any(n => n.Name == name && n.OperationalStatus == OperationalStatus.Up);
        if (!up) return;

        var temp = Path.Combine(Services.SecureRunDir.Dir, name + ".conf");
        if (File.Exists(temp)) tempConf = temp;
        IsConnected = true;
        Status = "Conectado";
        log.Info($"Túnel «{name}» ya activo al abrir la aplicación");
    }

    public string ConfName => ConfPath is null ? "Sin configuración" : Path.GetFileName(ConfPath);

    public string ActionLabel => IsConnected ? "Desconectar" : "Conectar";

    partial void OnConfPathChanged(string? value) => OnPropertyChanged(nameof(ConfName));

    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (IsBusy || ConfPath is null) return;

        IsBusy = true;
        try
        {
            var name = TunnelName;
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
                await EnsureEngineAsync();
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

    // El motor solo acepta un .conf de ProgramData\uSipipoVpn\run (carpeta protegida), así que SIEMPRE se genera un temporal
    // (nombre saneado = nombre del túnel; con el AllowedIPs calculado si hay rutas). Contiene la clave privada: se borra al desconectar.
    // shortcut: si la app se cierra conectada, el temporal queda en esa carpeta hasta la próxima desconexión.
    private async Task<string> PrepareConfAsync(string confPath)
    {
        var cfg = WgConfig.Parse(await File.ReadAllTextAsync(confPath));
        if (!routes.IsFullTunnel)
            cfg = cfg.WithAllowedIps(await routes.BuildAllowedIpsAsync(cfg.Peers.FirstOrDefault()?.Endpoint));

        tempConf = Path.Combine(Services.SecureRunDir.Ensure(), TunnelName + ".conf");
        await File.WriteAllTextAsync(tempConf, cfg.Serialize());
        return tempConf;
    }

    // Primera conexión en esta máquina: copia el motor (exe + 2 DLL) a Program Files con UAC.
    private async Task EnsureEngineAsync()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (EngineLocator.Find(programFiles, File.Exists) is not null) return;

        Status = "Instalando el motor del túnel…";
        log.Info("Instalando el motor del túnel (permiso de administrador)");
        await tunnel.InstallEngineAsync(Path.Combine(AppContext.BaseDirectory, "engine"), EngineLocator.InstallDir(programFiles), EmbeddedEngineHashes());
        log.Info("Motor del túnel instalado");
    }

    // Los hashes esperados van dentro del ensamblado (ver csproj), no en la carpeta del motor, que puede ser escribible.
    private static Dictionary<string, string> EmbeddedEngineHashes()
    {
        using var stream = typeof(HomeViewModel).Assembly.GetManifestResourceStream("engine.sha256")
            ?? throw new InvalidOperationException("Esta compilación no incluye los hashes del motor (genera el motor con scripts\\fetch-engine.ps1 y recompila).");
        using var reader = new StreamReader(stream);
        return EngineInstall.ParseSums(reader.ReadToEnd());
    }

    private void DeleteTempConf()
    {
        if (tempConf is null) return;
        try { File.Delete(tempConf); } catch (IOException) { /* se reintenta en la siguiente desconexión */ }
        tempConf = null;
    }
}
