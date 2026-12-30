using System;
using System.Drawing;
using System.Linq;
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

        public static void MoveTo(Point p) => Win32.SetCursorPos(p.X, p.Y);

        // Izquierdo, derecho, central y los dos laterales.
        private static readonly int[] Buttons = { 0x01, 0x02, 0x04, 0x05, 0x06 };

        /// <summary>
        /// true si el usuario tiene pulsado algún botón (el programa siempre suelta los suyos).
        /// No cuenta el que se use como tecla de permiso.
        /// </summary>
        public static bool IsButtonHeld(int except) => Buttons.Any(b => b != except && IsDown(b));

        private static bool IsDown(int button) => (Win32.GetAsyncKeyState(button) & 0x8000) != 0;

        /// <summary>
        /// Hace clic. phaseMs es lo que dura cada fase del clic (ver ClickTiming).
        /// Con goBack, el cursor vuelve a origin, más lo que lo haya movido el usuario mientras tanto.
        /// </summary>
        /// <param name="left">Dónde ha quedado el cursor.</param>
        /// <param name="handMoved">true si el usuario movió el ratón durante el clic.</param>
        public static bool Click(Point origin, Point? moveTo, bool right, bool twice, int phaseMs, bool goBack, out Point left, out bool handMoved)
        {
            Size early = Size.Empty;
            if (moveTo is Point p && Position != p)
            {
                MoveTo(p);
                Thread.Sleep(phaseMs);
                early = CursorReturn.HandMove(p, Position);
            }

            // Con los botones intercambiados en Windows (zurdos), SendInput también los intercambia.
            if (Win32.GetSystemMetrics(Win32.SM_SWAPBUTTON) != 0) right = !right;
            uint down = right ? Win32.MOUSEEVENTF_RIGHTDOWN : Win32.MOUSEEVENTF_LEFTDOWN;
            uint up = right ? Win32.MOUSEEVENTF_RIGHTUP : Win32.MOUSEEVENTF_LEFTUP;

            bool ok = true;
            for (int i = 0; i < (twice ? 2 : 1); i++)
            {
                if (i > 0) Thread.Sleep(phaseMs);
                // Si algo ha movido el cursor en la espera, el clic caería en otra ventana: antes que eso, no se hace.
                if (moveTo is Point target && !Reach(target))
                {
                    ok = false;
                    break;
                }
                ok &= Send(down);
                Thread.Sleep(phaseMs);
                ok &= Send(up);
            }

            // Que el programa atienda el clic con el cursor todavía encima.
            if (goBack && moveTo != null) Thread.Sleep(phaseMs);
            left = Position;
            Size move = early + CursorReturn.HandMove(moveTo ?? origin, left);
            handMoved = !move.IsEmpty;
            if (goBack && moveTo != null)
            {
                left = origin + move;
                MoveTo(left);
            }
            return ok;
        }

        /// <summary>
        /// Manda un movimiento de cero píxeles. Windows solo deja cambiar la ventana activa al programa que ha
        /// generado la última entrada.
        /// </summary>
        public static void Nudge() => Send(0);

        // Con la pantalla ampliada, Windows puede redondear la posición.
        private static bool IsAt(Point p)
        {
            Point now = Position;
            return Math.Abs(now.X - p.X) <= 2 && Math.Abs(now.Y - p.Y) <= 2;
        }

        /// <summary>Se asegura de que el cursor está en un punto. false si otro programa no lo suelta.</summary>
        private static bool Reach(Point p)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                if (IsAt(p)) return true;
                if (attempt > 0) Thread.Sleep(2);
                MoveTo(p);
            }
            return IsAt(p);
        }

        private static bool Send(uint flags)
        {
            var input = new Win32.INPUT { type = 0 };
            input.mi.dwFlags = flags;
            input.mi.dwExtraInfo = new IntPtr(InputListener.OwnClicks);
            return Win32.SendInput(1, new[] { input }, Marshal.SizeOf(typeof(Win32.INPUT))) == 1;
        }
    }
}
