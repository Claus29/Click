using System;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Reparte el tiempo de un clic. Muchos juegos miran el ratón solo una vez por fotograma: hay que darles
    /// tiempo a ver que el cursor llega, que el botón baja y que sube, antes de llevarse el cursor.
    /// </summary>
    public static class ClickTiming
    {
        // Algo más que un fotograma a 30 por segundo.
        private const int MaxPhaseMs = 40;

        /// <summary>
        /// Duración de cada fase (llegar, pulsar y quedarse; con doble clic, también soltar y volver a pulsar).
        /// Siempre sobra una parte del intervalo, para no bajar el ritmo pedido.
        /// </summary>
        public static int PhaseMs(int intervalMs, bool twice) => Math.Min(MaxPhaseMs, intervalMs / (twice ? 6 : 4));
    }
}
