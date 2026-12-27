using System;
using System.Drawing;

namespace ClickPorColor.Core
{
    /// <summary>Calcula dónde hay que dejar el cursor después de un clic.</summary>
    public static class CursorReturn
    {
        /// <summary>Lo más que mueve una mano el ratón en lo que dura un clic (unos 20 ms).</summary>
        public const int MaxHandMove = 120;

        /// <param name="origin">Dónde estaba antes del clic.</param>
        /// <param name="target">Dónde lo puso el programa para hacer clic.</param>
        /// <param name="now">Dónde está al terminar: si no es target, alguien lo ha movido.</param>
        public static Point Position(Point origin, Point target, Point now)
        {
            int dx = now.X - target.X, dy = now.Y - target.Y;
            // Un salto grande no es del usuario: algún programa ha recolocado el cursor.
            if (Math.Abs(dx) > MaxHandMove || Math.Abs(dy) > MaxHandMove) return origin;
            return new Point(origin.X + dx, origin.Y + dy);
        }
    }
}
