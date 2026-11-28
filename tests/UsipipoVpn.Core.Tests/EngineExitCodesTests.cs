using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class EngineExitCodesTests
{
    [Theory]
    [InlineData(21, "ya")]
    [InlineData(23, "arrancar")]
    [InlineData(1223, "UAC")]
    [InlineData(11, "carpeta")]
    public void Describe_CodigoConocido_DaLaCausa(int code, string fragment) =>
        Assert.Contains(fragment, EngineExitCodes.Describe(code), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void Describe_CodigoDesconocido_EsNulo() => Assert.Null(EngineExitCodes.Describe(999));

    [Fact]
    public async Task Connect_Falla_ElMensajeLlevaCodigoYCausa()
    {
        var svc = new TunnelService(new FixedRunner(21));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ConnectAsync(@"C:\ProgramData\uSipipoVpn\run\wg0.conf"));
        Assert.Contains("21", ex.Message);
        Assert.Contains(EngineExitCodes.Describe(21)!, ex.Message);
    }

    private sealed class FixedRunner(int code) : IProcessRunner
    {
        public Task<RunResult> RunAsync(Command command, bool elevated, CancellationToken ct = default) =>
            Task.FromResult(new RunResult(code, "SECRETO"));
    }
}
