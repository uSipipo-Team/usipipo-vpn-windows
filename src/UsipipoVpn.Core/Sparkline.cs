namespace UsipipoVpn.Core;

/// <summary>Convierte una serie de valores en puntos para dibujar una línea (gráfica de tráfico), sin depender de la UI.</summary>
public static class Sparkline
{
    /// <summary>
    /// Puntos (X, Y) que ocupan todo el ancho; Y = 0 es el máximo y Y = height el cero.
    /// <paramref name="max"/> permite compartir escala entre dos series (bajada y subida). Con menos de 2 valores no hay línea.
    /// </summary>
    public static (double X, double Y)[] Points(IReadOnlyList<long> values, double width, double height, long? max = null)
    {
        if (values.Count < 2) return [];

        var top = max ?? values.Max();
        var step = width / (values.Count - 1);
        var points = new (double X, double Y)[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var ratio = top <= 0 ? 0 : Math.Clamp(values[i] / (double)top, 0, 1);
            points[i] = (i * step, height - ratio * height);
        }

        return points;
    }

    /// <summary>Polígono para rellenar bajo la línea: los mismos puntos más dos vértices en la base (derecha e izquierda). Sin línea, sin área.</summary>
    public static (double X, double Y)[] Area((double X, double Y)[] line, double height) =>
        line.Length < 2 ? [] : [.. line, (line[^1].X, height), (line[0].X, height)];
}
