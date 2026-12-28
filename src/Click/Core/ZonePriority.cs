using System;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Decide qué zona toca pulsar. Las zonas van por orden: mientras una anterior tenga el color,
    /// las siguientes esperan.
    /// </summary>
    public sealed class ZonePriority
    {
        /// <summary>Lecturas seguidas iguales antes de dar por bueno que el color está, o que se ha ido.</summary>
        public const int Confirmations = 2;

        public const int None = -1;

        private readonly int[] _with, _without;

        public int Zones => _with.Length;

        public ZonePriority(int zones)
        {
            _with = new int[zones];
            _without = new int[zones];
        }

        /// <summary>Recibe si cada zona tiene el color en esta lectura. Devuelve el índice de la que toca, o None.</summary>
        public int Observe(bool[] present)
        {
            for (int i = 0; i < present.Length; i++)
            {
                _with[i] = present[i] ? Math.Min(Confirmations, _with[i] + 1) : 0;
                _without[i] = present[i] ? 0 : Math.Min(Confirmations, _without[i] + 1);
            }
            for (int i = 0; i < present.Length; i++)
            {
                if (_with[i] >= Confirmations) return i;
                // Zona dudosa (acaba de cambiar): ni se pulsa ni se cede el turno a la siguiente.
                if (_without[i] < Confirmations) return None;
            }
            return None;
        }
    }
}
