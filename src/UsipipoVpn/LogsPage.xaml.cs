using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UsipipoVpn.Core;
using UsipipoVpn.ViewModels;
using Windows.ApplicationModel.DataTransfer;

namespace UsipipoVpn;

/// <summary>Fila de solo lectura para la lista (los registros del Core son `init`, que el generador de XAML no puede enlazar).</summary>
public sealed class LogRow(LogEntry e)
{
    public string Time { get; } = LogsPage.Time(e.At);
    public string Level { get; } = LogsPage.LevelText(e.Level);
    public string Message { get; } = e.Message;
    public override string ToString() => e.ToString();
}

public sealed partial class LogsPage : Page
{
    public ObservableCollection<LogRow> Lines { get; } = [];

    /// <summary>Estado de la conexión para la franja superior.</summary>
    public HomeViewModel Home { get; } = App.Home;

    public static string Time(DateTimeOffset at) => at.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string LevelText(LogLevel level) => level switch
    {
        LogLevel.Error => "ERROR",
        LogLevel.Warning => "AVISO",
        _ => "INFO",
    };

    public LogsPage()
    {
        InitializeComponent();

        // Se suscribe solo mientras la página está visible (consumo mínimo).
        Loaded += (_, _) =>
        {
            Lines.Clear();
            foreach (var e in App.Log.Snapshot()) Lines.Add(new LogRow(e));
            ScrollToEnd();
            App.Log.Added += OnAdded;
        };
        Unloaded += (_, _) => App.Log.Added -= OnAdded;
    }

    // Added se dispara en el hilo que registra: pasar al hilo de UI.
    private void OnAdded(LogEntry entry) => DispatcherQueue.TryEnqueue(() =>
    {
        Lines.Add(new LogRow(entry));
        while (Lines.Count > App.Log.Capacity) Lines.RemoveAt(0);
        ScrollToEnd();
    });

    // Lo más reciente abajo, como el registro de WireGuard.
    private void ScrollToEnd()
    {
        if (Lines.Count > 0) LogList.ScrollIntoView(Lines[^1]);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var data = new DataPackage();
        data.SetText(string.Join(Environment.NewLine, Lines.Select(l => l.ToString())));
        Clipboard.SetContent(data);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        App.Log.Clear();
        Lines.Clear();
    }
}
