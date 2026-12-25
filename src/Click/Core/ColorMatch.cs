using System;
using System.Globalization;

namespace ClickPorColor.Core
{
    /// <summary>Comparación de colores. Los colores son enteros 0xRRGGBB.</summary>
    public static class ColorMatch
    {
        // Distancia al cuadrado entre negro y blanco: el 100 % de tolerancia.
        private const double MaxDistanceSquared = 3.0 * 255 * 255;

        // Con zonas enormes basta una muestra repartida por toda la zona.
        private const int MaxSamples = 40000;

        /// <summary>Parte de los píxeles (0 a 1) que se parece a alguno de los colores.</summary>
        public static double Fraction(int[] pixels, int count, int[] colors, int tolerancePercent)
        {
            if (count <= 0 || colors.Length == 0) return 0;

            double t = tolerancePercent / 100.0;
            int limit = (int)(t * t * MaxDistanceSquared);
            int step = Math.Max(1, count / MaxSamples);
            // Un paso par recorrería siempre las mismas columnas de la imagen.
            if (step > 1 && step % 2 == 0) step++;

            int matches = 0, total = 0;
            for (int i = 0; i < count; i += step)
            {
                total++;
                int p = pixels[i];
                foreach (int c in colors)
                {
                    if (DistanceSquared(p, c) <= limit)
                    {
                        matches++;
                        break;
                    }
                }
            }
            return (double)matches / total;
        }

        private static int DistanceSquared(int a, int b)
        {
            int dr = ((a >> 16) & 255) - ((b >> 16) & 255);
            int dg = ((a >> 8) & 255) - ((b >> 8) & 255);
            int db = (a & 255) - (b & 255);
            return dr * dr + dg * dg + db * db;
        }

        public static string ToHex(int rgb) => "#" + (rgb & 0xFFFFFF).ToString("X6");

        /// <summary>Acepta "#FFD700", "FFD700" y "255, 215, 0".</summary>
        public static bool TryParse(string? text, out int rgb)
        {
            rgb = 0;
            if (text == null) return false;
            text = text.Trim();

            string[] parts = text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 3)
            {
                foreach (string part in parts)
                {
                    if (!byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out byte value)) return false;
                    rgb = (rgb << 8) | value;
                }
                return true;
            }

            if (text.StartsWith("#")) text = text.Substring(1);
            return text.Length == 6 &&
                   int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
        }
    }
}
