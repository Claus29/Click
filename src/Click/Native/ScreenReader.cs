using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClickPorColor.Native
{
    /// <summary>Captura un rectángulo de la pantalla. Reutiliza la memoria entre lecturas.</summary>
    internal sealed class ScreenReader : IDisposable
    {
        private IntPtr _dc, _bitmap, _oldBitmap, _bits;
        private Size _size;
        private Point _origin;

        public bool Read(Rectangle area)
        {
            if (area.Size != _size && !Resize(area.Size)) return false;

            IntPtr screen = Win32.GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return false;
            try
            {
                if (!Win32.BitBlt(_dc, 0, 0, area.Width, area.Height, screen, area.X, area.Y, Win32.SRCCOPY)) return false;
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
            {
                long start = ((long)(area.Y - _origin.Y + y) * _size.Width + area.X - _origin.X) * sizeof(int);
                Marshal.Copy(new IntPtr(_bits.ToInt64() + start), pixels, y * area.Width, area.Width);
            }
        }

        private bool Resize(Size size)
        {
            Free();
            var info = new Win32.BITMAPINFO
            {
                biSize = 40, biWidth = size.Width, biHeight = -size.Height, // negativo: de arriba abajo
                biPlanes = 1, biBitCount = 32
            };
            _dc = Win32.CreateCompatibleDC(IntPtr.Zero);
            _bitmap = Win32.CreateDIBSection(_dc, ref info, 0, out _bits, IntPtr.Zero, 0);
            if (_bitmap == IntPtr.Zero)
            {
                Free();
                return false;
            }
            _oldBitmap = Win32.SelectObject(_dc, _bitmap);
            _size = size;
            return true;
        }

        private void Free()
        {
            if (_dc != IntPtr.Zero)
            {
                if (_oldBitmap != IntPtr.Zero) Win32.SelectObject(_dc, _oldBitmap);
                Win32.DeleteDC(_dc);
            }
            if (_bitmap != IntPtr.Zero) Win32.DeleteObject(_bitmap);
            _dc = _bitmap = _oldBitmap = _bits = IntPtr.Zero;
            _size = Size.Empty;
        }

        public void Dispose() => Free();
    }
}
