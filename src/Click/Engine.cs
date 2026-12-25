using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.Native;

namespace ClickPorColor
{
    internal enum EngineState { Stopped, Waiting, WaitingKey, Clicking }

    /// <summary>Copia de la configuración que usa el motor. No cambia una vez creada.</summary>
    internal sealed class EngineConfig
    {
        public readonly Profile Profile;
        public readonly Rectangle Zone;
        public readonly int[] Colors;
        public readonly int StopKey;

        public EngineConfig(Profile profile, int stopKey)
        {
            Profile = profile.Copy(profile.Name);
            Zone = new Rectangle(profile.ZoneX, profile.ZoneY, profile.ZoneWidth, profile.ZoneHeight);
            StopKey = stopKey;
            Colors = Profile.Colors.Select(c =>
            {
                ColorMatch.TryParse(c, out int rgb);
                return rgb;
            }).ToArray();
        }
    }

    /// <summary>Lo último que vio e hizo el motor, para mostrarlo en la ventana.</summary>
    internal sealed class EngineStatus
    {
        public EngineState State;
        public string? Problem;
        public double Fraction;
        public bool ColorPresent;
        public int Clicks;
        /// <summary>Dónde está ahora la zona (puede haberse movido con su ventana). Vacío si no se puede leer.</summary>
        public Rectangle Zone;
        public Point Offset;
        public int[]? Preview;
        public Size PreviewSize;
    }

    /// <summary>
    /// Vigila la zona en un hilo propio. Siempre lee, para enseñar el color en vivo,
    /// pero solo hace clic entre Start y Stop.
    /// </summary>
    internal sealed class Engine : IDisposable
    {
        private const int RunningPollMs = 20;
        private const int IdlePollMs = 100;
        private const int PreviewEveryMs = 90;
        private const int MaxPreviewSide = 240;

        private readonly Thread _thread;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _lock = new object();
        private volatile EngineConfig _config;
        private volatile EngineStatus _status = new EngineStatus();
        private volatile bool _disposed;
        private volatile bool _running;
        private volatile string? _stopReason;
        private ClickPacer _pacer = new ClickPacer();
        private PanicCorner? _corner;

