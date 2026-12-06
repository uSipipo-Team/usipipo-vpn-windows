using System.Collections.ObjectModel;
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
    [NotifyPropertyChangedFor(nameof(ActionLabel), nameof(CanSwitch))]
    public partial bool IsConnected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSwitch))]
    public partial bool IsBusy { get; set; }

    /// <summary>Perfiles .conf conocidos (rutas; el archivo no se copia ni se borra al quitarlo de la lista).</summary>
    public ObservableCollection<ProfileItem> Profiles { get; } = [];

    /// <summary>Cifra un .conf importado y devuelve la ruta del perfil guardado. La app lo asigna (DPAPI); por defecto no hace nada.</summary>
    public Func<string, string> ImportConf { get; set; } = p => p;

    /// <summary>Lee el texto de un perfil (descifra si hace falta). La app lo asigna.</summary>
    public Func<string, string> ReadConf { get; set; } = File.ReadAllText;

    /// <summary>Cambiar o quitar perfil solo con el túnel parado: el .conf temporal en uso es el del perfil activo.</summary>
    public bool CanSwitch => !IsConnected && !IsBusy;

    public ProfileItem? SelectedProfile
    {
        get => Profiles.FirstOrDefault(p => string.Equals(p.Path, ConfPath, StringComparison.OrdinalIgnoreCase));
        set { if (value is not null && CanSwitch) ConfPath = value.Path; }
    }

    /// <summary>Añade un .conf a la lista. Con el túnel parado además lo activa; conectado solo se guarda (no toca el túnel en uso).</summary>
    public void AddProfile(string path)
    {
        if (!ProfilePath.IsProfile(path)) return;
        if (!ProfilePath.IsProtected(path))
        {
            try { path = ImportConf(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException)
            {
                Status = "No se pudo importar la configuración";
                log.Error("No se pudo importar la configuración: " + ex.GetType().Name);
                return;
            }
        }
        if (CanSwitch) ConfPath = path;
        else if (!Profiles.Any(p => string.Equals(p.Path, path, StringComparison.OrdinalIgnoreCase)))
            Profiles.Add(new ProfileItem(path));
    }

    [RelayCommand]
    private void RemoveProfile()
    {
        if (!CanSwitch || SelectedProfile is not { } current) return;
        var i = Profiles.IndexOf(current);
        Profiles.Remove(current);
        ConfPath = Profiles.Count == 0 ? null : Profiles[Math.Min(i, Profiles.Count - 1)].Path;
        OnPropertyChanged(nameof(SelectedProfile));
    }

    [ObservableProperty]
    public partial string Traffic { get; set; } = "";

    private TrafficSample? last;
    private DateTimeOffset? connectedSince;

    // Velocidad media de la sesión (desde la primera muestra) y pico; "Media" = RateBetween(primera, actual).
    private TrafficSample? first;
    private long peakDown, peakUp;
    private DateTimeOffset lastSnapshot;
    private static readonly TimeSpan SnapshotEvery = TimeSpan.FromMinutes(1);

    /// <summary>"Media ↓ … ↑ … · Pico ↓ … ↑ …" (vacío sin túnel).</summary>
    [ObservableProperty]
    public partial string SpeedSummary { get; set; } = "";

    /// <summary>Resumen de rutas y bloqueo para la página de Registros.</summary>
    public string RoutesSummary =>
        $"{(routes.IsFullTunnel ? "Todo el tráfico" : $"Personalizadas ({routes.Entries.Count})")} · {(BlockAds ? "Bloqueo activo" : "Sin bloqueo")}";

    partial void OnBlockAdsChanged(bool value) => OnPropertyChanged(nameof(RoutesSummary));

    // Tarjetas de Inicio: duración de la sesión, totales y velocidad actual ("—" si no hay túnel).
    private const string None = "—";

    [ObservableProperty]
    public partial string Elapsed { get; set; } = None;

    [ObservableProperty]
    public partial string Total { get; set; } = None;

    [ObservableProperty]
    public partial string TotalDown { get; set; } = None;

    [ObservableProperty]
    public partial string TotalUp { get; set; } = None;

    [ObservableProperty]
    public partial string RateDown { get; set; } = "";

    [ObservableProperty]
    public partial string RateUp { get; set; } = "";

    /// <summary>Endpoint del primer peer de la configuración (el servidor al que se conecta).</summary>
    [ObservableProperty]
    public partial string Server { get; set; } = None;

    /// <summary>País y coordenadas del servidor (nulo mientras no hay túnel o si no se pudo ubicar); el mapa ilumina esa región.</summary>
    [ObservableProperty]
    public partial GeoPoint? Geo { get; set; }

    /// <summary>Bloqueo de anuncios y rastreadores por DNS; se aplica al conectar.</summary>
    [ObservableProperty]
    public partial bool BlockAds { get; set; }

    /// <summary>Construye el filtro con las listas elegidas en Ajustes (<c>refresh</c> false = solo caché); App lo enlaza.</summary>
    public Func<bool, Task<DomainFilter>> BuildFilter { get; set; } = _ => Task.FromResult(new DomainFilter([], []));

    private DnsProxy? proxy;

    /// <summary>"N bloqueadas de M consultas" mientras el filtro DNS está activo.</summary>
    [ObservableProperty]
    public partial string BlockStats { get; set; } = "";

    // Arranca el filtro DNS local. Nulo = no se pudo (el motivo queda en Registros y en Status por quien llama).
    private async Task<bool> StartProxyAsync(bool refresh)
    {
        proxy?.Dispose();
        proxy = null;
        var filter = await BuildFilter(refresh);
        if (filter.Count == 0)
        {
            log.Error("El bloqueo de anuncios no tiene ninguna lista disponible");
            return false;
        }
        proxy = DnsProxy.TryStart(filter, log);
        if (proxy is null) return false;
        log.Info($"Filtro DNS activo con {filter.Count:N0} dominios bloqueados");
        return true;
    }

    private void StopProxy()
    {
        if (proxy is null) return;
        log.Info($"Filtro DNS detenido: {proxy.Blocked:N0} bloqueadas de {proxy.Total:N0} consultas");
        proxy.Dispose();
        proxy = null;
        BlockStats = "";
    }

    partial void OnGeoChanged(GeoPoint? value) => OnPropertyChanged(nameof(Location));

    public string Location => Geo?.Country ?? "";

    private async Task LocateServerAsync()
    {
        var geo = await Services.GeoClient.LocateAsync(Server == None ? null : Server);
        if (!IsConnected) return; // se desconectó mientras se consultaba
        Geo = geo;
        if (geo is null) log.Info("No se pudo ubicar el servidor; el mapa no resalta ninguna región");
        else log.Info($"Servidor ubicado en {geo.Country}");
    }

    private void ResetStats()
    {
        (Elapsed, Total, TotalDown, TotalUp, RateDown, RateUp) = (None, None, None, None, "", "");
        (first, peakDown, peakUp, SpeedSummary) = (null, 0, 0, "");
    }

    // Gráfica de los últimos 60 s (bajada y subida con la misma escala). Tamaño fijo = el del lienzo de HomePage.
    public const double ChartWidth = 300, ChartHeight = 64;
    private const int HistorySeconds = 60;
    private readonly List<long> rxHistory = [], txHistory = [];

    [ObservableProperty]
    public partial (double X, double Y)[] RxPoints { get; set; } = [];

    [ObservableProperty]
    public partial (double X, double Y)[] TxPoints { get; set; } = [];

    /// <summary>Polígonos cerrados (línea + base) para el estilo "área" de la gráfica.</summary>
    [ObservableProperty]
    public partial (double X, double Y)[] RxArea { get; set; } = [];

    [ObservableProperty]
    public partial (double X, double Y)[] TxArea { get; set; } = [];

    private void ClearChart()
    {
        rxHistory.Clear();
        txHistory.Clear();
        RxPoints = [];
        TxPoints = [];
        RxArea = [];
        TxArea = [];
    }

    private void UpdateChart(TrafficRate rate)
    {
        rxHistory.Add(rate.RxPerSecond);
        txHistory.Add(rate.TxPerSecond);
        if (rxHistory.Count > HistorySeconds) { rxHistory.RemoveAt(0); txHistory.RemoveAt(0); }

        var max = Math.Max(rxHistory.Max(), txHistory.Max());
        var rx = Sparkline.Points(rxHistory, ChartWidth, ChartHeight, max);
        var tx = Sparkline.Points(txHistory, ChartWidth, ChartHeight, max);
        RxPoints = rx;
        TxPoints = tx;
        RxArea = Sparkline.Area(rx, ChartHeight);
        TxArea = Sparkline.Area(tx, ChartHeight);
    }

    /// <summary>Nombre del túnel = nombre del .conf saneado (el motor crea el adaptador con ese nombre).</summary>
    private string TunnelName => TunnelCommands.SafeName(ProfilePath.Name(ConfPath ?? ""));

    /// <summary>Lee los contadores del adaptador del túnel. No requiere admin ni toca claves.</summary>
    public void Tick()
    {
        if (!IsConnected || ConfPath is null) { last = null; Traffic = ""; connectedSince = null; ResetStats(); if (rxHistory.Count > 0) ClearChart(); return; }

        var name = TunnelName;
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == name);
        if (nic is null) return; // shortcut: el adaptador tarda en aparecer tras conectar; se reintenta en el siguiente tick

        var s = nic.GetIPStatistics();
        var now = new TrafficSample(s.BytesReceived, s.BytesSent, DateTimeOffset.UtcNow);
        var rate = last is { } p ? TrafficSample.RateBetween(p, now) : default;
        last = now;
        UpdateChart(rate);
        if (proxy is not null) BlockStats = $"{proxy.Blocked:N0} bloqueadas de {proxy.Total:N0} consultas";
        connectedSince ??= now.At; // shortcut: la duración cuenta desde el primer sondeo con el adaptador activo (si se reabre la app con el túnel ya activo, desde la reapertura)
        Elapsed = TrafficSample.FormatDuration(now.At - connectedSince.Value);
        Total = TrafficSample.FormatBytes(now.RxBytes + now.TxBytes);
        TotalDown = TrafficSample.FormatBytes(now.RxBytes);
        TotalUp = TrafficSample.FormatBytes(now.TxBytes);
        RateDown = $"{TrafficSample.FormatBytes(rate.RxPerSecond)}/s";
        RateUp = $"{TrafficSample.FormatBytes(rate.TxPerSecond)}/s";

        if (first is null) lastSnapshot = now.At;
        first ??= now;
        var avg = TrafficSample.RateBetween(first.Value, now);
        peakDown = Math.Max(peakDown, rate.RxPerSecond);
        peakUp = Math.Max(peakUp, rate.TxPerSecond);
        string F(long b) => TrafficSample.FormatBytes(b);
        SpeedSummary = $"Media ↓ {F(avg.RxPerSecond)}/s ↑ {F(avg.TxPerSecond)}/s · Pico ↓ {F(peakDown)}/s ↑ {F(peakUp)}/s";

        // Una línea por minuto en Registros: sin ella, la página solo mostraría eventos de conectar y desconectar.
        if (now.At - lastSnapshot >= SnapshotEvery)
        {
            lastSnapshot = now.At;
            log.Info($"Tráfico a los {Elapsed}: ↓ {TotalDown} ↑ {TotalUp} · {SpeedSummary}");
        }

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
        // El filtro DNS murió con la sesión anterior pero el túnel sigue apuntando a él: sin reiniciarlo no habría resolución de nombres. Solo caché: sin DNS aún no hay red.
        if (BlockAds) _ = RestoreProxyAsync();
        _ = LocateServerAsync();
    }

    private async Task RestoreProxyAsync()
    {
        if (!await StartProxyAsync(refresh: false))
            log.Warn("El filtro DNS no pudo reiniciarse: el túnel no resolverá nombres hasta que lo desconectes y vuelvas a conectar");
    }

    public string ConfName => ConfPath is null ? "Sin configuración" : ProfilePath.Name(ConfPath);

    public string ActionLabel => IsConnected ? "Desconectar" : "Conectar";

    partial void OnConfPathChanged(string? value)
    {
        if (value is not null && !Profiles.Any(p => string.Equals(p.Path, value, StringComparison.OrdinalIgnoreCase)))
            Profiles.Add(new ProfileItem(value));
        OnPropertyChanged(nameof(SelectedProfile));
        OnPropertyChanged(nameof(ConfName));
        Server = ReadServer(value);
    }

    // Solo el host del endpoint, sin puerto (no es secreto), para la tarjeta del servidor; si el .conf no se puede leer queda "—" y el error real sale al conectar.
    private string ReadServer(string? path)
    {
        if (path is null) return None;
        try { return WgConfig.Parse(ReadConf(path)).Peers.FirstOrDefault()?.Endpoint is { } ep ? ServerInfo.Host(ep) ?? None : None; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or InvalidOperationException) { return None; }
    }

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
                StopProxy();
                IsConnected = false;
                Geo = null;
                Status = "Desconectado";
                log.Info("Desconectado");
            }
            else
            {
                await EnsureEngineAsync();
                if (BlockAds)
                {
                    Status = "Preparando el bloqueo de anuncios…";
                    // Sin filtro no se conecta: el túnel llevaría como DNS un resolvedor que no existe y se quedaría sin resolución de nombres.
                    if (!await StartProxyAsync(refresh: true))
                    {
                        Status = "No se pudo iniciar el bloqueo de anuncios (revisa Registros). Desactívalo o elige una lista en Ajustes.";
                        return;
                    }
                }
                Status = "Conectando…";
                log.Info($"Conectando «{name}» ({(routes.IsFullTunnel ? "todo el tráfico" : "con rutas personalizadas")}{(BlockAds ? ", bloqueo de anuncios" : "")})");
                await tunnel.ConnectAsync(await PrepareConfAsync(ConfPath));
                IsConnected = true;
                Status = "Conectado";
                log.Info($"Conectado a {Server}{(BlockAds ? " · DNS con filtro local" : "")}");
                _ = LocateServerAsync();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
        {
            // El mensaje del Core nunca incluye salida de procesos ni claves.
            if (!IsConnected) { DeleteTempConf(); StopProxy(); }
            Status = ex.Message;
            log.Error(ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!IsConnected) { DeleteTempConf(); StopProxy(); }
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
        var cfg = WgConfig.Parse(ReadConf(confPath));
        if (!routes.IsFullTunnel)
        {
            var skipped = new System.Collections.Concurrent.ConcurrentQueue<string>();
            cfg = cfg.WithAllowedIps(await routes.BuildAllowedIpsAsync(cfg.Peers.FirstOrDefault()?.Endpoint, skipped.Enqueue));
            foreach (var name in skipped) log.Warn($"Ruta omitida (no se pudo resolver): {name}");
        }

        if (BlockAds) cfg = cfg.WithDns(Core.AdBlock.ProxyDns);

        tempConf = Path.Combine(Services.SecureRunDir.Ensure(), TunnelName + ".conf");
        await File.WriteAllTextAsync(tempConf, cfg.Serialize());
        return tempConf;
    }

    // Primera conexión en esta máquina: copia el motor (exe + 2 DLL) a Program Files con UAC.
    private async Task EnsureEngineAsync()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (tunnel.Backend == TunnelBackend.OfficialWireGuard)
        {
            // Edición lite: no hay motor que copiar; solo hace falta el WireGuard oficial (se comprueba antes de arrancar el filtro DNS).
            if (OfficialWireGuard.Find(programFiles, File.Exists) is null)
                throw new InvalidOperationException("WireGuard no está instalado. Instálalo desde wireguard.com/install y vuelve a conectar.");
            return;
        }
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

/// <summary>Perfil (.conf o .conf.dpapi) para la lista desplegable: se muestra por nombre.</summary>
public sealed record ProfileItem(string Path)
{
    public override string ToString() => ProfilePath.Name(Path);
}
