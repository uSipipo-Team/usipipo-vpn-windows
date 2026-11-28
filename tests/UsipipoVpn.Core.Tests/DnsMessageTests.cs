using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class DnsMessageTests
{
    // Consulta DNS: cabecera (id, RD, 1 pregunta) + nombre en etiquetas + tipo + clase IN; con opt = registro OPT (EDNS) con ese tamano UDP.
    internal static byte[] Query(string name, ushort type, ushort id = 0x1234, int? edns = null)
    {
        var b = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, (byte)(edns is null ? 0 : 1) };
        foreach (var label in name.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            b.Add((byte)label.Length);
            b.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        b.AddRange([0, (byte)(type >> 8), (byte)type, 0, 1]);
        if (edns is { } size) b.AddRange([0, 0, 41, (byte)(size >> 8), (byte)size, 0, 0, 0, 0, 0, 0]);
        return [.. b];
    }

    [Fact]
    public void Reads_name_and_type_of_a_query()
    {
        var q = DnsMessage.ReadQuestion(Query("Ads.Example.com", 28));
        Assert.NotNull(q);
        Assert.Equal("ads.example.com", q.Name);
        Assert.Equal(28, q.Type);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(11)]
    public void Short_packets_are_rejected(int length) => Assert.Null(DnsMessage.ReadQuestion(new byte[length]));

    [Fact]
    public void A_response_or_a_packet_with_several_questions_is_rejected()
    {
        var response = Query("a.test", 1);
        response[2] |= 0x80; // QR
        Assert.Null(DnsMessage.ReadQuestion(response));

        var two = Query("a.test", 1);
        two[5] = 2;
        Assert.Null(DnsMessage.ReadQuestion(two));
    }

    [Fact]
    public void A_truncated_name_or_a_compression_pointer_is_rejected()
    {
        var q = Query("a.example.com", 1);
        Assert.Null(DnsMessage.ReadQuestion(q[..15]));

        var ptr = Query("a.test", 1);
        ptr[12] = 0xC0;
        Assert.Null(DnsMessage.ReadQuestion(ptr));
    }

    [Fact]
    public void Blocked_A_gets_0_0_0_0_and_keeps_id_and_question()
    {
        var q = Query("ads.example.com", 1, id: 0xBEEF);
        var r = DnsMessage.Blocked(q)!;
        Assert.Equal([0xBE, 0xEF], r[..2]);
        Assert.True((r[2] & 0x80) != 0);          // QR
        Assert.True((r[2] & 0x01) != 0);          // RD copiado
        Assert.True((r[3] & 0x80) != 0);          // RA
        Assert.Equal(0, r[3] & 0x0F);             // NOERROR
        Assert.Equal(1, r[7]);                    // ANCOUNT
        Assert.Equal(q[12..], r[12..q.Length]);   // misma pregunta
        Assert.Equal([0, 0, 0, 0], r[^4..]);      // RDATA = 0.0.0.0
    }

    [Fact]
    public void Blocked_AAAA_gets_the_unspecified_ipv6_address()
    {
        var r = DnsMessage.Blocked(Query("ads.example.com", 28))!;
        Assert.Equal(1, r[7]);
        Assert.Equal(new byte[16], r[^16..]);
    }

    [Theory]
    [InlineData(65)]  // HTTPS
    [InlineData(15)]  // MX
    [InlineData(16)]  // TXT
    public void Other_types_get_an_empty_noerror_answer(ushort type)
    {
        var q = Query("ads.example.com", type);
        var r = DnsMessage.Blocked(q)!;
        Assert.Equal(0, r[7]);
        Assert.Equal(0, r[3] & 0x0F);
        Assert.Equal(q.Length, r.Length);
    }

    [Fact]
    public void Blocked_of_garbage_is_null() => Assert.Null(DnsMessage.Blocked([1, 2, 3]));

    [Fact]
    public void ServFail_sets_rcode_2_and_keeps_the_id()
    {
        var r = DnsMessage.ServFail(Query("a.test", 1, id: 0x0A0B))!;
        Assert.Equal([0x0A, 0x0B], r[..2]);
        Assert.Equal(2, r[3] & 0x0F);
        Assert.True((r[2] & 0x80) != 0);
    }

    [Fact]
    public void Client_udp_size_defaults_to_512_and_reads_edns()
    {
        Assert.Equal(512, DnsMessage.ClientUdpSize(Query("a.test", 1)));
        Assert.Equal(1232, DnsMessage.ClientUdpSize(Query("a.test", 1, edns: 1232)));
        Assert.Equal(512, DnsMessage.ClientUdpSize(Query("a.test", 1, edns: 100)));
    }

    [Fact]
    public void A_response_that_fits_is_left_alone_and_a_big_one_is_truncated_with_tc()
    {
        var q = Query("a.test", 1);
        var small = DnsMessage.Blocked(q)!;
        Assert.Same(small, DnsMessage.FitUdp(small, 512));

        var big = new byte[700];
        small.CopyTo(big, 0);
        var t = DnsMessage.FitUdp(big, 512);
        Assert.True(t.Length <= 512);
        Assert.True((t[2] & 0x02) != 0);  // TC
        Assert.Equal(0, t[7]);            // sin respuestas
        Assert.Equal(1, t[5]);            // la pregunta se conserva
    }
}
