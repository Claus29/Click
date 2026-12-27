using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ClickPorColor.Native
{
    /// <summary>
    /// Escucha los botones que pulsa el usuario. Preguntar a Windows no basta: si pulsa durante un clic
    /// del programa, al soltar el nuestro Windows da también el suyo por soltado.
    /// Hay que crearla en el hilo de la ventana.
    /// </summary>
    internal sealed class MouseListener : NativeWindow, IDisposable
    {
        /// <summary>Marca de los clics del programa, para no confundirlos con los del usuario.</summary>
        public const int OwnClicks = 0x436C6B31;

        // Si Windows no nos avisó de que se soltó un botón, no hay que esperar para siempre.
        private const int ForgetMs = 30000;

        private static readonly IntPtr MessageOnly = new IntPtr(-3);
        private static readonly int HeaderSize = Marshal.SizeOf(typeof(Win32.RAWINPUTHEADER));
        private static readonly int InputSize = Marshal.SizeOf(typeof(Win32.RAWINPUTMOUSE));

        // Un bit por botón, según su código de Windows (1 izquierdo, 2 derecho, 4 central, 5 y 6 laterales).
        private volatile int _held;
        private int _pressed;
        private readonly Stopwatch _sinceEvent = Stopwatch.StartNew();
        private long _lastEvent;

        public MouseListener()
        {
            CreateHandle(new CreateParams { Parent = MessageOnly });
            var device = new Win32.RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = Win32.RIDEV_INPUTSINK, Target = Handle };
            Win32.RegisterRawInputDevices(new[] { device }, 1, Marshal.SizeOf(typeof(Win32.RAWINPUTDEVICE)));
        }

        /// <summary>true si el usuario tiene un botón pulsado, o lo ha pulsado desde la última pregunta.</summary>
        /// <param name="except">Código del botón que no cuenta (el de permiso), o 0.</param>
        public bool TakeActivity(int except)
        {
            int buttons = Interlocked.Exchange(ref _pressed, 0);
            if (_sinceEvent.ElapsedMilliseconds - Interlocked.Read(ref _lastEvent) < ForgetMs) buttons |= _held;
            return (except <= 6 ? buttons & ~(1 << except) : buttons) != 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_INPUT) Read(m.LParam);
            base.WndProc(ref m);
        }

        private void Read(IntPtr handle)
        {
            int size = InputSize;
            if (Win32.GetRawInputData(handle, Win32.RID_INPUT, out Win32.RAWINPUTMOUSE input, ref size, HeaderSize) <= 0) return;
            if (input.Header.Type != 0 || input.ExtraInformation == OwnClicks || input.ButtonFlags == 0) return;

            Interlocked.Exchange(ref _lastEvent, _sinceEvent.ElapsedMilliseconds);
            Track(input.ButtonFlags, 0x01, 0x02, 1);
            Track(input.ButtonFlags, 0x04, 0x08, 2);
            Track(input.ButtonFlags, 0x10, 0x20, 4);
            Track(input.ButtonFlags, 0x40, 0x80, input.ButtonData == 1 ? 5 : 6);
        }

        private void Track(int flags, int down, int up, int button)
        {
            int bit = 1 << button;
            if ((flags & down) != 0)
            {
                _held |= bit;
                Interlocked.Exchange(ref _pressed, _pressed | bit);
            }
            if ((flags & up) != 0) _held &= ~bit;
        }

        public void Dispose() => DestroyHandle();
    }
}
