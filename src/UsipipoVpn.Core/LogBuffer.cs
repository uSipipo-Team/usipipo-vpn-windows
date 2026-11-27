using System.Globalization;

namespace UsipipoVpn.Core;

public enum LogLevel { Info, Warning, Error }

public readonly record struct LogEntry(DateTimeOffset At, LogLevel Level, string Message)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{At:yyyy-MM-dd HH:mm:ss} [{Level.ToString().ToUpperInvariant()}] {Message}");
}

/// <summary>Registro de eventos en memoria (circular). Nunca debe recibir claves ni la salida de procesos de WireGuard.</summary>
/// <remarks>shortcut: no persiste a disco; al cerrar la app se pierde. Añadir archivo rotativo si hace falta analizar fallos tras un reinicio.</remarks>
public sealed class LogBuffer(int capacity, Func<DateTimeOffset>? clock = null)
{
    private readonly Queue<LogEntry> entries = new();
    private readonly Lock gate = new();
    private readonly Func<DateTimeOffset> now = clock ?? (() => DateTimeOffset.Now);

    /// <summary>Se dispara en el hilo que registra; la interfaz debe pasar al hilo de UI.</summary>
    public event Action<LogEntry>? Added;

    public int Capacity => capacity;

    public void Info(string message) => Add(LogLevel.Info, message);
    public void Warn(string message) => Add(LogLevel.Warning, message);
    public void Error(string message) => Add(LogLevel.Error, message);

    public IReadOnlyList<LogEntry> Snapshot()
    {
        lock (gate) return [.. entries];
    }

    public void Clear()
    {
        lock (gate) entries.Clear();
    }

    private void Add(LogLevel level, string message)
    {
        var entry = new LogEntry(now(), level, message);
        lock (gate)
        {
            entries.Enqueue(entry);
            while (entries.Count > capacity) entries.Dequeue();
        }
        Added?.Invoke(entry);
    }
}
