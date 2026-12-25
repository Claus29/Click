using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace ClickPorColor.Native
{
    internal static class Mouse
    {
        public static Point Position
        {
            get
            {
                Win32.GetCursorPos(out Win32.POINT p);
                return new Point(p.X, p.Y);
            }
        }

        /// <summary>Hace clic. holdMs es el tiempo con el botón pulsado: muchos juegos ignoran un clic instantáneo.</summary>
        public static bool Click(Point? moveTo, bool right, bool twice, int holdMs)
        {
            if (moveTo is Point p) Win32.SetCursorPos(p.X, p.Y);

            // Con los botones intercambiados en Windows (zurdos), SendInput también los intercambia.
            if (Win32.GetSystemMetrics(Win32.SM_SWAPBUTTON) != 0) right = !right;
            uint down = right ? Win32.MOUSEEVENTF_RIGHTDOWN : Win32.MOUSEEVENTF_LEFTDOWN;
            uint up = right ? Win32.MOUSEEVENTF_RIGHTUP : Win32.MOUSEEVENTF_LEFTUP;

            bool ok = true;
            for (int i = 0; i < (twice ? 2 : 1); i++)
            {
                ok &= Send(down);
                Thread.Sleep(holdMs);
                ok &= Send(up);
            }
            return ok;
        }

        private static bool Send(uint flags)
        {
            var input = new Win32.INPUT { type = 0 };
            input.mi.dwFlags = flags;
            return Win32.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Win32.INPUT))) == 1;
        }
    }
}
