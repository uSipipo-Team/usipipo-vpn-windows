using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class AppStateTests
{
    [Fact]
    public void Roundtrips_through_json()
    {
        var state = new AppState(1, ["example.com", "10.0.0.0/8"], @"C:\vpn\casa.conf");

        var back = AppState.Parse(state.ToJson());

        Assert.Equal(1, back.ModeIndex);
        Assert.Equal(["example.com", "10.0.0.0/8"], back.Entries);
        Assert.Equal(@"C:\vpn\casa.conf", back.ConfPath);
    }

    [Fact]
    public void Profiles_roundtrip_and_include_the_active_conf()
    {
        var state = new AppState(0, [], @"C:\vpn\casa.conf", Profiles: [@"C:\vpn\trabajo.conf"]);

        var back = AppState.Parse(state.ToJson());

        Assert.Equal([@"C:\vpn\trabajo.conf", @"C:\vpn\casa.conf"], back.Profiles!);
    }

    [Fact]
    public void Profiles_drop_blanks_duplicates_and_non_conf_paths()
    {
        var state = new AppState(0, [], null,
            Profiles: [@"C:\a.conf", @"c:\A.CONF", "", @"C:\notas.txt", @"C:\b.conf"]);

        Assert.Equal([@"C:\a.conf", @"C:\b.conf"], AppState.Parse(state.ToJson()).Profiles!);
    }

    [Fact]
    public void Old_state_without_profiles_still_loads()
    {
        var s = AppState.Parse("{\"ModeIndex\":0,\"Entries\":[],\"ConfPath\":\"C:\\\\vpn\\\\casa.conf\"}");

        Assert.Equal([@"C:\vpn\casa.conf"], s.Profiles!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("esto no es json")]
    [InlineData("[1,2,3]")]
    [InlineData("null")]
    public void Unreadable_input_gives_defaults(string? json)
    {
        var s = AppState.Parse(json);

        Assert.Equal(0, s.ModeIndex);
        Assert.Empty(s.Entries);
        Assert.Null(s.ConfPath);
    }

    [Fact]
    public void Unknown_mode_falls_back_to_zero()
    {
        Assert.Equal(0, AppState.Parse("""{"ModeIndex":7,"Entries":[],"ConfPath":null}""").ModeIndex);
    }

    [Fact]
    public void Blank_and_duplicate_entries_are_dropped()
    {
        var s = AppState.Parse("""{"ModeIndex":0,"Entries":["a.com"," ","A.COM","b.com"],"ConfPath":null}""");

        Assert.Equal(["a.com", "b.com"], s.Entries);
    }

    [Fact]
    public void Missing_entries_property_gives_empty_list()
    {
        Assert.Empty(AppState.Parse("""{"ModeIndex":1}""").Entries);
    }
}
