using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClickPorColor.Native
{
    /// <summary>Una imagen ya leída de la que se copian trozos. area va en coordenadas de pantalla.</summary>
    internal interface IPixels
    {
        void CopyTo(int[] pixels, Rectangle area);
    }

    /// <summary>Memoria donde Windows dibuja. Se reutiliza mientras no cambie el tamaño.</summary>
    internal sealed class PixelBuffer : IDisposable
    {
        private IntPtr _dc, _bitmap, _oldBitmap, _bits;
        private Size _size;

        public IntPtr Dc => _dc;

        /// <summary>true si no hay nada dibujado. Mira uno de cada pocos píxeles, que basta y es mucho más rápido.</summary>
        public bool IsBlack()
        {
            const int step = 7;
            var row = new int[_size.Width];
            for (int y = 0; y < _size.Height; y += step)
            {
                CopyRow(0, y, row, 0, row.Length);
                for (int x = 0; x < row.Length; x += step)
                    if ((row[x] & 0xFFFFFF) != 0) return false;
            }
            return true;
        }

        /// <summary>Copia un trozo de una fila.</summary>
        public void CopyRow(int x, int y, int[] pixels, int at, int count) =>
            Marshal.Copy(new IntPtr(_bits.ToInt64() + ((long)y * _size.Width + x) * sizeof(int)), pixels, at, count);

        public bool Resize(Size size)
        {
            if (size == _size) return true;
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
