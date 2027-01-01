using System;
using System.Windows.Forms;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    /// <summary>Coloca los marcos y las asas: por encima de todo, o justo encima de una ventana para que lo que la tape los tape también.</summary>
    internal static class Overlay
    {
        private const uint OnlyOrder = Win32.SWP_NOSIZE | Win32.SWP_NOMOVE | Win32.SWP_NOACTIVATE;

        public static void OnTop(Form overlay)
        {
            if (!IsTopmost(overlay.Handle)) Place(overlay, Win32.HWND_TOPMOST);
        }

        public static void JustAbove(Form overlay, IntPtr window)
        {
            // Lo primero que se ve por encima de la ventana, sin contar los otros marcos.
            IntPtr above = Win32.GetWindow(window, Win32.GW_HWNDPREV);
            while (above != IntPtr.Zero && above != overlay.Handle && (!Win32.IsWindowVisible(above) || Control.FromHandle(above) is ZoneFrame || Control.FromHandle(above) is ZoneGrip))
                above = Win32.GetWindow(above, Win32.GW_HWNDPREV);
            if (above == overlay.Handle) return;

            bool topmost = IsTopmost(window);
            if (above == IntPtr.Zero || IsTopmost(above) && !topmost)
            {
                // Encima solo quedan las que están siempre visibles: pasar por ese grupo y salir la deja la primera de las normales.
                Place(overlay, Win32.HWND_TOPMOST);
                if (!topmost) Place(overlay, Win32.HWND_NOTOPMOST);
                return;
            }
            if (!topmost && IsTopmost(overlay.Handle)) Place(overlay, Win32.HWND_NOTOPMOST);
            Place(overlay, above);
        }

        private static void Place(Form overlay, IntPtr after) => Win32.SetWindowPos(overlay.Handle, after, 0, 0, 0, 0, OnlyOrder);

        private static bool IsTopmost(IntPtr hwnd) => (Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE) & Win32.WS_EX_TOPMOST) != 0;
    }
}
