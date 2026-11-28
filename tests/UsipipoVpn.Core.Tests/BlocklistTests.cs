using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class BlocklistParserTests
{
    [Fact]
    public void Hosts_format_takes_the_domain_and_ignores_comments_and_localhost()
    {
        var r = Blocklist.Parse("""
            # comentario
            127.0.0.1 localhost
            ::1 localhost
            0.0.0.0 0.0.0.0
            0.0.0.0 Ads.Example.com
            127.0.0.1 tracker.test   # trailing comment
            """);
        Assert.Equal(["ads.example.com", "tracker.test"], r.Blocked.Order());
        Assert.Empty(r.Allowed);
    }

    [Fact]
    public void Cosmetic_rules_never_block_or_allow_the_domain()
    {
        var r = Blocklist.Parse("google.com##.ad-banner\nlegacy.com#@#a[href^=\"http://x/\"]\nsite.com#?#div:has(p)\nsite2.com#$#body { x: y }\nsite3.com#%#//scriptlet\n||ads.example.com^\n");
        Assert.Equal(["ads.example.com"], r.Blocked.Order());
        Assert.Empty(r.Allowed);
    }

    [Fact]
    public void Hosts_trailing_comment_still_works()
    {
        var r = Blocklist.Parse("127.0.0.1 tracker.test#nota\n127.0.0.1 other.test   # nota\n");
        Assert.Equal(["other.test", "tracker.test"], r.Blocked.Order());
    }
    [Fact]
    public void Plain_domains_and_wildcard_prefix_are_accepted()
    {
        var r = Blocklist.Parse("one.example\n*.two.example\nthree.example.\n");
        Assert.Equal(["one.example", "three.example", "two.example"], r.Blocked.Order());
    }

    [Fact]
    public void Adblock_domain_rules_are_blocked_and_exceptions_are_allowed()
    {
        var r = Blocklist.Parse("""
            [Adblock Plus 2.0]
            ! Title: x
            ||ads.example.com^
            @@||ok.example.com^
            ||opts.example.com^$third-party
            ||path.example.com/banner
            /regex/
            """);
        Assert.Equal(["ads.example.com", "opts.example.com"], r.Blocked.Order());
        Assert.Equal(["ok.example.com"], r.Allowed);
    }

    [Fact]
    public void Only_options_that_cover_the_whole_domain_are_accepted()
    {
        var r = Blocklist.Parse("""
            ||a.example.com^$third-party
            ||b.example.com^$document
            ||c.example.com^$all,important
            ||d.example.com^$popup
            ||e.example.com^$script,third-party
            ||f.example.com^$image
            ||g.example.com^$domain=site.test
            """);
        Assert.Equal(["a.example.com", "b.example.com", "c.example.com"], r.Blocked.Order());
    }

    [Theory]
    [InlineData("bad domain.com")]
    [InlineData("under_score.com")]
    [InlineData("-lead.com")]
    [InlineData("nodot")]
    [InlineData("1.2.3.4")]
    [InlineData("a..b.com")]
    public void Invalid_names_are_dropped(string line) => Assert.Empty(Blocklist.Parse(line).Blocked);

    [Fact]
    public void Own_rules_use_the_same_syntax_with_at_at_for_exceptions()
    {
        var r = Blocklist.Parse("block.me\n@@keep.me\n");
        Assert.Equal(["block.me"], r.Blocked);
        Assert.Equal(["keep.me"], r.Allowed);
    }

    [Fact]
    public void Empty_or_null_text_gives_empty_rules()
    {
        Assert.Empty(Blocklist.Parse(null).Blocked);
        Assert.Empty(Blocklist.Parse("").Blocked);
    }
}

public class DomainFilterTests
{
    private static DomainFilter F(string[] blocked, string[]? allowed = null) => new(blocked, allowed ?? []);

    [Fact]
    public void A_blocked_domain_blocks_itself_and_its_subdomains()
    {
        var f = F(["ads.example.com"]);
        Assert.True(f.IsBlocked("ads.example.com"));
        Assert.True(f.IsBlocked("x.y.ads.example.com"));
        Assert.False(f.IsBlocked("example.com"));
        Assert.False(f.IsBlocked("notads.example.com"));
    }

    [Fact]
    public void Matching_ignores_case_and_the_trailing_dot()
    {
        var f = F(["ads.example.com"]);
        Assert.True(f.IsBlocked("ADS.Example.COM."));
    }

    [Fact]
    public void An_exception_wins_over_a_block_on_a_parent_or_the_same_name()
    {
        var f = F(["example.com"], ["ok.example.com"]);
        Assert.True(f.IsBlocked("example.com"));
        Assert.True(f.IsBlocked("a.example.com"));
        Assert.False(f.IsBlocked("ok.example.com"));
        Assert.False(f.IsBlocked("deep.ok.example.com"));
    }

    [Fact]
    public void A_name_without_a_dot_is_never_blocked() => Assert.False(F(["example.com"]).IsBlocked("localhost"));

    [Fact]
    public void Count_is_the_number_of_blocked_domains() => Assert.Equal(2, F(["a.test", "b.test"]).Count);
}

public class AdBlockSourcesTests
{
    [Fact]
    public void Sources_have_unique_ids_and_https_urls()
    {
        Assert.NotEmpty(AdBlock.Sources);
        Assert.Equal(AdBlock.Sources.Count, AdBlock.Sources.Select(s => s.Id).Distinct().Count());
        Assert.All(AdBlock.Sources, s => Assert.StartsWith("https://", s.Url));
    }

    [Fact]
    public void Unknown_ids_are_dropped_and_duplicates_removed()
    {
        var first = AdBlock.Sources[0].Id;
        Assert.Equal([first], AdBlock.NormalizeIds([first, "nope", first, null!, ""]));
    }

    [Fact]
    public void Null_means_the_default_selection()
    {
        var d = AdBlock.NormalizeIds(null);
        Assert.NotEmpty(d);
        Assert.All(d, id => Assert.Contains(AdBlock.Sources, s => s.Id == id));
    }

    [Fact]
    public void An_explicit_empty_selection_stays_empty() => Assert.Empty(AdBlock.NormalizeIds([]));
}
