using UsipipoVpn.Core;

namespace UsipipoVpn.Core.Tests;

public class WorldMapTests
{
    [Fact]
    public void Grid_is_72_by_36_and_has_the_land_cells_of_the_source_mask()
    {
        Assert.Equal(72, WorldMap.Columns);
        Assert.Equal(36, WorldMap.Rows);
        Assert.Equal(776, WorldMap.LandCells().Count());
    }

    [Fact]
    public void Top_row_is_all_sea_and_a_known_continent_cell_is_land()
    {
        Assert.DoesNotContain(WorldMap.LandCells(), c => c.Row == 0);

        // Fila 4 = "1F77D63E01E0BFFFFF": el primer dígito (1) deja tierra en la columna 3 (Alaska/Canadá).
        Assert.Contains((3, 4), WorldMap.LandCells());
    }

    [Fact]
    public void Cells_outside_the_grid_are_sea()
    {
        Assert.False(WorldMap.IsLand(-1, 0));
        Assert.False(WorldMap.IsLand(0, 36));
        Assert.False(WorldMap.IsLand(72, 5));
    }
}
