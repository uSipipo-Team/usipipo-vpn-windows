using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class LogBufferTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Keeps_entries_in_order()
    {
        var log = new LogBuffer(10, () => T0);

        log.Info("uno");
        log.Error("dos");

        Assert.Collection(log.Snapshot(),
            e => { Assert.Equal("uno", e.Message); Assert.Equal(LogLevel.Info, e.Level); Assert.Equal(T0, e.At); },
            e => { Assert.Equal("dos", e.Message); Assert.Equal(LogLevel.Error, e.Level); });
    }

    [Fact]
    public void Drops_oldest_when_full()
    {
        var log = new LogBuffer(2, () => T0);

        log.Info("a");
        log.Info("b");
        log.Info("c");

        Assert.Equal(["b", "c"], log.Snapshot().Select(e => e.Message));
    }

    [Fact]
    public void Exposes_its_capacity()
    {
        Assert.Equal(7, new LogBuffer(7).Capacity);
    }

    [Fact]
    public void Clear_empties_the_buffer()
    {
        var log = new LogBuffer(2, () => T0);
        log.Info("a");

        log.Clear();

        Assert.Empty(log.Snapshot());
    }

    [Fact]
    public void Added_event_fires_with_the_entry()
    {
        var log = new LogBuffer(2, () => T0);
        LogEntry? seen = null;
        log.Added += e => seen = e;

        log.Warn("w");

        Assert.Equal("w", seen?.Message);
        Assert.Equal(LogLevel.Warning, seen?.Level);
    }

    [Fact]
    public void Format_is_one_line_per_entry()
    {
        var e = new LogEntry(T0, LogLevel.Error, "fallo");

        Assert.Equal("2026-11-27 12:00:00 [ERROR] fallo", e.ToString());
    }
}
