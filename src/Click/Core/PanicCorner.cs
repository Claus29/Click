using System;
using System.Drawing;
using System.Linq;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Detecta que el usuario lleva el ratón a una esquina superior izquierda.
    /// Como los clics recolocan el cursor continuamente, no basta con mirar dónde está:
    /// se suman los movimientos de la mano, como si nadie lo recolocara. Tras un momento
    /// de calma se vuelve a contar desde donde se ve el cursor.
    /// </summary>
    public sealed class PanicCorner
    {
        private const int Margin = 2;
        private const double CalmMs = 400;

        private readonly Rectangle _desktop;
        private readonly Point[] _corners;
        private Point _seen, _free;
        private double _lastMove = double.NegativeInfinity;

        public PanicCorner(Rectangle desktop, Point[] screenCorners, Point cursor)
        {
            _desktop = desktop;
            _corners = screenCorners.Concat(new[] { desktop.Location }).ToArray();
            _seen = _free = cursor;
        }

        /// <summary>Anota dónde está el cursor ahora. Devuelve true si hay que parar.</summary>
        public bool Observe(Point cursor, double nowMs)
        {
            if (cursor != _seen)
            {
                if (nowMs - _lastMove > CalmMs) _free = _seen;
                _lastMove = nowMs;
            }
            _free = new Point(
                Math.Max(_desktop.Left, Math.Min(_desktop.Right - 1, _free.X + cursor.X - _seen.X)),
                Math.Max(_desktop.Top, Math.Min(_desktop.Bottom - 1, _free.Y + cursor.Y - _seen.Y)));
            _seen = cursor;
            return Contains(cursor, _corners) || Contains(_free, _corners);
        }

        /// <summary>El programa acaba de poner el cursor aquí: no cuenta como movimiento del usuario.</summary>
        public void MovedByProgram(Point cursor) => _seen = cursor;

        public static bool Contains(Point p, Point[] corners) => corners.Any(c =>
            p.X >= c.X && p.Y >= c.Y && p.X <= c.X + Margin && p.Y <= c.Y + Margin);
    }
}
