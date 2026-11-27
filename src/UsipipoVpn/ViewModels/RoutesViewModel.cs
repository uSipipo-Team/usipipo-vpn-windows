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

    [ObservableProperty]
    public partial int ModeIndex { get; set; }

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
    public Task<string> BuildAllowedIpsAsync(string? endpoint)
    {
        var mode = Mode;
        var snapshot = Entries.ToList();
        return Task.Run(() => RoutePlan.AllowedIps(mode, snapshot, endpoint, Resolve));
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
