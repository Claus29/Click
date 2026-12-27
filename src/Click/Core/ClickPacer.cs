using System;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Decide en qué momento toca hacer clic. No sabe nada de pantallas ni de ratones:
    /// recibe la hora y la zona que toca pulsar.
    /// </summary>
    public sealed class ClickPacer
    {
        public int IntervalMs { get; set; } = 100;
        public int InitialDelayMs { get; set; }

        /// <summary>0 = sin límite.</summary>
        public int MaxClicks { get; set; }

        public int Clicks { get; private set; }
        public bool LimitReached => MaxClicks > 0 && Clicks >= MaxClicks;

        private int _zone = ZonePriority.None;
        private double _next;

        /// <summary>
        /// Se llama después de cada lectura. Devuelve true si hay que hacer clic ahora mismo.
        /// Al cambiar de zona se empieza de nuevo, con su espera inicial. En pausa no hace clic,
        /// pero no olvida cuándo tocaba el siguiente.
        /// </summary>
        public bool Step(double nowMs, int zone, bool allowed, bool paused = false)
        {
            if (!allowed) zone = ZonePriority.None;
            if (zone != _zone)
            {
                _zone = zone;
                _next = nowMs + InitialDelayMs;
            }
            if (zone == ZonePriority.None || LimitReached || paused || nowMs < _next) return false;

            Clicks++;
            // Mantiene el ritmo medio, pero sin ráfagas para recuperar un retraso.
            _next = nowMs - _next >= IntervalMs ? nowMs + IntervalMs
                : Math.Max(_next + IntervalMs, nowMs + IntervalMs / 2.0);
            return true;
        }

        /// <summary>Milisegundos hasta el próximo clic previsto, o null si no hay ninguno.</summary>
        public double? TimeToNext(double nowMs) =>
            _zone != ZonePriority.None && !LimitReached ? Math.Max(0, _next - nowMs) : (double?)null;
    }
}
