using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class RoutePlanTests
{
    private static IEnumerable<string> Resolve(string host) => host switch
    {
        "example.com" => ["93.184.216.34"],
        "vpn.example.org" => ["203.0.113.5"],
        _ => []
    };

    private static bool Covers(string allowedIps, string ip) =>
        allowedIps.Split(',').Select(Cidr.Parse).Any(c => c.Contains(Cidr.Parse(ip)));

    [Fact]
    public void AllExcept_removes_cidr_and_resolved_domain()
    {
        var r = RoutePlan.AllowedIps(RouteMode.AllExcept, ["10.0.0.0/8", "example.com"], null, Resolve);

        Assert.False(Covers(r, "10.1.2.3"));
        Assert.False(Covers(r, "93.184.216.34"));
        Assert.True(Covers(r, "8.8.8.8"));
    }

    [Fact]
    public void AllExcept_always_excludes_the_server_endpoint()
    {
        // Sin esto el tráfico hacia el propio servidor VPN entraría al túnel (bucle).
        var r = RoutePlan.AllowedIps(RouteMode.AllExcept, [], "203.0.113.5:51820", Resolve);

        Assert.False(Covers(r, "203.0.113.5"));
        Assert.True(Covers(r, "203.0.113.6"));
    }

    [Fact]
    public void Endpoint_given_as_domain_is_resolved()
    {
        var r = RoutePlan.AllowedIps(RouteMode.AllExcept, [], "vpn.example.org:51820", Resolve);

        Assert.False(Covers(r, "203.0.113.5"));
    }

    [Fact]
    public void Only_routes_just_the_listed_destinations()
    {
        var r = RoutePlan.AllowedIps(RouteMode.Only, ["example.com", "10.0.0.0/8"], "203.0.113.5:51820", Resolve);

        Assert.True(Covers(r, "93.184.216.34"));
        Assert.True(Covers(r, "10.9.9.9"));
        Assert.False(Covers(r, "8.8.8.8"));
    }

    [Fact]
    public void Only_never_routes_the_endpoint_even_if_listed_range_contains_it()
    {
        var r = RoutePlan.AllowedIps(RouteMode.Only, ["203.0.113.0/24"], "203.0.113.5:51820", Resolve);

        Assert.False(Covers(r, "203.0.113.5"));
        Assert.True(Covers(r, "203.0.113.6"));
    }

    [Fact]
    public void Blank_entries_are_ignored()
    {
        var r = RoutePlan.AllowedIps(RouteMode.Only, ["  ", "example.com", ""], null, Resolve);

        Assert.Equal("93.184.216.34/32", r);
    }

    [Fact]
    public void Unresolvable_host_throws_naming_only_the_host()
    {
        var ex = Assert.Throws<FormatException>(() =>
            RoutePlan.AllowedIps(RouteMode.AllExcept, ["no-existe.test"], null, Resolve));

        Assert.Contains("no-existe.test", ex.Message);
    }

    [Fact]
    public void Only_without_destinations_throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            RoutePlan.AllowedIps(RouteMode.Only, [], null, Resolve));
    }
}
