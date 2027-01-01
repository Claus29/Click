using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using ClickPorColor.Core;

namespace ClickPorColor.Native
{
    internal static class Windows
    {
        private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;

        public static IntPtr RootAt(Point p)
        {
            IntPtr hwnd = Win32.WindowFromPoint(new Win32.POINT { X = p.X, Y = p.Y });
            return hwnd == IntPtr.Zero ? IntPtr.Zero : Win32.GetAncestor(hwnd, Win32.GA_ROOT);
        }

        /// <summary>true si lo que se ve en ese punto es una ventana de este programa.</summary>
        public static bool IsOwnAt(Point p)
        {
            IntPtr hwnd = RootAt(p);
            return hwnd != IntPtr.Zero && IsOwn(hwnd);
        }

        public static bool IsOwn(IntPtr hwnd) => ProcessIdOf(hwnd) == OwnPid;

        public static bool SameProcess(IntPtr a, IntPtr b) => a == b || ProcessIdOf(a) == ProcessIdOf(b);

        private static uint ProcessIdOf(IntPtr hwnd)
        {
            Win32.GetWindowThreadProcessId(hwnd, out uint pid);
            return pid;
        }

        public static bool TryGetArea(IntPtr hwnd, out Rectangle area)
        {
            bool ok = Win32.GetWindowRect(hwnd, out Win32.RECT r);
            area = ok ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
            return ok;
        }

        /// <summary>Por qué no se puede trabajar ahora en la ventana elegida, o null si se puede.</summary>
        public static string? WhyNot(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !Win32.IsWindow(hwnd)) return "La ventana elegida está cerrada.";
            if (Win32.IsIconic(hwnd)) return "La ventana elegida está minimizada: ábrela. Otra puede taparla.";
            if (!Win32.IsWindowVisible(hwnd)) return "La ventana elegida está oculta.";
            return Win32.IsHungAppWindow(hwnd) ? "La ventana elegida no responde." : null;
        }

