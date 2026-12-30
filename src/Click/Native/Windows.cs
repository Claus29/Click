using System;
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
            if (hwnd == IntPtr.Zero) return false;
            Win32.GetWindowThreadProcessId(hwnd, out uint pid);
            return pid == OwnPid;
        }

        /// <summary>Datos de la ventana que hay en un punto, o null si es el escritorio.</summary>
        public static WindowRef? Describe(Point p)
        {
            IntPtr hwnd = RootAt(p);
            if (hwnd == IntPtr.Zero) return null;
            string cls = ClassOf(hwnd);
            if (cls == "Progman" || cls == "WorkerW" || cls == "#32769") return null;
            if (!Win32.GetWindowRect(hwnd, out Win32.RECT r)) return null;
            return new WindowRef { Process = ProcessOf(hwnd), ClassName = cls, Title = TitleOf(hwnd), X = r.Left, Y = r.Top };
        }

        /// <summary>Busca la ventana guardada; si hay varias del mismo programa prefiere la del mismo título.</summary>
        public static IntPtr Find(WindowRef target)
        {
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

        /// <summary>true si la ventana de ese punto es de administrador y este programa no: Windows descartaría los clics.</summary>
        public static bool IsMorePrivilegedAt(Point p)
        {
            if (IsElevated(Win32.GetCurrentProcess()) != false) return false;
            IntPtr hwnd = RootAt(p);
            if (hwnd == IntPtr.Zero) return false;
            Win32.GetWindowThreadProcessId(hwnd, out uint pid);
            IntPtr process = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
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
            Win32.GetWindowThreadProcessId(hwnd, out uint pid);
            try
            {
                using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName;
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

        /// <summary>false si la ventana está cerrada o minimizada.</summary>
        public bool TryGetOffset(WindowRef target, out Point offset)
        {
            offset = Point.Empty;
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
                if (_sinceSearch.IsRunning && _sinceSearch.ElapsedMilliseconds < 1000) return false;
                _sinceSearch.Restart();
                _hwnd = Windows.Find(target);
                if (_hwnd == IntPtr.Zero) return false;
            }
            if (!Win32.IsWindowVisible(_hwnd) || Win32.IsIconic(_hwnd) || !Win32.GetWindowRect(_hwnd, out Win32.RECT r)) return false;
            offset = new Point(r.Left - target.X, r.Top - target.Y);
            return true;
        }
    }
}
