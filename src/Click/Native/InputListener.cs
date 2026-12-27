using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ClickPorColor.Native
{
    /// <summary>
    /// Escucha los botones del ratón que pulsa el usuario y cuándo toca el teclado.
    /// Para los botones no basta con preguntar a Windows: si pulsa durante un clic del programa,
    /// al soltar el nuestro Windows da también el suyo por soltado.
    /// Del teclado solo se anota la hora, nunca qué tecla es. Hay que crearla en el hilo de la ventana.
    /// </summary>
    internal sealed class InputListener : NativeWindow, IDisposable
    {
        /// <summary>Marca de los clics del programa, para no confundirlos con los del usuario.</summary>
        public const int OwnClicks = 0x436C6B31;

        // Si Windows no nos avisó de que se soltó un botón, no hay que esperar para siempre.
        private const int ForgetMs = 30000;

        private static readonly IntPtr MessageOnly = new IntPtr(-3);
        private static readonly int HeaderSize = Marshal.SizeOf(typeof(Win32.RAWINPUTHEADER));
        private static readonly int InputSize = Marshal.SizeOf(typeof(Win32.RAWINPUT));

        // Un bit por botón, según su código de Windows (1 izquierdo, 2 derecho, 4 central, 5 y 6 laterales).
        private volatile int _held;
        private int _pressed;
        private readonly Stopwatch _sinceEvent = Stopwatch.StartNew();
        private long _lastEvent;
        private long _lastKey = long.MinValue / 2;
        private volatile int[] _ignoredKeys = new int[0];

        public InputListener()
        {
            CreateHandle(new CreateParams { Parent = MessageOnly });
            var devices = new[] { Device(2), Device(6) }; // ratón y teclado
            Win32.RegisterRawInputDevices(devices, (uint)devices.Length, Marshal.SizeOf(typeof(Win32.RAWINPUTDEVICE)));
        }

        private Win32.RAWINPUTDEVICE Device(ushort usage) =>
            new Win32.RAWINPUTDEVICE { UsagePage = 1, Usage = usage, Flags = Win32.RIDEV_INPUTSINK, Target = Handle };

        /// <summary>Teclas que manejan este programa: tocarlas no es escribir.</summary>
        public void IgnoreKeys(params int[] keys) => _ignoredKeys = keys;

        /// <summary>Tiempo que lleva el usuario sin tocar el teclado.</summary>
        public long KeyboardIdleMs => _sinceEvent.ElapsedMilliseconds - Interlocked.Read(ref _lastKey);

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
            if (Win32.GetRawInputData(handle, Win32.RID_INPUT, out Win32.RAWINPUT input, ref size, HeaderSize) <= 0) return;
            if (input.Header.Type == Win32.RIM_TYPEKEYBOARD)
            {
                if (Array.IndexOf(_ignoredKeys, input.Data.Keyboard.VKey) < 0)
                    Interlocked.Exchange(ref _lastKey, _sinceEvent.ElapsedMilliseconds);
            }
            else if (input.Header.Type == Win32.RIM_TYPEMOUSE)
            {
                ReadButtons(input.Data.Mouse);
            }
        }

        private void ReadButtons(Win32.RAWMOUSE mouse)
        {
            if (mouse.ExtraInformation == OwnClicks || mouse.ButtonFlags == 0) return;
            Interlocked.Exchange(ref _lastEvent, _sinceEvent.ElapsedMilliseconds);
            Track(mouse.ButtonFlags, 0x01, 0x02, 1);
            Track(mouse.ButtonFlags, 0x04, 0x08, 2);
            Track(mouse.ButtonFlags, 0x10, 0x20, 4);
            Track(mouse.ButtonFlags, 0x40, 0x80, mouse.ButtonData == 1 ? 5 : 6);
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