        public Engine(EngineConfig config)
        {
            _config = config;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Vigilante", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        public bool Running => _running;
        public EngineStatus Status => _status;
        /// <summary>Por qué se paró la última vez, si no fue con el botón.</summary>
        public string? StopReason => _stopReason;

        public void Configure(EngineConfig config) => _config = config;

        public void Start()
        {
            lock (_lock)
            {
                if (_running) return;
                _corner = new PanicCorner(SystemInformation.VirtualScreen, ScreenCorners(), Mouse.Position);
                _pacer = new ClickPacer();
                _stopReason = null;
                Win32.timeBeginPeriod(1);
                _running = true;
            }
            _wake.Set();
        }

        public void Stop(string? reason = null)
        {
            lock (_lock)
            {
                if (!_running) return;
                _running = false;
                _stopReason = reason;
                Win32.timeEndPeriod(1);
            }
        }

        public static Point[] ScreenCorners() => Screen.AllScreens.Select(s => s.Bounds.Location).ToArray();

        private void Loop()
        {
            var clock = Stopwatch.StartNew();
            var tracker = new WindowTracker();
            double lastPreview = -PreviewEveryMs;
            using (var reader = new ScreenReader())
            {
                while (!_disposed)
                {
                    double wait = Step(clock, tracker, reader, ref lastPreview);
                    _wake.WaitOne((int)Math.Max(1, wait));
                }
            }
        }

        private double Step(Stopwatch clock, WindowTracker tracker, ScreenReader reader, ref double lastPreview)
        {
            EngineConfig config = _config;
            Profile profile = config.Profile;
            ClickPacer pacer = _pacer;
            bool running = _running;

            if (running) running = !CheckPanic(config, clock.Elapsed.TotalMilliseconds);

            var status = new EngineStatus { Preview = _status.Preview, PreviewSize = _status.PreviewSize };
            bool read = ReadZone(config, tracker, reader, status);
            if (!read)
            {
                status.Preview = null;
            }
            else if (clock.Elapsed.TotalMilliseconds - lastPreview >= PreviewEveryMs)
            {
                lastPreview = clock.Elapsed.TotalMilliseconds;
                BuildPreview(reader.Pixels, config.Zone.Size, status);
            }

            if (running)
            {
                pacer.IntervalMs = profile.IntervalMs;
                pacer.InitialDelayMs = profile.InitialDelayMs;
                pacer.MaxClicks = profile.MaxClicks;

                bool keyOk = profile.Mode == ClickMode.Automatic || IsDown(profile.HoldKey);
                Point? moveTo = TargetPoint(profile, status);
                bool blocked = status.ColorPresent && Native.Windows.IsOwnAt(moveTo ?? Mouse.Position);
                if (blocked) status.Problem = "El punto de clic cae sobre la ventana de Click: apártala.";

                // La lectura de la zona es de este mismo instante: el clic nunca usa un color antiguo.
                if (pacer.Step(clock.Elapsed.TotalMilliseconds, status.ColorPresent, keyOk && !blocked) && _running)
                {
                    int hold = Math.Min(15, profile.IntervalMs / 3);
                    if (!Mouse.Click(moveTo, profile.Button == ClickButton.Right, profile.DoubleClick, hold))
                        status.Problem = "Windows ha rechazado el clic.";
                    if (moveTo is Point moved) _corner!.MovedByProgram(moved);
                }

                status.State = !pacer.ColorConfirmed || blocked ? EngineState.Waiting
                    : keyOk ? EngineState.Clicking : EngineState.WaitingKey;
                if (pacer.LimitReached) Stop("Se alcanzó el límite de " + pacer.MaxClicks + " clics.");
            }

            status.Clicks = pacer.Clicks;
            if (!_running) status.State = EngineState.Stopped;
            _status = status;

            if (!_running) return IdlePollMs;
            return Math.Min(RunningPollMs, pacer.TimeToNext(clock.Elapsed.TotalMilliseconds) ?? RunningPollMs);
        }

        private bool CheckPanic(EngineConfig config, double nowMs)
        {
            // Se mira también aquí, por si otro programa se ha quedado con la tecla.
            if (IsDown(config.StopKey))
            {
                Stop("Parada de emergencia.");
                return true;
            }
            if (_corner!.Observe(Mouse.Position, nowMs))
            {
                Stop("Parado: ratón en la esquina superior izquierda.");
                return true;
            }
            return false;
        }

        private static bool ReadZone(EngineConfig config, WindowTracker tracker, ScreenReader reader, EngineStatus status)
        {
            Profile profile = config.Profile;
            if (!profile.HasZone) return false;

            Rectangle zone = config.Zone;
            if (profile.FollowWindow && profile.Window != null)
            {
                if (!tracker.TryGetOffset(profile.Window, out Point offset))
                {
                    status.Problem = "El programa vigilado está cerrado o minimizado.";
                    return false;
                }
                zone.Offset(offset);
                status.Offset = offset;
            }
            if (!SystemInformation.VirtualScreen.IntersectsWith(zone))
            {
                status.Problem = "La zona está fuera de la pantalla.";
                return false;
            }
            status.Zone = zone;

            // Sin esto podría leer su propia ventana, donde también aparece el color elegido.
            if (CoveredByUs(zone))
            {
                status.Problem = "La ventana de Click tapa la zona: apártala.";
                return false;
            }
            if (!reader.Read(zone))
            {
                status.Problem = "No se puede leer la pantalla.";
                return false;
            }

            status.Fraction = ColorMatch.Fraction(reader.Pixels, reader.Pixels.Length, config.Colors, profile.Tolerance);
            status.ColorPresent = config.Colors.Length > 0 && status.Fraction * 100 >= profile.MinPercent;
            return true;
        }

        private static bool CoveredByUs(Rectangle z)
        {
            int right = z.Right - 1, bottom = z.Bottom - 1;
            return Native.Windows.IsOwnAt(new Point(z.X + z.Width / 2, z.Y + z.Height / 2))
                || Native.Windows.IsOwnAt(z.Location) || Native.Windows.IsOwnAt(new Point(right, z.Y))
                || Native.Windows.IsOwnAt(new Point(z.X, bottom)) || Native.Windows.IsOwnAt(new Point(right, bottom));
        }

        private static Point? TargetPoint(Profile profile, EngineStatus status)
        {
            switch (profile.Target)
            {
                case ClickTarget.Cursor: return null;
                case ClickTarget.ZoneCenter:
                    Rectangle z = status.Zone;
                    return new Point(z.X + z.Width / 2, z.Y + z.Height / 2);
                default: return new Point(profile.PointX + status.Offset.X, profile.PointY + status.Offset.Y);
            }
        }

        private static void BuildPreview(int[] pixels, Size size, EngineStatus status)
        {
            double scale = Math.Max(1, Math.Max(size.Width, size.Height) / (double)MaxPreviewSide);
            int w = Math.Max(1, (int)(size.Width / scale)), h = Math.Max(1, (int)(size.Height / scale));
            var preview = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = Math.Min(size.Height - 1, (int)(y * scale)) * size.Width;
                for (int x = 0; x < w; x++)
                    preview[y * w + x] = pixels[row + Math.Min(size.Width - 1, (int)(x * scale))] | unchecked((int)0xFF000000);
            }
            status.Preview = preview;
            status.PreviewSize = new Size(w, h);
        }

        private static bool IsDown(int key) => (Win32.GetAsyncKeyState(key) & 0x8000) != 0;

        public void Dispose()
        {
            Stop();
            _disposed = true;
            _wake.Set();
            _thread.Join(1000);
        }
    }
}
