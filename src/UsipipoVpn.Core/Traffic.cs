using System.Globalization;

namespace UsipipoVpn.Core;

/// <summary>Velocidad en bytes por segundo.</summary>
public readonly record struct TrafficRate(long RxPerSecond, long TxPerSecond);

/// <summary>Contadores acumulados de un adaptador en un instante (sin claves ni datos sensibles).</summary>
public readonly record struct TrafficSample(long RxBytes, long TxBytes, DateTimeOffset At)
{
    /// <summary>Velocidad entre dos muestras; 0 si no pasó tiempo o los contadores se reiniciaron.</summary>
    public static TrafficRate RateBetween(TrafficSample previous, TrafficSample current)
    {
        var seconds = (current.At - previous.At).TotalSeconds;
        if (seconds <= 0) return default;

        return new TrafficRate(PerSecond(previous.RxBytes, current.RxBytes, seconds),
                               PerSecond(previous.TxBytes, current.TxBytes, seconds));
    }

    private static long PerSecond(long before, long after, double seconds)
        => after < before ? 0 : (long)((after - before) / seconds);

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }

        return unit == 0
            ? $"{bytes} B"
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.0} {units[unit]}");
    }

    /// <summary>hh:mm:ss; las horas no se reinician a las 24 y un valor negativo se muestra como 0.</summary>
    public static string FormatDuration(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        return string.Create(CultureInfo.InvariantCulture, $"{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
    }

    /// <summary>Fila de resumen de la sesión: duración y volumen total (bajada + subida).</summary>
    public static string FormatSession(TimeSpan elapsed, long rxBytes, long txBytes)
        => $"Duración {FormatDuration(elapsed)} · Total {FormatBytes(rxBytes + txBytes)}";
}
