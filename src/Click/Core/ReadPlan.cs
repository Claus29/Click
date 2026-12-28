using System.Collections.Generic;
using System.Drawing;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Pedir una imagen de la pantalla a Windows tiene un coste fijo, por pequeña que sea. Con varias zonas
    /// suele ser más rápido pedir una sola que las abarque todas, salvo que estén muy separadas.
    /// </summary>
    public static class ReadPlan
    {
        /// <summary>Píxeles que se leen en lo que cuesta, más o menos, hacer una petición más.</summary>
        private const long RequestCost = 400000;

        /// <summary>El recuadro que conviene leer de una vez, o vacío si es mejor leer cada zona por separado.</summary>
        public static Rectangle Together(IReadOnlyList<Rectangle> areas)
        {
            if (areas.Count < 2) return Rectangle.Empty;
            Rectangle all = areas[0];
            long separate = 0;
            foreach (Rectangle area in areas)
            {
                all = Rectangle.Union(all, area);
                separate += Pixels(area);
            }
            return Pixels(all) - separate <= (areas.Count - 1) * RequestCost ? all : Rectangle.Empty;
        }

        private static long Pixels(Rectangle r) => (long)r.Width * r.Height;
    }
}
