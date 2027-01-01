using System;
using System.Drawing;
using ClickPorColor.Core;

namespace ClickPorColor.Native
{
    /// <summary>Le pide a Windows la imagen de una ventana, aunque otra la tape. Minimizada no se puede: no se dibuja.</summary>
    internal sealed class WindowReader : IPixels, IDisposable
    {
        private readonly PixelBuffer _buffer = new PixelBuffer();
        private WindowMap _map;
        private int[] _row = new int[0];
        // Según cómo dibuje cada programa, solo funciona una de las dos formas de pedir la imagen.
        private bool _copyFirst;

        /// <summary>Lo que ocupaba la ventana en la pantalla al leerla.</summary>
        public Rectangle Area { get; private set; }
        /// <summary>true si ha salido todo en negro: el programa no se deja leer, o no está dibujando nada.</summary>
        public bool IsBlack { get; private set; }

        public bool Read(IntPtr hwnd)
        {
            if (!Windows.TryGetArea(hwnd, out Rectangle area)) return false;
            using (new WindowScale(hwnd))
            {
                if (!Windows.TryGetArea(hwnd, out Rectangle own) || own.Width <= 0 || own.Height <= 0) return false;
                if (!_buffer.Resize(own.Size)) return false;
                IsBlack = !Draw(hwnd, own.Size, _copyFirst);
                if (IsBlack && Draw(hwnd, own.Size, !_copyFirst))
                {
                    IsBlack = false;
                    _copyFirst = !_copyFirst;
                }
                // La imagen empieza en la esquina de la ventana.
                _map = new WindowMap(area, new Rectangle(Point.Empty, own.Size));
            }
            Area = area;
            return true;
        }

        /// <summary>Trae la imagen. false si sale en negro.</summary>
        /// <param name="copy">Copiar lo que la ventana ya tiene dibujado, en vez de pedirle a Windows que la pinte.</param>
        private bool Draw(IntPtr hwnd, Size size, bool copy)
        {
            Win32.PatBlt(_buffer.Dc, 0, 0, size.Width, size.Height, Win32.BLACKNESS);
            if (copy)
            {
                IntPtr dc = Win32.GetWindowDC(hwnd);
                if (dc == IntPtr.Zero) return false;
                Win32.BitBlt(_buffer.Dc, 0, 0, size.Width, size.Height, dc, 0, 0, Win32.SRCCOPY);
                Win32.ReleaseDC(hwnd, dc);
            }
            else if (!Win32.PrintWindow(hwnd, _buffer.Dc, Win32.PW_RENDERFULLCONTENT))
            {
                Win32.PrintWindow(hwnd, _buffer.Dc, 0);
            }
            Win32.GdiFlush();
            return !_buffer.IsBlack();
        }

        /// <summary>Copia una parte, que tiene que estar dentro de Area.</summary>
        public void CopyTo(int[] pixels, Rectangle area)
        {
            Point start = _map.ToOwn(area.Location);
            if (!_map.SameSize && _row.Length < area.Width) _row = new int[area.Width];
            for (int y = 0; y < area.Height; y++)
            {
                if (_map.SameSize)
                {
                    _buffer.CopyRow(start.X, start.Y + y, pixels, y * area.Width, area.Width);
                    continue;
                }
                int row = _map.ToOwn(new Point(area.X, area.Y + y)).Y, last = _map.ToOwn(new Point(area.Right - 1, area.Y)).X;
                if (_row.Length < last - start.X + 1) _row = new int[last - start.X + 1];
                _buffer.CopyRow(start.X, row, _row, 0, last - start.X + 1);
                for (int x = 0; x < area.Width; x++)
                    pixels[y * area.Width + x] = _row[_map.ToOwn(new Point(area.X + x, area.Y)).X - start.X];
            }
        }

        public void Dispose() => _buffer.Dispose();
    }

    /// <summary>Mientras existe, este hilo mide la pantalla igual que una ventana de otro programa.</summary>
    internal sealed class WindowScale : IDisposable
    {
        private readonly IntPtr _before;

        public WindowScale(IntPtr hwnd)
        {
            try { _before = Win32.SetThreadDpiAwarenessContext(Win32.GetWindowDpiAwarenessContext(hwnd)); }
            catch (EntryPointNotFoundException) { } // los primeros Windows 10 no lo tienen
        }

        public void Dispose()
        {
            if (_before != IntPtr.Zero) Win32.SetThreadDpiAwarenessContext(_before);
        }
    }
}
