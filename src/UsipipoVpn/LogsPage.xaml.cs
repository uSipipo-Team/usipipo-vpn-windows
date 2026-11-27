using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using UsipipoVpn.Core;
using Windows.ApplicationModel.DataTransfer;

namespace UsipipoVpn;

public sealed partial class LogsPage : Page
{
    public ObservableCollection<string> Lines { get; } = [];

    public LogsPage()
    {
        InitializeComponent();

        // Se suscribe solo mientras la página está visible (consumo mínimo).
        Loaded += (_, _) =>
        {
            Lines.Clear();
            foreach (var e in App.Log.Snapshot()) Lines.Add(e.ToString());
            App.Log.Added += OnAdded;
        };
        Unloaded += (_, _) => App.Log.Added -= OnAdded;
    }

    // Added se dispara en el hilo que registra: pasar al hilo de UI.
    private void OnAdded(LogEntry entry) => DispatcherQueue.TryEnqueue(() =>
    {
        Lines.Add(entry.ToString());
        while (Lines.Count > App.Log.Capacity) Lines.RemoveAt(0);
    });

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var data = new DataPackage();
        data.SetText(string.Join(Environment.NewLine, Lines));
        Clipboard.SetContent(data);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        App.Log.Clear();
        Lines.Clear();
    }
}
