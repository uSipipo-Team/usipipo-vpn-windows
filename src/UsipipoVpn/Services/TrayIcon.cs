using System.Runtime.InteropServices;

namespace UsipipoVpn.Services;

/// <summary>
/// Icono en la bandeja del sistema (WinUI 3 no lo trae). Shell_NotifyIcon sobre el HWND de la ventana principal,
/// que se subclasea para recibir los clics. Todo ocurre en el hilo de la UI.
/// shortcut: menú solo con Abrir y Salir y tooltip de texto plano; ampliar si hace falta (p. ej. Conectar desde la bandeja).
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint WmTray = 0x8000 + 1; // WM_APP + 1
    private const uint WmLButtonUp = 0x0202, WmRButtonUp = 0x0205;
    private const uint NimAdd = 0, NimModify = 1, NimDelete = 2;
    private const uint NifMessage = 1, NifIcon = 2, NifTip = 4;
    private const uint MenuOpen = 1, MenuExit = 2;

    private readonly nint _hwnd;
    private readonly nint _iconOff, _iconOn;
    private readonly Action _onOpen, _onExit;
    private readonly SubclassProc _proc; // referencia viva: si el GC lo recoge, la ventana se cuelga
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private bool _connected;
    private string _tip = "uSipipo VPN";
    private bool _disposed;

    public TrayIcon(nint hwnd, string iconOffPath, string iconOnPath, Action onOpen, Action onExit)
    {
        _hwnd = hwnd; _onOpen = onOpen; _onExit = onExit;
        _iconOff = Load(iconOffPath);
        _iconOn = Load(iconOnPath);
        _proc = WndProc;
        SetWindowSubclass(hwnd, _proc, 1, 0);
        Notify(NimAdd);
    }

    /// <summary>Cambia el icono (punto verde si hay conexión) y el tooltip (máx. 127 caracteres).</summary>
    public void Update(bool connected, string tip)
    {
        if (_disposed) return;
        _connected = connected;
        _tip = tip.Length > 127 ? tip[..127] : tip;
        Notify(NimModify);
    }

    private static nint Load(string path)
    {
        var size = GetSystemMetrics(49); // SM_CXSMICON: tamaño correcto para la bandeja según el DPI
        return LoadImage(0, path, 1, size, size, 0x10); // IMAGE_ICON, LR_LOADFROMFILE
    }

    private void Notify(uint message)
    {
        var d = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(), hWnd = _hwnd, uID = 1,
            uFlags = NifMessage | NifIcon | NifTip, uCallbackMessage = WmTray,
            hIcon = _connected ? _iconOn : _iconOff, szTip = _tip,
        };
        Shell_NotifyIcon(message, ref d);
    }

    private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam, nint id, nint data)
    {
        if (msg == WmTray)
        {
            var mouse = (uint)(lParam & 0xFFFF);
            if (mouse == WmLButtonUp) _onOpen();
            else if (mouse == WmRButtonUp) ShowMenu();
            return 0;
        }
        if (msg == _taskbarCreated && _taskbarCreated != 0) Notify(NimAdd); // el Explorador se reinició: volver a poner el icono
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, MenuOpen, "Abrir uSipipo VPN");
        AppendMenu(menu, 0, MenuExit, "Salir");
        GetCursorPos(out var p);
        SetForegroundWindow(_hwnd); // sin esto el menú no se cierra al hacer clic fuera
        var cmd = TrackPopupMenu(menu, 0x0100 | 0x0002 | 0x0080, p.X, p.Y, 0, _hwnd, 0); // RETURNCMD | RIGHTBUTTON | NONOTIFY
        DestroyMenu(menu);
        if (cmd == MenuOpen) _onOpen();
        else if (cmd == MenuExit) _onExit();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var d = new NotifyIconData { cbSize = (uint)Marshal.SizeOf<NotifyIconData>(), hWnd = _hwnd, uID = 1 };
        Shell_NotifyIcon(NimDelete, ref d);
        RemoveWindowSubclass(_hwnd, _proc, 1);
        if (_iconOff != 0) DestroyIcon(_iconOff);
        if (_iconOn != 0) DestroyIcon(_iconOn);
    }

    private delegate nint SubclassProc(nint hWnd, uint msg, nint wParam, nint lParam, nint id, nint data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize; public nint hWnd; public uint uID, uFlags, uCallbackMessage; public nint hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags; public Guid guidItem; public nint hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);
    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint hWnd, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(nint hWnd, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint hWnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadImage(nint hInst, string name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenu(nint menu, uint flags, nuint id, string text);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hWnd, nint rect);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hWnd);
}
