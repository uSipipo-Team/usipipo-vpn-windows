namespace UsipipoVpn.Core;

/// <summary>
/// Máscara de tierra del mapamundi de puntos (la misma de la app Android de usipipo-vpn).
/// Costa rasterizada sobre Natural Earth 50m land (dominio público), de 87.5°N a 57.5°S, 5° por celda.
/// </summary>
public static class WorldMap
{
    public const int Columns = 72;
    public const int Rows = 36;

    // Una fila por línea, 18 dígitos hex por fila: 4 celdas por dígito, el bit 3 es la columna 0 del grupo.
    private static readonly string[] Mask = """
        000000000000000000
        00003EFF4001000000
        000431FF0180008000
        0018F87F00000FB480
        1F77D63E01E0BFFFFF
        5FFFE670836FFFFFFF
        1FFF8C2006FFFFFFE6
        087FC70012FFFFFF18
        007FFF8037FFFFFF90
        001FFD800FFFFFFF80
        001FFF000DDFFFFE00
        001FF80030EFFFFC00
        000FF80010FFFFFC00
        0007F0003C1FFFF200
        000390003FFFFFF000
        000380007FFC7FF000
        0001A8007FEF1B8000
        0000C0007FF6118000
        000020007FF810C000
        000017007FFC100000
        000007C027FC019000
        00000FC003F800B800
        00000FF003F000A100
        00000FF801F0006080
        00000FF801F0000080
        000007F003F4000680
        000003F001E4000F80
        000003E001E4001FC0
        000003C001E0001FE0
        000003C000C0001FE0
        0000038000000000C0
        000007000000000000
        000006000000000002
        000006000000000000
        000004000000000000
        000000000000000000
        """.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>true si la celda es tierra; fuera de la rejilla, mar.</summary>
    public static bool IsLand(int column, int row)
    {
        if (column is < 0 or >= Columns || row is < 0 or >= Rows) return false;

        var digit = Convert.ToInt32(Mask[row][column / 4].ToString(), 16);
        return ((digit >> (3 - column % 4)) & 1) == 1;
    }

    /// <summary>Celda de la rejilla (5° por celda, fila 0 = 90°N, columna 0 = 180°O) que contiene la coordenada.</summary>
    public static (int Column, int Row) CellOf(double latitude, double longitude) =>
        (Math.Clamp((int)Math.Floor((longitude + 180) / 5), 0, Columns - 1),
         Math.Clamp((int)Math.Floor((90 - latitude) / 5), 0, Rows - 1));

    /// <summary>Celdas de tierra a menos de <paramref name="radiusDegrees"/> de la coordenada (la "región" que se ilumina).</summary>
    public static IEnumerable<(int Column, int Row)> NearLand(double latitude, double longitude, double radiusDegrees)
    {
        foreach (var (column, row) in LandCells())
        {
            var dLat = 87.5 - row * 5 - latitude;
            var dLon = Math.Abs(column * 5 - 177.5 - longitude);
            if (dLon > 180) dLon = 360 - dLon; // cruza el antimeridiano
            dLon *= Math.Cos((87.5 - row * 5) * Math.PI / 180);
            if (Math.Sqrt(dLat * dLat + dLon * dLon) <= radiusDegrees) yield return (column, row);
        }
    }

    public static IEnumerable<(int Column, int Row)> LandCells()
    {
        for (var row = 0; row < Rows; row++)
            for (var column = 0; column < Columns; column++)
                if (IsLand(column, row)) yield return (column, row);
    }
}
