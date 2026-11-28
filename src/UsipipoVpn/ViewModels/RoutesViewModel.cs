using System.Collections.ObjectModel;
using System.Net;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsipipoVpn.Core;

namespace UsipipoVpn.ViewModels;

/// <summary>Lista de destinos del split tunneling y modo (todo menos estos / solo estos).</summary>
public partial class RoutesViewModel : ObservableObject
{
    public ObservableCollection<string> Entries { get; } = [];

    public RoutesViewModel() => Entries.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Summary));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial int ModeIndex { get; set; }

    /// <summary>Resumen de una línea para la tarjeta de Inicio.</summary>
    public string Summary => IsFullTunnel ? "Todo el tráfico por la VPN"
        : Mode == RouteMode.Only ? $"Solo {Entries.Count} destino(s) por la VPN" : $"Todo menos {Entries.Count} destino(s)";

    [ObservableProperty]
    public partial string NewEntry { get; set; } = "";

    [ObservableProperty]
    public partial string Error { get; set; } = "";

    public RouteMode Mode => ModeIndex == 1 ? RouteMode.Only : RouteMode.AllExcept;

    /// <summary>true si conectar debe usar el .conf tal cual (VPN para todo, sin excepciones).</summary>
    public bool IsFullTunnel => Mode == RouteMode.AllExcept && Entries.Count == 0;

    [RelayCommand]
    private void Add()
    {
        var entry = NewEntry.Trim();
        if (entry.Length == 0) return;

        if (!IsValid(entry))
        {
            Error = "Escribe un dominio, una IP o un bloque CIDR (por ejemplo 10.0.0.0/8).";
            return;
        }

        if (!Entries.Contains(entry, StringComparer.OrdinalIgnoreCase)) Entries.Add(entry);
        NewEntry = "";
        Error = "";
    }

    [RelayCommand]
    private void Remove(string entry) => Entries.Remove(entry);

    /// <summary>Carga lo guardado en la sesión anterior; descarta destinos que ya no sean válidos.</summary>
    public void Restore(int modeIndex, IEnumerable<string> entries)
    {
        ModeIndex = modeIndex;
        foreach (var entry in entries.Where(IsValid)) Entries.Add(entry);
    }

    /// <summary>Calcula el AllowedIPs; resuelve los dominios fuera del hilo de la interfaz.</summary>
    public Task<string> BuildAllowedIpsAsync(string? endpoint, Action<string>? skipped = null)
    {
        var mode = Mode;
        var snapshot = Entries.ToList();
        return Task.Run(() => RoutePlan.AllowedIps(mode, snapshot, endpoint, Resolve, skipped));
    }

    private static bool IsValid(string entry)
    {
        try { Cidr.Parse(entry); return true; }
        catch (FormatException) { return Uri.CheckHostName(entry) == UriHostNameType.Dns; }
    }

    // shortcut: solo IPv4 y una resolución puntual al conectar (ver RoutePlan).
    private static IEnumerable<string> Resolve(string host)
    {
        try
        {
            return Dns.GetHostAddresses(host)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.ToString())
                .ToList();
        }
        catch (SocketException) { return []; }
    }
}
