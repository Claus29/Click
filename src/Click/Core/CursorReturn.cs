using System;
using System.Drawing;

namespace ClickPorColor.Core
{
    /// <summary>Distingue si durante un clic movió el ratón el usuario u otro programa.</summary>
    public static class CursorReturn
    {
        /// <summary>Lo más que mueve una mano el ratón en lo que dura un clic (unos 20 ms).</summary>
        public const int MaxHandMove = 120;

        /// <summary>
        /// Lo que ha movido el usuario durante el clic. Un salto grande no es suyo:
        /// algún programa ha recolocado el cursor.
        /// </summary>
        /// <param name="target">Dónde lo puso el programa para hacer clic.</param>
        /// <param name="now">Dónde está al terminar.</param>
        public static Size HandMove(Point target, Point now)
        {
            var move = new Size(now.X - target.X, now.Y - target.Y);
            return Math.Abs(move.Width) > MaxHandMove || Math.Abs(move.Height) > MaxHandMove ? Size.Empty : move;
        }
    }
}
