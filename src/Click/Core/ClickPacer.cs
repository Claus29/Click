using System;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Decide en qué momento toca hacer clic. No sabe nada de pantallas ni de ratones:
    /// recibe la hora y lo que se acaba de leer.
    /// </summary>
    public sealed class ClickPacer
    {
        /// <summary>Lecturas seguidas con el color antes de darlo por bueno.</summary>
        public const int Confirmations = 2;

        public int IntervalMs { get; set; } = 100;
        public int InitialDelayMs { get; set; }

        /// <summary>0 = sin límite.</summary>
        public int MaxClicks { get; set; }

        public int Clicks { get; private set; }
        public bool ColorConfirmed => _streak >= Confirmations;
        public bool LimitReached => MaxClicks > 0 && Clicks >= MaxClicks;

        private int _streak;
        private bool _armed;
        private double _next;

        /// <summary>
        /// Se llama después de cada lectura. Devuelve true si hay que hacer clic ahora mismo.
        /// Una sola lectura sin el color basta para parar.
        /// </summary>
        public bool Step(double nowMs, bool colorPresent, bool allowed)
        {
            if (!colorPresent)
            {
                _streak = 0;
                _armed = false;
                return false;
            }

            if (_streak < Confirmations) _streak++;

            if (!ColorConfirmed || !allowed)
            {
                _armed = false;
                return false;
            }

            if (!_armed)
            {
                _armed = true;
                _next = nowMs + InitialDelayMs;
            }

            if (LimitReached || nowMs < _next) return false;

            Clicks++;
            // Mantiene el ritmo medio, pero sin ráfagas para recuperar un retraso.
            _next = Math.Max(_next + IntervalMs, nowMs + IntervalMs / 2.0);
            return true;
        }

        /// <summary>Milisegundos hasta el próximo clic previsto, o null si no hay ninguno.</summary>
        public double? TimeToNext(double nowMs) => _armed && !LimitReached ? Math.Max(0, _next - nowMs) : (double?)null;
    }
}
