using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using ClickPorColor.Core;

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

        /// <summary>true si el usuario tiene pulsado el botón izquierdo o el derecho (el programa siempre suelta los suyos).</summary>
        public static bool ButtonHeld => IsDown(0x01) || IsDown(0x02);

        private static bool IsDown(int button) => (Win32.GetAsyncKeyState(button) & 0x8000) != 0;

        /// <summary>
        /// Hace clic. holdMs es el tiempo con el botón pulsado: muchos juegos ignoran un clic instantáneo.
        /// Con goBack, el cursor vuelve a donde estaba, más lo que lo haya movido el usuario mientras tanto.
        /// </summary>
        public static bool Click(Point? moveTo, bool right, bool twice, int holdMs, bool goBack)
        {
            Point origin = Position;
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

            if (goBack && moveTo is Point target)
            {
                // Un respiro para que el programa atienda el clic con el cursor todavía encima.
                Thread.Sleep(Math.Min(holdMs, 8));
                Point back = CursorReturn.Position(origin, target, Position);
                Win32.SetCursorPos(back.X, back.Y);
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