        /// <summary>Las ventanas abiertas de otros programas, las últimas usadas primero.</summary>
        public static List<WindowRef> Open()
        {
            var found = new List<WindowRef>();
            Win32.EnumWindows((hwnd, _) =>
            {
                if (!Win32.IsWindowVisible(hwnd) || IsOwn(hwnd) || TitleOf(hwnd).Length == 0) return true;
                if ((Win32.GetWindowLong(hwnd, Win32.GWL_EXSTYLE) & Win32.WS_EX_TOOLWINDOW) != 0 || IsCloaked(hwnd)) return true;
                if (Describe(hwnd) is WindowRef window) found.Add(window);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>Windows deja «abiertas» ventanas que no se ven: de otros escritorios o de aplicaciones dormidas.</summary>
        private static bool IsCloaked(IntPtr hwnd) =>
            Win32.DwmGetWindowAttribute(hwnd, Win32.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

        /// <summary>Datos de la ventana que hay en un punto, o null si es el escritorio.</summary>
        public static WindowRef? Describe(Point p)
        {
            IntPtr hwnd = RootAt(p);
            WindowRef? window = hwnd == IntPtr.Zero ? null : Describe(hwnd);
            if (window != null) window.Handle = IntPtr.Zero;
            return window;
        }

        /// <summary>Datos de una ventana, o null si es el escritorio.</summary>
        public static WindowRef? Describe(IntPtr hwnd)
        {
            string cls = ClassOf(hwnd);
            if (cls == "Progman" || cls == "WorkerW" || cls == "#32769") return null;
            if (!Win32.GetWindowRect(hwnd, out Win32.RECT r)) return null;
            return new WindowRef { Process = ProcessOf(hwnd), ClassName = cls, Title = TitleOf(hwnd), X = r.Left, Y = r.Top, Handle = hwnd };
        }

        /// <summary>Busca la ventana guardada; si hay varias del mismo programa prefiere la del mismo título.</summary>
        public static IntPtr Find(WindowRef target)
        {
            if (target.Handle != IntPtr.Zero && Win32.IsWindow(target.Handle) && ProcessOf(target.Handle) == target.Process) return target.Handle;
            IntPtr best = IntPtr.Zero;
            Win32.EnumWindows((hwnd, _) =>
            {
                if (!Win32.IsWindowVisible(hwnd) || ClassOf(hwnd) != target.ClassName || ProcessOf(hwnd) != target.Process) return true;
                if (best == IntPtr.Zero) best = hwnd;
                if (TitleOf(hwnd) != target.Title) return true;
                best = hwnd;
                return false;
            }, IntPtr.Zero);
            return best;
        }

        /// <summary>Pone delante una ventana. Windows puede negarse o tardar: hay que mirar después si lo ha hecho.</summary>
        public static void Activate(IntPtr hwnd)
        {
            if (!Win32.IsWindow(hwnd) || !Win32.IsWindowVisible(hwnd) || Win32.IsIconic(hwnd)) return;
            Mouse.Nudge();
            if (Win32.SetForegroundWindow(hwnd)) return;

            // Unido a la ventana activa, el cambio cuenta como hecho por ella. Si no responde, nos dejaría colgados.
            IntPtr active = Win32.GetForegroundWindow();
            if (active == IntPtr.Zero || Win32.IsHungAppWindow(active) || Win32.IsHungAppWindow(hwnd)) return;
            uint self = Win32.GetCurrentThreadId(), other = Win32.GetWindowThreadProcessId(active, out _);
            if (!Win32.AttachThreadInput(self, other, true)) return;
            try { Win32.SetForegroundWindow(hwnd); }
            finally { Win32.AttachThreadInput(self, other, false); }
        }

        /// <summary>true si la ventana es de administrador y este programa no: Windows descartaría los clics.</summary>
        public static bool IsMorePrivileged(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || IsElevated(Win32.GetCurrentProcess()) != false) return false;
            IntPtr process = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, ProcessIdOf(hwnd));
            if (process == IntPtr.Zero) return false;
            try { return IsElevated(process) ?? true; } // null: ni siquiera deja mirar, señal de más privilegios
            finally { Win32.CloseHandle(process); }
        }

        private static bool? IsElevated(IntPtr process)
        {
            if (!Win32.OpenProcessToken(process, Win32.TOKEN_QUERY, out IntPtr token)) return null;
            try
            {
                return Win32.GetTokenInformation(token, Win32.TokenElevation, out int elevated, 4, out _) ? elevated != 0 : (bool?)null;
            }
            finally { Win32.CloseHandle(token); }
        }

        private static string TitleOf(IntPtr hwnd)
        {
            var text = new StringBuilder(512);
            Win32.GetWindowText(hwnd, text, text.Capacity);
            return text.ToString();
        }

        private static string ClassOf(IntPtr hwnd)
        {
            var text = new StringBuilder(256);
            Win32.GetClassName(hwnd, text, text.Capacity);
            // WinForms y WPF añaden al final un código que cambia en cada arranque.
            string name = text.ToString();
            if (name.StartsWith("WindowsForms10.")) return "WindowsForms10";
            if (name.StartsWith("HwndWrapper[")) return "HwndWrapper";
            return name;
        }

        private static string ProcessOf(IntPtr hwnd)
        {
            try
            {
                using (Process p = Process.GetProcessById((int)ProcessIdOf(hwnd))) return p.ProcessName;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                return ""; // se cerró justo ahora
            }
        }
    }

    /// <summary>Sigue la posición de una ventana y dice cuánto se ha movido desde que se guardó.</summary>
    internal sealed class WindowTracker
    {
        private WindowRef? _target;
        private IntPtr _hwnd;
        private readonly Stopwatch _sinceSearch = new Stopwatch();

        /// <summary>La ventana, o cero si está cerrada.</summary>
        public IntPtr Find(WindowRef target)
        {
            // Buscarla es lento: no se repite porque cambien otros ajustes, y al arrastrar una zona cambian sin parar.
            if (!target.SameWindow(_target))
            {
                _target = target;
                _hwnd = IntPtr.Zero;
                _sinceSearch.Reset();
            }
            if (_hwnd == IntPtr.Zero || !Win32.IsWindow(_hwnd))
            {
                // Recorrer todas las ventanas es caro: una vez por segundo como mucho.
                if (_sinceSearch.IsRunning && _sinceSearch.ElapsedMilliseconds < 1000) return IntPtr.Zero;
                _sinceSearch.Restart();
                _hwnd = Windows.Find(target);
            }
            return _hwnd;
        }

        /// <summary>false si la ventana está cerrada o minimizada.</summary>
        public bool TryGetOffset(WindowRef target, out Point offset)
        {
            offset = Point.Empty;
            IntPtr hwnd = Find(target);
            if (hwnd == IntPtr.Zero || !Win32.IsWindowVisible(hwnd) || Win32.IsIconic(hwnd) || !Windows.TryGetArea(hwnd, out Rectangle area)) return false;
            offset = new Point(area.X - target.X, area.Y - target.Y);
            return true;
        }
    }
}
