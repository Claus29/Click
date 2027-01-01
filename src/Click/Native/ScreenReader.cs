using System;
using System.Drawing;

namespace ClickPorColor.Native
{
    /// <summary>Captura un rectángulo de la pantalla. Reutiliza la memoria entre lecturas.</summary>
    internal sealed class ScreenReader : IPixels, IDisposable
    {
        private readonly PixelBuffer _buffer = new PixelBuffer();
        private Point _origin;

        public bool Read(Rectangle area)
        {
            if (!_buffer.Resize(area.Size)) return false;

            IntPtr screen = Win32.GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return false;
            try
            {
                if (!Win32.BitBlt(_buffer.Dc, 0, 0, area.Width, area.Height, screen, area.X, area.Y, Win32.SRCCOPY)) return false;
            }
            finally
            {
                Win32.ReleaseDC(IntPtr.Zero, screen);
            }
            Win32.GdiFlush();
            _origin = area.Location;
            return true;
        }

        /// <summary>Copia los píxeles de una parte de lo capturado. area va en coordenadas de pantalla.</summary>
        public void CopyTo(int[] pixels, Rectangle area)
        {
            for (int y = 0; y < area.Height; y++)
                _buffer.CopyRow(area.X - _origin.X, area.Y - _origin.Y + y, pixels, y * area.Width, area.Width);
        }

        public void Dispose() => _buffer.Dispose();
    }
}
