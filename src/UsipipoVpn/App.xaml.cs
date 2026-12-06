using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace UsipipoVpn;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// The main application window. Use <c>App.Window</c> from any class that needs
    /// the window reference (for dialogs, pickers, interop, etc.).
    /// </summary>
    public static Window Window { get; private set; } = null!;

    /// <summary>
    /// The UI thread dispatcher. Use <c>App.DispatcherQueue</c> to marshal calls
    /// to the UI thread. Fully qualified to avoid CS0104 ambiguity with
    /// <see cref="Windows.System.DispatcherQueue"/>.
    /// </summary>
    public static Microsoft.UI.Dispatching.DispatcherQueue DispatcherQueue { get; private set; } = null!;

    /// <summary>
    /// The native window handle (HWND). Use for file pickers,
    /// <c>DataTransferManager</c>, and any WinRT interop that requires
    /// <c>InitializeWithWindow</c>.
    /// </summary>
    public static nint WindowHandle =>
        WinRT.Interop.WindowNative.GetWindowHandle(Window);

    /// <summary>
    /// Initializes the singleton application object.
    /// </summary>
    public App()
    {
        InitializeComponent();

        // Los cierres inesperados de XAML (0xC000027B) no dejan rastro en el visor de eventos: se guarda el motivo en crash.log (solo tipo, mensaje y pila; sin claves).
        UnhandledException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "crash.log"), $"{DateTime.Now:s} {e.Exception}\n{e.Message}\n\n"); }
            catch { /* no hay nada más que hacer si ni el registro se puede escribir */ }
        };

        Routes = new ViewModels.RoutesViewModel();
        Home = new ViewModels.HomeViewModel(new Core.TunnelService(new Services.ProcessRunner(), Services.Edition.Backend), Routes, Log);

        // Se restaura la sesión anterior ANTES de suscribir el guardado, para no reescribir el archivo al cargar.
        var saved = Services.StateStore.Load();
        Routes.Restore(saved.ModeIndex, saved.Entries);
        // Perfiles cifrados con DPAPI. Los .conf en claro guardados por versiones anteriores se importan (cifran) al arrancar; el original no se toca.
        var vault = Services.ProfileVault.Create();
        if (vault is not null) { Home.ImportConf = vault.Import; Home.ReadConf = vault.Read; }
        var migrated = false;
        string Migrate(string path)
        {
            if (vault is null || Core.ProfilePath.IsProtected(path)) return path;
            try { var v = vault.Import(path); migrated = true; Log.Info("Perfil cifrado: " + Core.ProfilePath.Name(v)); return v; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException) { return path; }
        }
        foreach (var p in saved.Profiles ?? [])
        {
            if (!File.Exists(p)) continue;
            var m = Migrate(p);
            if (!Home.Profiles.Any(i => string.Equals(i.Path, m, StringComparison.OrdinalIgnoreCase))) Home.Profiles.Add(new ViewModels.ProfileItem(m));
        }
        if (saved.ConfPath is { } conf && Core.ProfilePath.IsProfile(conf) && File.Exists(conf)) Home.ConfPath = Migrate(conf);
        Home.BlockAds = saved.AdBlock;
        Look.Load(saved);
        Home.BuildFilter = refresh => Services.BlocklistStore.BuildAsync(Look.AdBlockSources, Look.AdBlockRules, Log, refresh);

        void Save() => Services.StateStore.Save(new Core.AppState(Routes.ModeIndex, [.. Routes.Entries], Home.ConfPath, Home.BlockAds,
            Look.PaletteId, Look.ChartStyle, Look.Cards, [.. Home.Profiles.Select(p => p.Path)], [.. Look.AdBlockSources], Look.AdBlockRules, Look.AutoConnect));
        Routes.Entries.CollectionChanged += (_, _) => Save();
        Home.Profiles.CollectionChanged += (_, _) => Save();
        Routes.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Routes.ModeIndex)) Save(); };
        Home.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(Home.ConfPath) or nameof(Home.BlockAds)) Save(); };
        Look.PropertyChanged += (_, _) => Save();
        if (migrated) Save();

        Services.SecureRunDir.CleanOrphans();
        Home.SyncWithAdapter();

        Log.Info("Aplicación iniciada");
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (Services.Edition.IsLite)
        {
            if (Core.OfficialWireGuard.Find(programFiles, File.Exists) is null)
                Log.Warn("No se encontró WireGuard: instálalo desde https://www.wireguard.com/install/ para poder conectar");
            else
                Log.Info("Edición lite: se usa el WireGuard oficial; conectar y desconectar piden permiso de administrador");
        }
        else if (Core.EngineLocator.Find(programFiles, File.Exists) is null)
            Log.Info("El motor del túnel se instalará al conectar por primera vez (pide permiso de administrador)");
        else if (!Services.ProcessRunner.HelperAvailable())
            Log.Info("Servicio auxiliar no disponible: conectar y desconectar pedirá permiso de administrador (Setup.exe lo instala)");
    }

    /// <summary>Registro de eventos en memoria, compartido por toda la sesión (página Registros).</summary>
    public static Core.LogBuffer Log { get; } = new(500);

    /// <summary>Paleta, estilo de gráfica y datos visibles en Inicio (se editan en Ajustes y se guardan en state.json).</summary>
    public static Services.AppearanceSettings Look { get; } = new();

    /// <summary>ViewModel de Inicio, único para toda la sesión.</summary>
    public static ViewModels.HomeViewModel Home { get; private set; } = null!;

    /// <summary>ViewModel de Rutas, único para toda la sesión (Inicio lo lee al conectar).</summary>
    public static ViewModels.RoutesViewModel Routes { get; private set; } = null!;

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        // La paleta se aplica aquí y no en el constructor: Application.Resources lanza E_UNEXPECTED (0x8000FFFF) mientras el App se construye.
        Services.PaletteSetting.Ready = true;
        Services.PaletteSetting.Apply(Look.PaletteId);
        Window = new MainWindow();
        DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        Services.ThemeSetting.Apply(Services.ThemeSetting.Load());
        // Lanzada por la tarea de inicio de Windows: se queda en la bandeja, sin abrir la ventana.
        var atLogin = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs().Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.StartupTask;
        if (!atLogin) Window.Activate();

        // Conectar solo (si el túnel no estaba ya activo). Pide el permiso de administrador igual que al pulsar Conectar.
        if (Look.AutoConnect && Home.ConfPath is not null && !Home.IsConnected)
        {
            Log.Info("Conexión automática al iniciar");
            _ = Home.ToggleCommand.ExecuteAsync(null);
        }
    }
}
