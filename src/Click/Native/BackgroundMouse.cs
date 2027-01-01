using System;
using System.Drawing;
using System.Threading;
using ClickPorColor.Core;

namespace ClickPorColor.Native
{
    /// <summary>Hace clic dentro de una ventana mandándole los avisos directamente: ni mueve el ratón ni la pone delante.</summary>
    internal static class BackgroundMouse
    {
        /// <param name="point">Dónde, en coordenadas de pantalla.</param>
        /// <param name="phaseMs">Lo que dura cada fase del clic (ver ClickTiming).</param>
        /// <returns>false si Windows no deja mandarle avisos a esa ventana.</returns>
        public static bool Click(IntPtr window, Point point, bool right, bool twice, int phaseMs)
        {
            if (!Windows.TryGetArea(window, out Rectangle area)) return false;
            IntPtr target, where, button = new IntPtr(right ? Win32.MK_RBUTTON : Win32.MK_LBUTTON);
            bool doubles;
            using (new WindowScale(window))
            {
                if (!Windows.TryGetArea(window, out Rectangle own)) return false;
                Point p = new WindowMap(area, own).ToOwn(point);
                target = DeepestAt(window, p);
                var client = new Win32.POINT { X = p.X, Y = p.Y };
                Win32.ScreenToClient(target, ref client);
                where = Pack(client.X, client.Y);
                doubles = (Win32.GetClassLong(target, Win32.GCL_STYLE) & Win32.CS_DBLCLKS) != 0;
            }
            uint down = right ? Win32.WM_RBUTTONDOWN : Win32.WM_LBUTTONDOWN, up = right ? Win32.WM_RBUTTONUP : Win32.WM_LBUTTONUP;
            uint again = !doubles ? down : right ? Win32.WM_RBUTTONDBLCLK : Win32.WM_LBUTTONDBLCLK;

            bool ok = Win32.PostMessage(target, Win32.WM_MOUSEMOVE, IntPtr.Zero, where);
            for (int i = 0; ok && i < (twice ? 2 : 1); i++)
            {
                if (i > 0) Thread.Sleep(phaseMs);
                ok = Win32.PostMessage(target, i == 0 ? down : again, button, where);
                Thread.Sleep(phaseMs);
                ok &= Win32.PostMessage(target, up, IntPtr.Zero, where);
            }
            return ok;
        }

        private static IntPtr Pack(int x, int y) => new IntPtr(unchecked((y << 16) | (x & 0xFFFF)));

        /// <summary>El botón, panel o control que recibiría un clic de verdad en ese punto si nada lo tapara.</summary>
        private static IntPtr DeepestAt(IntPtr window, Point p)
        {
            IntPtr child = Win32.GetWindow(window, Win32.GW_CHILD); // de delante atrás
            while (child != IntPtr.Zero)
            {
                if (Win32.IsWindowVisible(child) && Win32.IsWindowEnabled(child) && Windows.TryGetArea(child, out Rectangle area)
                    && area.Contains(p) && !LetsClicksThrough(child, p)) return DeepestAt(child, p);
                child = Win32.GetWindow(child, Win32.GW_HWNDNEXT);
            }
            return window;
        }

        private static bool LetsClicksThrough(IntPtr child, Point p) =>
            Win32.SendMessageTimeout(child, Win32.WM_NCHITTEST, IntPtr.Zero, Pack(p.X, p.Y), Win32.SMTO_ABORTIFHUNG, 50, out IntPtr hit) != IntPtr.Zero
            && unchecked((int)hit.ToInt64()) == Win32.HTTRANSPARENT;
    }
}
