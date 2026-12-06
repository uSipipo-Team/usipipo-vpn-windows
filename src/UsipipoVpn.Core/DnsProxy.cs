using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

namespace UsipipoVpn.Core;

/// <summary>
/// Resolvedor DNS local (127.0.0.1:53, UDP y TCP) que aplica el filtro de bloqueo: lo bloqueado recibe 0.0.0.0 y el resto se reenvía por
/// DNS sobre HTTPS (puerto 443, por IP) a <see cref="AdBlock.Upstreams"/>. Se usa como DNS del túnel mientras el bloqueo está activo.
/// </summary>
/// <remarks>
/// El cortafuegos de WireGuard permite el bucle local y limita el puerto 53 a los DNS del .conf, por eso el reenvío va por DoH y no por el puerto 53.
/// Los nombres consultados no se registran ni se guardan: solo se cuentan.
/// </remarks>
public sealed class DnsProxy : IDisposable
{
    private static readonly HttpClient Doh = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    { Timeout = TimeSpan.FromSeconds(5) };

    private readonly DomainFilter filter;
    private readonly Func<byte[], CancellationToken, Task<byte[]?>> forward;
    private readonly UdpClient udp;
    private readonly TcpListener tcp;
    private readonly CancellationTokenSource stop = new();
    private long blocked, total;

    /// <summary>Puerto UDP/TCP en el que escucha (53 salvo en pruebas).</summary>
    public int Port { get; }

    public long Blocked => Interlocked.Read(ref blocked);
    public long Total => Interlocked.Read(ref total);

    private DnsProxy(DomainFilter filter, UdpClient udp, TcpListener tcp, Func<byte[], CancellationToken, Task<byte[]?>> forward)
    {
        (this.filter, this.udp, this.tcp, this.forward) = (filter, udp, tcp, forward);
        Port = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        _ = Task.Run(UdpLoopAsync);
        _ = Task.Run(TcpLoopAsync);
    }

    /// <summary>Abre el puerto 53 del bucle local; nulo (y anotado en Registros) si está ocupado o no se puede abrir.</summary>
    /// <param name="forward">Reenvio de lo no bloqueado; por defecto DoH. Las pruebas pasan uno propio y <c>port</c> = 0 (puerto libre).</param>
    public static DnsProxy? TryStart(DomainFilter filter, LogBuffer log, Func<byte[], CancellationToken, Task<byte[]?>>? forward = null, int port = 53)
    {
        // Con puerto 0 el sistema elige el UDP, pero ese mismo numero puede estar ocupado o reservado en TCP: se prueba con otro.
        const int attempts = 20;
        if (port != 0) return TryStartOnce(filter, log, forward, port, quiet: false);
        for (var i = 1; i < attempts; i++)
            if (TryStartOnce(filter, log, forward, 0, quiet: true) is { } proxy) return proxy;
        return TryStartOnce(filter, log, forward, 0, quiet: false);
    }

    private static DnsProxy? TryStartOnce(DomainFilter filter, LogBuffer log, Func<byte[], CancellationToken, Task<byte[]?>>? forward, int port, bool quiet)
    {
        UdpClient? udp = null;
        TcpListener? tcp = null;
        try
        {
            udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
            try { udp.Client.IOControl((IOControlCode)(-1744830452), [0], null); } // SIO_UDP_CONNRESET: un cliente que cierra no debe romper el bucle
            catch (SocketException) { /* solo evita excepciones espurias; no es crítico */ }
            tcp = new TcpListener(IPAddress.Loopback, ((IPEndPoint)udp.Client.LocalEndPoint!).Port);
            tcp.Start();
            return new DnsProxy(filter, udp, tcp, forward ?? DohForward);
        }
        catch (SocketException ex)
        {
            udp?.Dispose();
            tcp?.Stop();
            if (!quiet) log.Error($"No se pudo abrir el filtro DNS local (127.0.0.1:{port}, error {ex.SocketErrorCode}); otro programa usa ese puerto");
            return null;
        }
    }

    private async Task UdpLoopAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            UdpReceiveResult request;
            try { request = await udp.ReceiveAsync(stop.Token); }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }

            _ = Task.Run(async () =>
            {
                try
                {
                    if (await AnswerAsync(request.Buffer) is { } response)
                        await udp.SendAsync(DnsMessage.FitUdp(response, DnsMessage.ClientUdpSize(request.Buffer)), request.RemoteEndPoint, stop.Token);
                }
                catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { /* parado o cliente ido */ }
            });
        }
    }

    private async Task TcpLoopAsync()
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await tcp.AcceptTcpClientAsync(stop.Token); }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }
            _ = Task.Run(() => ServeTcpAsync(client));
        }
    }

    // DNS sobre TCP: mensajes con prefijo de 2 bytes de longitud; se atienden varios por conexión hasta 5 s de inactividad.
    private async Task ServeTcpAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var prefix = new byte[2];
                while (!stop.IsCancellationRequested)
                {
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    idle.CancelAfter(TimeSpan.FromSeconds(5));
                    await stream.ReadExactlyAsync(prefix, idle.Token);
                    var query = new byte[prefix[0] << 8 | prefix[1]];
                    await stream.ReadExactlyAsync(query, idle.Token);

                    if (await AnswerAsync(query) is not { } response) return;
                    await stream.WriteAsync(new[] { (byte)(response.Length >> 8), (byte)response.Length }, idle.Token);
                    await stream.WriteAsync(response, idle.Token);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or EndOfStreamException or IOException or ObjectDisposedException or SocketException) { /* conexión cerrada o inactiva */ }
        }
    }

    private async Task<byte[]?> AnswerAsync(byte[] query)
    {
        if (DnsMessage.ReadQuestion(query) is not { } question) return null;

        Interlocked.Increment(ref total);
        if (filter.IsBlocked(question.Name))
        {
            Interlocked.Increment(ref blocked);
            return DnsMessage.Blocked(query);
        }
        return await forward(query, stop.Token) ?? DnsMessage.ServFail(query);
    }

    /// <summary>Reenvio por DNS sobre HTTPS a los resolvedores de <see cref="AdBlock.Upstreams"/>; nulo si ninguno responde.</summary>
    private static async Task<byte[]?> DohForward(byte[] query, CancellationToken ct)
    {
        foreach (var url in AdBlock.Upstreams)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(query) };
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/dns-message");
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));
                using var response = await Doh.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) continue;

                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length >= 12) return bytes;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { if (ct.IsCancellationRequested) return null; }
        }
        return null;
    }

    public void Dispose()
    {
        stop.Cancel();
        udp.Dispose();
        tcp.Stop();
    }
}
