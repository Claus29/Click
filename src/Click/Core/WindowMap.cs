using System;
using System.Drawing;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Pasa de píxeles de la pantalla a los de la propia ventana. Solo son distintos en los programas antiguos
    /// que Windows agranda porque no entienden la pantalla ampliada.
    /// </summary>
    public struct WindowMap
    {
        private readonly Rectangle _screen, _own;

        /// <param name="screen">Lo que ocupa la ventana en la pantalla.</param>
        /// <param name="own">Lo que la ventana cree que ocupa.</param>
        public WindowMap(Rectangle screen, Rectangle own)
        {
            _screen = screen;
            _own = own;
        }

        public bool SameSize => _screen.Size == _own.Size;

        public Point ToOwn(Point p) => new Point(
            _own.X + Scale(p.X - _screen.X, _own.Width, _screen.Width),
            _own.Y + Scale(p.Y - _screen.Y, _own.Height, _screen.Height));

        private static int Scale(int value, int to, int from) => from == 0 ? value : (int)Math.Floor(value * (double)to / from);
    }
}
