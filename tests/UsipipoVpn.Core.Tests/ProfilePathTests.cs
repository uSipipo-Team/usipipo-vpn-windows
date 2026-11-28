using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class ProfilePathTests
{
    [Theory]
    [InlineData(@"C:\x\wg0-client.conf", "wg0-client")]
    [InlineData(@"C:\v\wg0-client.conf.dpapi", "wg0-client")]
    [InlineData(@"C:\v\WG0.CONF.DPAPI", "WG0")]
    public void Name_QuitaLasExtensiones(string path, string expected) => Assert.Equal(expected, ProfilePath.Name(path));

    [Theory]
    [InlineData(@"a.conf", true)]
    [InlineData(@"a.conf.dpapi", true)]
    [InlineData(@"a.txt", false)]
    [InlineData(@"a.dpapi", false)]
    public void IsProfile_SoloConfYConfDpapi(string path, bool expected) => Assert.Equal(expected, ProfilePath.IsProfile(path));

    [Fact]
    public void IsProtected_SoloElCifrado()
    {
        Assert.True(ProfilePath.IsProtected(@"C:\v\a.conf.dpapi"));
        Assert.False(ProfilePath.IsProtected(@"C:\x\a.conf"));
    }

    [Fact]
    public void VaultFile_UsaElNombreSaneado()
    {
        Assert.Equal(@"C:\v\wg0-client.conf.dpapi", ProfilePath.VaultFile(@"C:\v", @"D:\Descargas\wg0-client.conf"));
        Assert.DoesNotContain("..", ProfilePath.VaultFile(@"C:\v", @"D:\x\..\..\evil.conf"));
    }

    [Fact]
    public void AppState_AceptaPerfilesCifrados()
    {
        var json = new AppState(0, [], @"C:\v\a.conf.dpapi", Profiles: [@"C:\v\a.conf.dpapi", @"C:\x\b.conf", @"C:\x\c.txt"]).ToJson();
        var s = AppState.Parse(json);
        Assert.Equal([@"C:\v\a.conf.dpapi", @"C:\x\b.conf"], s.Profiles);
    }
}
