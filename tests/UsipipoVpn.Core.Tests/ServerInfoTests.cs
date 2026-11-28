using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class ServerInfoTests
{
    [Theory]
    [InlineData("203.0.113.7:51820", "203.0.113.7")]
    [InlineData("[2001:db8::1]:51820", "2001:db8::1")]
    [InlineData("vpn.example.com:51820", "vpn.example.com")]
    [InlineData("203.0.113.7", "203.0.113.7")]
    public void Host_quita_el_puerto(string endpoint, string expected) =>
        Assert.Equal(expected, ServerInfo.Host(endpoint));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Host_sin_endpoint_es_nulo(string? endpoint) => Assert.Null(ServerInfo.Host(endpoint));

    [Fact]
    public void GeoUrl_solo_acepta_ips_completas()
    {
        Assert.StartsWith("https://ipwho.is/203.0.113.7?", ServerInfo.GeoUrl("203.0.113.7"));
        Assert.Null(ServerInfo.GeoUrl("203.0.113.7:51820"));
        Assert.Null(ServerInfo.GeoUrl("vpn.example.com"));
        Assert.Null(ServerInfo.GeoUrl("../x"));
    }

    [Fact]
    public void ParseGeo_lee_pais_y_coordenadas()
    {
        var geo = ServerInfo.ParseGeo("""{"success":true,"country":"Germany","country_code":"DE","latitude":50.11,"longitude":8.68}""");
        Assert.Equal(new GeoPoint("Germany", "DE", 50.11, 8.68), geo);
    }

    [Theory]
    [InlineData("""{"success":false,"message":"Invalid IP address"}""")]
    [InlineData("""{"success":true}""")]
    [InlineData("no es json")]
    [InlineData("")]
    public void ParseGeo_con_datos_invalidos_devuelve_nulo(string json) => Assert.Null(ServerInfo.ParseGeo(json));

    [Fact]
    public void Cell_convierte_coordenadas_a_columna_y_fila()
    {
        Assert.Equal((36, 17), WorldMap.CellOf(0.1, 0.1));      // Atlántico ecuatorial
        Assert.Equal((0, 0), WorldMap.CellOf(89, -179));
        Assert.Equal((71, 35), WorldMap.CellOf(-89, 179));
    }

    [Fact]
    public void NearLand_ilumina_solo_tierra_y_cerca_del_servidor()
    {
        var cells = WorldMap.NearLand(48.1, 11.5, 20).ToList(); // Múnich
        Assert.NotEmpty(cells);
        Assert.All(cells, c => Assert.True(WorldMap.IsLand(c.Column, c.Row)));
        Assert.Contains(WorldMap.CellOf(48.1, 11.5), cells);          // Baviera
        Assert.DoesNotContain(WorldMap.CellOf(40.7, -74.0), cells);    // Nueva York: lejos
        Assert.True(cells.Count < WorldMap.LandCells().Count() / 4);
    }

    [Fact]
    public void NearLand_cruza_el_antimeridiano()
    {
        var cells = WorldMap.NearLand(-17, 179, 15).ToList(); // Fiyi
        Assert.All(cells, c => Assert.True(WorldMap.IsLand(c.Column, c.Row)));
    }
}

public class AdBlockTests
{
    private const string Key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    [Fact]
    public void WithDns_sustituye_el_dns_y_conserva_el_resto()
    {
        var cfg = WgConfig.Parse($"[Interface]\nPrivateKey = {Key}\nAddress = 10.0.0.2/32\nDNS = 1.1.1.1\n\n[Peer]\nPublicKey = {Key}\nEndpoint = 203.0.113.7:51820\nAllowedIPs = 0.0.0.0/0\n");
        var blocked = cfg.WithDns(AdBlock.ProxyDns);

        Assert.Equal(AdBlock.ProxyDns, blocked.Dns);
        Assert.Equal(cfg.Address, blocked.Address);
        Assert.Equal(cfg.Peers, blocked.Peers);
        Assert.Contains($"DNS = {AdBlock.ProxyDns}", blocked.Serialize());
    }

    [Fact]
    public void El_dns_del_bloqueador_son_ips_validas() =>
        Assert.All(AdBlock.ProxyDns.Split(',', StringSplitOptions.TrimEntries), ip => Assert.True(System.Net.IPAddress.TryParse(ip, out _)));
}

public class AppStateAdBlockTests
{
    [Fact]
    public void El_bloqueo_de_anuncios_se_guarda_y_se_recupera()
    {
        var back = AppState.Parse(new AppState(0, [], null, true).ToJson());
        Assert.True(back.AdBlock);
    }

    [Fact]
    public void Un_estado_antiguo_sin_el_campo_arranca_sin_bloqueo() =>
        Assert.False(AppState.Parse("""{"ModeIndex":0,"Entries":[],"ConfPath":null}""").AdBlock);
}
