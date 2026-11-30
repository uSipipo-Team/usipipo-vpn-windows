using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class UpdateCheckTests
{
    private const string Repo = "https://github.com/uSipipo-Team/usipipo-vpn-windows/releases/tag/";

    private static string Release(string tag, bool draft = false, string? url = null) =>
        $$"""{"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":true,"html_url":"{{url ?? Repo + tag}}"}""";

    [Fact]
    public void Newer_release_is_reported()
    {
        var json = $"[{Release("v0.1.2")},{Release("v0.1.1")}]";

        var info = UpdateCheck.Find(json, new Version(0, 1, 1));

        Assert.NotNull(info);
        Assert.Equal(new Version(0, 1, 2), info.Version);
        Assert.EndsWith("v0.1.2", info.Url);
    }

    [Fact]
    public void Same_or_older_release_is_ignored()
    {
        Assert.Null(UpdateCheck.Find($"[{Release("v0.1.1")}]", new Version(0, 1, 1)));
        Assert.Null(UpdateCheck.Find($"[{Release("v0.1.0")}]", new Version(0, 1, 1)));
    }

    [Fact]
    public void Picks_highest_regardless_of_order_and_ignores_drafts()
    {
        var json = $"[{Release("v0.1.5", draft: true)},{Release("v0.1.2")},{Release("v0.1.3")}]";

        Assert.Equal(new Version(0, 1, 3), UpdateCheck.Find(json, new Version(0, 1, 0))!.Version);
    }

    [Fact]
    public void Compares_numerically_not_as_text()
    {
        Assert.NotNull(UpdateCheck.Find($"[{Release("v0.1.10")}]", new Version(0, 1, 9)));
    }

    [Fact]
    public void Garbage_or_unparsable_tags_give_no_update()
    {
        Assert.Null(UpdateCheck.Find("not json", new Version(0, 1, 0)));
        Assert.Null(UpdateCheck.Find("{}", new Version(0, 1, 0)));
        Assert.Null(UpdateCheck.Find($"[{Release("nightly")}]", new Version(0, 1, 0)));
    }

    [Fact]
    public void Url_outside_the_project_repo_is_replaced_by_the_releases_page()
    {
        var json = $"[{Release("v0.2.0", url: "https://evil.example/x")}]";

        Assert.StartsWith("https://github.com/uSipipo-Team/usipipo-vpn-windows/", UpdateCheck.Find(json, new Version(0, 1, 0))!.Url);
    }
}
