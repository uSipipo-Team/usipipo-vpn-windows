using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class OrphanConfTests
{
    [Fact]
    public void Sin_adaptadores_todos_son_huerfanos()
    {
        var r = OrphanConf.Find([@"C:\run\a.conf", @"C:\run\b.conf"], []);
        Assert.Equal([@"C:\run\a.conf", @"C:\run\b.conf"], r);
    }

    [Fact]
    public void Un_conf_con_su_adaptador_activo_no_es_huerfano_sin_distinguir_mayusculas()
    {
        var r = OrphanConf.Find([@"C:\run\Casa.conf", @"C:\run\b.conf"], ["casa", "Ethernet"]);
        Assert.Equal([@"C:\run\b.conf"], r);
    }

    [Fact]
    public void Solo_se_consideran_archivos_conf()
    {
        var r = OrphanConf.Find([@"C:\run\notas.txt", @"C:\run\a.conf.bak"], []);
        Assert.Empty(r);
    }
}
