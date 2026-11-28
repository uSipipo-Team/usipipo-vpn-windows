using System.Net;
using System.Net.Sockets;
using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

/// <summary>Prueba el resolvedor local de verdad: sockets UDP y TCP reales en el bucle local (puerto libre, sin admin ni red).</summary>
public class DnsProxyTests
{
    private static readonly DomainFilter Filter = new(["ads.example.com"], ["ok.ads.example.com"]);

    // Reenvio falso: contesta NXDOMAIN (rcode 3) con el id de la consulta, para distinguir lo reenviado de lo bloqueado.
    private static Task<byte[]?> FakeUpstream(byte[] query, CancellationToken _)
    {
        var r = query.ToArray();
        r[2] |= 0x80;
        r[3] = 0x83;
        return Task.FromResult<byte[]?>(r);
    }

    private static DnsProxy Start(Func<byte[], CancellationToken, Task<byte[]?>>? forward = null) =>
        DnsProxy.TryStart(Filter, new LogBuffer(10), forward ?? FakeUpstream, port: 0) ?? throw new InvalidOperationException("no se pudo abrir el puerto de prueba");

    private static async Task<byte[]> AskUdp(int port, byte[] query)
    {
        using var client = new UdpClient();
        await client.SendAsync(query, new IPEndPoint(IPAddress.Loopback, port));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        return (await client.ReceiveAsync(timeout.Token)).Buffer;
    }

    private static async Task<byte[]> AskTcp(int port, byte[] query)
    {
        using var client = new TcpClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
        var stream = client.GetStream();
        await stream.WriteAsync(new[] { (byte)(query.Length >> 8), (byte)query.Length }, timeout.Token);
        await stream.WriteAsync(query, timeout.Token);
        var prefix = new byte[2];
        await stream.ReadExactlyAsync(prefix, timeout.Token);
        var response = new byte[prefix[0] << 8 | prefix[1]];
        await stream.ReadExactlyAsync(response, timeout.Token);
        return response;
    }

    [Fact]
    public async Task A_blocked_name_gets_0_0_0_0_over_udp_and_is_counted()
    {
        using var proxy = Start();
        var r = await AskUdp(proxy.Port, DnsMessageTests.Query("sub.ads.example.com", 1, id: 0x4242));

        Assert.Equal([0x42, 0x42], r[..2]);
        Assert.Equal(1, r[7]);
        Assert.Equal([0, 0, 0, 0], r[^4..]);
        Assert.Equal(1, proxy.Blocked);
        Assert.Equal(1, proxy.Total);
    }

    [Fact]
    public async Task A_name_that_is_not_blocked_is_forwarded()
    {
        using var proxy = Start();
        var r = await AskUdp(proxy.Port, DnsMessageTests.Query("example.org", 1));

        Assert.Equal(3, r[3] & 0x0F); // lo que contesta el reenvio falso
        Assert.Equal(0, proxy.Blocked);
        Assert.Equal(1, proxy.Total);
    }

    [Fact]
    public async Task An_exception_in_the_list_is_forwarded_even_under_a_blocked_parent()
    {
        using var proxy = Start();
        var r = await AskUdp(proxy.Port, DnsMessageTests.Query("ok.ads.example.com", 1));

        Assert.Equal(3, r[3] & 0x0F);
        Assert.Equal(0, proxy.Blocked);
    }

    [Fact]
    public async Task Tcp_queries_are_answered_too()
    {
        using var proxy = Start();
        var blocked = await AskTcp(proxy.Port, DnsMessageTests.Query("ads.example.com", 1));
        var forwarded = await AskTcp(proxy.Port, DnsMessageTests.Query("example.org", 1));

        Assert.Equal([0, 0, 0, 0], blocked[^4..]);
        Assert.Equal(3, forwarded[3] & 0x0F);
    }

    [Fact]
    public async Task When_the_upstream_fails_the_client_gets_servfail()
    {
        using var proxy = Start((_, _) => Task.FromResult<byte[]?>(null));
        var r = await AskUdp(proxy.Port, DnsMessageTests.Query("example.org", 1));

        Assert.Equal(2, r[3] & 0x0F);
    }

    [Fact]
    public async Task A_big_upstream_answer_is_truncated_over_udp_but_whole_over_tcp()
    {
        using var proxy = Start((q, _) => Task.FromResult<byte[]?>([.. q, .. new byte[900]]));
        var udp = await AskUdp(proxy.Port, DnsMessageTests.Query("example.org", 1));
        var tcp = await AskTcp(proxy.Port, DnsMessageTests.Query("example.org", 1));

        Assert.True((udp[2] & 0x02) != 0);
        Assert.True(udp.Length <= 512);
        Assert.True(tcp.Length > 900);
    }

    [Fact]
    public void A_second_proxy_on_the_same_port_fails_without_throwing()
    {
        using var first = Start();
        var log = new LogBuffer(10);
        using var second = DnsProxy.TryStart(Filter, log, FakeUpstream, port: first.Port);

        Assert.Null(second);
        Assert.Contains(log.Snapshot(), e => e.Level == LogLevel.Error);
    }
}
