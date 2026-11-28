using System.Text;

namespace UsipipoVpn.Core;

/// <summary>Pregunta de una consulta DNS: nombre en minúsculas, tipo y posición donde termina en el paquete.</summary>
public sealed record DnsQuestion(string Name, ushort Type, int End);

/// <summary>Lo mínimo de DNS (RFC 1035) que necesita el filtro local: leer la pregunta y fabricar respuestas de bloqueo.</summary>
public static class DnsMessage
{
    private const int Header = 12;
    private const ushort TypeA = 1, TypeAaaa = 28;

    /// <summary>Nombre y tipo de una consulta con una sola pregunta; nulo si el paquete no es una consulta bien formada.</summary>
    public static DnsQuestion? ReadQuestion(byte[] packet) => Read(packet, requireQuery: true);

    private static DnsQuestion? Read(byte[] p, bool requireQuery)
    {
        if (p.Length < Header || (requireQuery && (p[2] & 0x80) != 0) || p[4] != 0 || p[5] != 1) return null;

        var i = Header;
        var name = new StringBuilder();
        while (true)
        {
            if (i >= p.Length) return null;
            int len = p[i++];
            if (len == 0) break;
            if (len > 63 || i + len > p.Length) return null; // también descarta punteros de compresión (0xC0…)
            if (name.Length > 0) name.Append('.');
            name.Append(Encoding.ASCII.GetString(p, i, len));
            i += len;
            if (name.Length > 253) return null;
        }
        if (i + 4 > p.Length) return null;
        return new DnsQuestion(name.ToString().ToLowerInvariant(), (ushort)(p[i] << 8 | p[i + 1]), i + 4);
    }

    /// <summary>Respuesta a un dominio bloqueado: A → 0.0.0.0, AAAA → ::, cualquier otro tipo → respuesta vacía correcta (evita pistas HTTPS/SVCB).</summary>
    public static byte[]? Blocked(byte[] query)
    {
        if (ReadQuestion(query) is not { } q) return null;

        var rdata = q.Type == TypeA ? 4 : q.Type == TypeAaaa ? 16 : 0;
        var r = new byte[q.End + (rdata > 0 ? 12 + rdata : 0)];
        Array.Copy(query, r, q.End);                       // cabecera + pregunta (se descartan los registros adicionales)
        r[2] = (byte)(0x80 | (query[2] & 0x79));           // QR, opcode y RD de la consulta
        r[3] = 0x80;                                       // RA, sin error
        r[6] = 0; r[7] = (byte)(rdata > 0 ? 1 : 0);        // ANCOUNT
        r[8] = r[9] = r[10] = r[11] = 0;                   // sin autoridad ni adicionales
        if (rdata > 0)
        {
            byte[] answer = [0xC0, 0x0C, (byte)(q.Type >> 8), (byte)q.Type, 0, 1, 0, 0, 0, 60, 0, (byte)rdata];
            answer.CopyTo(r, q.End);                       // el RDATA queda a ceros
        }
        return r;
    }

    /// <summary>Respuesta SERVFAIL (el reenvío falló); nula si ni siquiera hay cabecera.</summary>
    public static byte[]? ServFail(byte[] query)
    {
        if (query.Length < Header) return null;
        var r = new byte[Header];
        r[0] = query[0]; r[1] = query[1];
        r[2] = (byte)(0x80 | (query[2] & 0x79));
        r[3] = 0x82;
        return r;
    }

    /// <summary>Tamaño máximo de respuesta UDP que acepta el cliente: 512 o lo que anuncie en EDNS (registro OPT).</summary>
    public static int ClientUdpSize(byte[] query)
    {
        if (ReadQuestion(query) is not { } q) return 512;
        var ar = query[10] << 8 | query[11];
        if (ar < 1 || q.End + 11 > query.Length || query[q.End] != 0 || query[q.End + 1] != 0 || query[q.End + 2] != 41) return 512;
        return Math.Max(512, query[q.End + 3] << 8 | query[q.End + 4]);
    }

    /// <summary>Si la respuesta no cabe en un datagrama UDP, devuelve solo la pregunta con TC activado (el cliente reintenta por TCP).</summary>
    public static byte[] FitUdp(byte[] response, int max)
    {
        if (response.Length <= max) return response;

        var q = Read(response, requireQuery: false);
        var t = response[..(q?.End ?? Header)];
        t[2] |= 0x02;
        if (q is null) t[4] = t[5] = 0;
        t[6] = t[7] = t[8] = t[9] = t[10] = t[11] = 0;
        return t;
    }
}
