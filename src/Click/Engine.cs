using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.Native;

namespace ClickPorColor
{
    internal enum EngineState { Stopped, Waiting, WaitingKey, WaitingMouse, WaitingKeyboard, Clicking }

    /// <summary>Copia de la configuración que usa el motor. No cambia una vez creada.</summary>
    internal sealed class EngineConfig
    {
        public readonly Profile Profile;
        /// <summary>Los colores de cada zona.</summary>
        public readonly int[][] Colors;
        public readonly int ToggleKey, StopKey;
        /// <summary>Mientras se pulsa alguna, el usuario está tocando las zonas y no se hace clic.</summary>
        public readonly int[] AdjustKeys;

        public EngineConfig(Profile profile, int toggleKey, int stopKey, params int[] adjustKeys)
        {
            Profile = profile.Copy(profile.Name);
            ToggleKey = toggleKey;
            StopKey = stopKey;
            AdjustKeys = adjustKeys.Where(k => k != 0).ToArray();
            Colors = Profile.Zones.Select(z => z.Colors.Select(c =>
            {
                ColorMatch.TryParse(c, out int rgb);
                return rgb;
            }).ToArray()).ToArray();
        }
    }

    /// <summary>Lo último que se vio en una zona.</summary>
    internal sealed class ZoneStatus
    {
        public string? Problem;
        public double Fraction;
        public bool ColorPresent;
        /// <summary>Dónde está ahora la zona (puede haberse movido con su ventana). Vacío si no se puede leer.</summary>
        public Rectangle Area;
        public Point Offset;
        public int[]? Preview;
        public Size PreviewSize;
    }

    /// <summary>Lo último que vio e hizo el motor, para mostrarlo en la ventana.</summary>
    internal sealed class EngineStatus
    {
        /// <summary>Los ajustes con los que se ha leído.</summary>
        public EngineConfig? Config;
        public EngineState State;
        /// <summary>Zona que toca pulsar (0 = la primera), o ZonePriority.None.</summary>
        public int ActiveZone = ZonePriority.None;
        public string? Problem;
        public int Clicks;
        /// <summary>La ventana elegida y lo que ocupa, si se trabaja solo en una y se puede leer.</summary>
        public IntPtr Window;
        public Rectangle WindowArea;
        /// <summary>Por el mismo orden que las del perfil.</summary>
        public ZoneStatus[] Zones = new ZoneStatus[0];
    }

    /// <summary>
    /// Vigila las zonas en un hilo propio. Siempre lee, para enseñar el color en vivo,
    /// pero solo hace clic entre Start y Stop.
    /// </summary>
    internal sealed class Engine : IDisposable
    {
        private const int RunningPollMs = 20;
        private const int IdlePollMs = 100;
        // Parado, leer la ventana elegida solo sirve para enseñar el color, y cuesta más que leer la pantalla.
        private const int IdleInsideMs = 250;
        private const int PreviewEveryMs = 90;
        // Con más espera que esta entre un clic y otro, la ventana del usuario se devuelve también entre medias.
        private const int LongWaitMs = 1500;
        // Si el usuario acaba de tocar un botón o Alt, la ventana que aparezca es la que ha elegido él.
        private const int ChoiceMs = 1000;
        // Alt y las dos teclas de Windows: con ellas se cambia de ventana.
        private static readonly int[] SwitchKeys = { 0x12, 0x5B, 0x5C };
        private const int MaxPreviewSide = 240;

        private readonly Thread _thread;
        private readonly InputListener _listener = new InputListener();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly object _lock = new object();
        private volatile EngineConfig _config;
        private volatile EngineStatus _status = new EngineStatus();
        private volatile bool _disposed;
        private volatile bool _running;
        private volatile string? _stopReason;
        private ClickPacer _pacer = new ClickPacer();
        private ZonePriority _priority = new ZonePriority(0);
        private readonly List<ZoneWatcher> _watchers = new List<ZoneWatcher>();
        private readonly ScreenReader _together = new ScreenReader();
        private volatile int _previewZone;
        private volatile bool _adjusting;
        private PanicCorner? _corner;
        private HandActivity? _hand;
        private readonly WindowReturn _window = new WindowReturn();
        private double _lastChoice = -ChoiceMs;
        private IntPtr _activeBefore;
        private readonly WindowTracker _chosen = new WindowTracker();
        private readonly WindowReader _inside = new WindowReader();

        public Engine(EngineConfig config)
        {
            _config = config;
            Configure(config);
            _thread = new Thread(Loop) { IsBackground = true, Name = "Vigilante", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }

        public bool Running => _running;
        /// <summary>false si Status es de antes del último Configure.</summary>
        public bool StatusIsCurrent => ReferenceEquals(_status.Config, _config);
        /// <summary>La única zona de la que se prepara imagen para enseñarla.</summary>
        public int PreviewZone { set => _previewZone = value; }
        /// <summary>El usuario está moviendo o desactivando zonas: no se hace ningún clic y se ignoran las asas que las cubren.</summary>
        public bool Adjusting { set => _adjusting = value; }
        public EngineStatus Status => _status;
        /// <summary>Por qué se paró la última vez, si no fue con el botón.</summary>
        public string? StopReason => _stopReason;

        public void Configure(EngineConfig config)
        {
            _config = config;
            int permission = config.Profile.Mode == ClickMode.HoldKey ? config.Profile.HoldKey : config.StopKey;
            _listener.IgnoreKeys(config.ToggleKey, config.StopKey, permission);
        }

        public void Start()
        {
            lock (_lock)
            {
                if (_running) return;
                _corner = new PanicCorner(SystemInformation.VirtualScreen, ScreenCorners(), Mouse.Position);
                _pacer = new ClickPacer();
                _priority = new ZonePriority(_config.Profile.Zones.Count);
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
            _hand = new HandActivity(Mouse.Position, 0);
            double lastPreview = -PreviewEveryMs;
            while (!_disposed)
            {
                double wait = Step(clock, ref lastPreview);
                _wake.WaitOne((int)Math.Max(1, wait));
            }
            foreach (ZoneWatcher watcher in _watchers) watcher.Dispose();
            _together.Dispose();
            _inside.Dispose();
        }

        private double Step(Stopwatch clock, ref double lastPreview)
        {
            EngineConfig config = _config;
            Profile profile = config.Profile;
            List<ZoneArea> zones = profile.Zones;
            ClickPacer pacer = _pacer;
            ZonePriority priority = _priority;
            if (priority.Zones != zones.Count) _priority = priority = new ZonePriority(zones.Count);
            bool running = _running;

            bool background = profile.Background != null;
            if (running) running = !CheckPanic(config, clock.Elapsed.TotalMilliseconds);

            bool preview = clock.Elapsed.TotalMilliseconds - lastPreview >= PreviewEveryMs;
            if (preview) lastPreview = clock.Elapsed.TotalMilliseconds;

            // La tecla se mira también aquí: hay que dejar de hacer clic antes de que aparezcan las asas.
            var status = new EngineStatus { Config = config };
            if (background) status.Window = _chosen.Find(profile.Background!);
            bool adjusting = _adjusting || config.AdjustKeys.Any(IsDown) && CanAdjust(profile, status.Window);
            double readStart = clock.Elapsed.TotalMilliseconds;
            status.Zones = background ? LookInside(config, preview, status) : Look(config, preview, adjusting);
            // Leer una ventana entera puede costar: que no se coma más de la mitad del tiempo.
            double rest = background ? clock.Elapsed.TotalMilliseconds - readStart : 0;
            bool[] present = status.Zones.Select(z => z.ColorPresent).ToArray();

            int permission = profile.Mode == ClickMode.HoldKey ? profile.HoldKey : 0;
            bool buttonHeld = _listener.TakeActivity(permission) | Mouse.IsButtonHeld(permission);
            Point cursor = Mouse.Position, hand = _hand!.Position(cursor);
            _hand.Observe(cursor, buttonHeld, clock.Elapsed.TotalMilliseconds);
            if (running && !background && hand != cursor) Mouse.MoveTo(hand); // no llegó a volver después del último clic

            // En segundo plano se sigue pulsando mientras el usuario trabaja: un botón en su misma ventana no es cambiar a otra.
            bool choosing = buttonHeld && (!background || Native.Windows.RootAt(cursor) != _activeBefore);
            if (choosing || SwitchKeys.Any(k => k != permission && IsDown(k)))
            {
                _window.Forget();
                _lastChoice = clock.Elapsed.TotalMilliseconds;
            }

            bool handBusy = false, typing = false;
            if (running)
            {
                pacer.IntervalMs = profile.IntervalMs;
                pacer.InitialDelayMs = profile.InitialDelayMs;
                pacer.MaxClicks = profile.MaxClicks;

                int active = priority.Observe(present);
                status.ActiveZone = active;
                bool keyOk = profile.Mode == ClickMode.Automatic || IsDown(profile.HoldKey);
                Point? moveTo = null;
                bool blocked = false;
                if (active != ZonePriority.None)
                {
                    moveTo = TargetPoint(profile, zones[active], status.Zones[active]);
                }
                if (active != ZonePriority.None && !background)
                {
                    blocked = !adjusting && Native.Windows.IsOwnAt(moveTo ?? Mouse.Position);
                    if (blocked) status.Problem = "El punto de clic cae sobre la ventana de Click: apártala.";
                    // Mientras el usuario esté usando el ratón, no se le quita de las manos.
                    handBusy = moveTo != null &&
                        (_hand.StillMs(clock.Elapsed.TotalMilliseconds) < profile.StillMs || profile.ReturnMouse && buttonHeld);
                    // Un clic cambiaría de ventana y lo que está escribiendo iría a parar allí.
                    typing = _listener.KeyboardIdleMs < profile.KeyboardStillMs;
                }

                // Las zonas se acaban de leer: el clic nunca usa un color antiguo.
                if (pacer.Step(clock.Elapsed.TotalMilliseconds, active, keyOk && !blocked, handBusy || typing || adjusting) && _running)
                {
                    int phase = ClickTiming.PhaseMs(profile.IntervalMs, profile.DoubleClick);
                    if (background) ClickInside(profile, status, moveTo!.Value, phase, clock);
                    else ClickOnScreen(profile, status, moveTo, phase, clock);
                }

                status.State = active == ZonePriority.None || blocked ? EngineState.Waiting
                    : !keyOk ? EngineState.WaitingKey : typing ? EngineState.WaitingKeyboard
                    : handBusy ? EngineState.WaitingMouse : EngineState.Clicking;
                if (pacer.LimitReached) Stop("Se alcanzó el límite de " + pacer.MaxClicks + " clics.");
            }

            status.Clicks = pacer.Clicks;
            if (!_running)
            {
                status.State = EngineState.Stopped;
                status.ActiveZone = ZonePriority.None;
            }
            _status = status;
            if (background) KeepUserWindow(status.Window, clock.Elapsed.TotalMilliseconds);
            else GiveWindowBack(status.State, pacer.TimeToNext(clock.Elapsed.TotalMilliseconds) ?? 0, clock.Elapsed.TotalMilliseconds);

            if (!_running) return Math.Max(rest, _window.Home != IntPtr.Zero ? RunningPollMs : background ? IdleInsideMs : IdlePollMs);
            if (handBusy || typing || adjusting) return Math.Max(rest, RunningPollMs);
            return Math.Max(rest, Math.Min(RunningPollMs, pacer.TimeToNext(clock.Elapsed.TotalMilliseconds) ?? RunningPollMs));
        }

        private void ClickOnScreen(Profile profile, EngineStatus status, Point? moveTo, int phase, Stopwatch clock)
        {
            Point origin = _hand!.Position(Mouse.Position);
            if (profile.ReturnWindow) _window.BeforeClick(Win32.GetForegroundWindow(), Native.Windows.RootAt(moveTo ?? origin));
            if (!Mouse.Click(origin, moveTo, profile.Button == ClickButton.Right, profile.DoubleClick, phase, profile.ReturnMouse, out Point left, out bool handMoved))
                status.Problem = "Windows ha rechazado el clic.";
            _hand.AfterClick(moveTo ?? origin, left, handMoved, clock.Elapsed.TotalMilliseconds);
            _window.AfterClick(clock.Elapsed.TotalMilliseconds);
            // Si el cursor ha vuelto, lo que haya cambiado de sitio sí es cosa del usuario.
            if (moveTo is Point moved && !profile.ReturnMouse) _corner!.MovedByProgram(moved);
        }

        private void ClickInside(Profile profile, EngineStatus status, Point point, int phase, Stopwatch clock)
        {
            IntPtr active = Win32.GetForegroundWindow();
            if (active != status.Window)
            {
                _window.Forget();
                if (profile.ReturnWindow && clock.Elapsed.TotalMilliseconds - _lastChoice >= ChoiceMs) _window.BeforeClick(active, status.Window);
            }
            if (!BackgroundMouse.Click(status.Window, point, profile.Button == ClickButton.Right, profile.DoubleClick, phase))
                status.Problem = "Windows no deja hacer clic en esa ventana.";
            _window.AfterClick(clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>Un clic en segundo plano no debería cambiar de ventana, pero algún programa se pone delante al recibirlo.</summary>
        private void KeepUserWindow(IntPtr clicked, double nowMs)
        {
            IntPtr active = Win32.GetForegroundWindow();
            _activeBefore = active;
            bool taken = active != IntPtr.Zero && active != _window.Home && Native.Windows.SameProcess(active, clicked);
            if (_window.IsDueInBackground(taken, nowMs)) Native.Windows.Activate(_window.Home);
        }

        /// <summary>
        /// Trabajando en una sola ventana, el usuario usa las demás con normalidad: sus Ctrl y Mayús solo cuentan si está en
        /// esa o en la de Click.
        /// </summary>
        public static bool CanAdjust(Profile profile, IntPtr window)
        {
            if (profile.Background == null) return true;
            IntPtr active = Win32.GetForegroundWindow();
            return active != IntPtr.Zero && (active == window || Native.Windows.IsOwn(active));
        }

        private void GiveWindowBack(EngineState state, double toNextClick, double nowMs)
        {
            bool moreClicks = state == EngineState.Clicking && toNextClick < LongWaitMs;
            bool userWaiting = state != EngineState.Clicking && state != EngineState.Waiting;
            if (_window.IsDue(moreClicks, userWaiting, Win32.GetForegroundWindow(), nowMs)) Native.Windows.Activate(_window.Home);
        }

        private bool CheckPanic(EngineConfig config, double nowMs)
        {
            // Se mira también aquí, por si otro programa se ha quedado con la tecla.
            if (IsDown(config.StopKey))
            {
                Stop("Parada de emergencia.");
                return true;
            }
            // En segundo plano el ratón es solo del usuario: llevarlo a la esquina no es una emergencia.
            if (config.Profile.Background == null && _corner!.Observe(Mouse.Position, nowMs))
            {
                Stop("Parado: ratón en la esquina superior izquierda.");
                return true;
            }
            return false;
        }

        private ZoneStatus[] Look(EngineConfig config, bool refreshPreview, bool adjusting)
        {
            List<ZoneArea> zones = config.Profile.Zones;
            while (_watchers.Count < zones.Count) _watchers.Add(new ZoneWatcher());

            var result = new ZoneStatus[zones.Count];
            var visible = new List<int>();
            for (int i = 0; i < zones.Count; i++)
            {
                result[i] = new ZoneStatus();
                if (_watchers[i].Locate(config.Profile, zones[i], result[i], adjusting)) visible.Add(i);
            }

            Rectangle all = ReadPlan.Together(visible.Select(i => result[i].Area).ToArray());
            ScreenReader? together = !all.IsEmpty && _together.Read(all) ? _together : null;

            int shown = _previewZone;
            ZoneStatus? last = shown >= 0 && shown < _status.Zones.Length ? _status.Zones[shown] : null;
            foreach (int i in visible)
                _watchers[i].Read(together, zones[i], config.Colors[i], result[i], i == shown, refreshPreview ? null : last);
            IgnoreOff(zones, result);
            return result;
        }

        /// <summary>Lee las zonas dentro de la ventana elegida, aunque otra la tape.</summary>
        private ZoneStatus[] LookInside(EngineConfig config, bool refreshPreview, EngineStatus status)
        {
            List<ZoneArea> zones = config.Profile.Zones;
            while (_watchers.Count < zones.Count) _watchers.Add(new ZoneWatcher());
            ZoneStatus[] result = zones.Select(z => new ZoneStatus()).ToArray();

            status.Problem = Native.Windows.WhyNot(status.Window);
            if (status.Problem == null && !_inside.Read(status.Window)) status.Problem = "No se puede leer la ventana elegida.";
            if (status.Problem != null)
            {
                status.Window = IntPtr.Zero;
                return result;
            }
            status.WindowArea = _inside.Area;
            if (_inside.IsBlack) status.Problem = "La ventana elegida sale en negro: no se deja leer en segundo plano.";

            int shown = _previewZone;
            ZoneStatus? last = shown >= 0 && shown < _status.Zones.Length ? _status.Zones[shown] : null;
            for (int i = 0; i < zones.Count; i++)
            {
                if (LocateInside(config.Profile.Background!, status.WindowArea, zones[i], result[i]))
                    _watchers[i].Read(_inside, zones[i], config.Colors[i], result[i], i == shown, refreshPreview ? null : last);
            }
            IgnoreOff(zones, result);
            return result;
        }

        private static bool LocateInside(WindowRef chosen, Rectangle window, ZoneArea zone, ZoneStatus status)
        {
            if (!zone.Exists) return false;
            if (!chosen.SameProgram(zone.Window))
            {
                status.Problem = "No es de la ventana elegida. Márcala en ella con «Cambiar sitio».";
                return false;
            }
            var offset = new Point(window.X - zone.Window!.X, window.Y - zone.Window.Y);
            var area = new Rectangle(zone.X + offset.X, zone.Y + offset.Y, zone.Width, zone.Height);
            if (!window.Contains(area))
            {
                status.Problem = "Se sale de la ventana elegida: ¿ha cambiado de tamaño?";
                return false;
            }
            status.Area = area;
            status.Offset = offset;
            return true;
        }

        private static void IgnoreOff(List<ZoneArea> zones, ZoneStatus[] result)
        {
            for (int i = 0; i < zones.Count; i++)
            {
                if (!zones[i].Off) continue;
                result[i].ColorPresent = false;
                result[i].Problem = null;
            }
        }

        /// <summary>Busca y lee una zona. Guarda entre lecturas la memoria de imagen y la ventana que sigue.</summary>
        private sealed class ZoneWatcher : IDisposable
        {
            private readonly WindowTracker _tracker = new WindowTracker();
            private readonly ScreenReader _own = new ScreenReader();
            private int[] _pixels = new int[0];

            /// <summary>Averigua dónde está ahora la zona. Devuelve false, con el motivo, si no se puede leer.</summary>
            public bool Locate(Profile profile, ZoneArea zone, ZoneStatus status, bool adjusting)
            {
                if (!zone.Exists) return false;
                var area = new Rectangle(zone.X, zone.Y, zone.Width, zone.Height);
                if (profile.FollowWindow && zone.Window != null)
                {
                    if (!_tracker.TryGetOffset(zone.Window, out Point offset))
                    {
                        status.Problem = "Su programa está cerrado o minimizado.";
                        return false;
                    }
                    area.Offset(offset);
                    status.Offset = offset;
                }
                if (!SystemInformation.VirtualScreen.IntersectsWith(area))
                {
                    status.Problem = "Está fuera de la pantalla.";
                    return false;
                }
                status.Area = area;

                // Sin esto podría leer su propia ventana, donde también aparece el color elegido.
                if (!adjusting && CoveredByUs(area))
                {
                    status.Problem = "La tapa la ventana de Click: apártala.";
                    return false;
                }
                return true;
            }

            /// <param name="together">Captura que ya incluye esta zona, o null para leerla aparte.</param>
            /// <param name="last">Lectura anterior de la que se puede aprovechar la imagen, o null.</param>
            public void Read(IPixels? together, ZoneArea zone, int[] colors, ZoneStatus status, bool preview, ZoneStatus? last)
            {
                if (together == null && !_own.Read(status.Area))
                {
                    status.Problem = "No se puede leer la pantalla.";
                    return;
                }
                int count = status.Area.Width * status.Area.Height;
                if (_pixels.Length != count) _pixels = new int[count];
                (together ?? _own).CopyTo(_pixels, status.Area);

                status.Fraction = ColorMatch.Fraction(_pixels, count, colors, zone.Tolerance);
                status.ColorPresent = colors.Length > 0 && status.Fraction * 100 >= zone.MinPercent;

                if (!preview) return;
                if (last?.Preview == null)
                {
                    BuildPreview(_pixels, status.Area.Size, status);
                }
                else
                {
                    status.Preview = last.Preview;
                    status.PreviewSize = last.PreviewSize;
                }
            }

            public void Dispose() => _own.Dispose();
        }

        private static bool CoveredByUs(Rectangle z)
        {
            int right = z.Right - 1, bottom = z.Bottom - 1;
            return Native.Windows.IsOwnAt(new Point(z.X + z.Width / 2, z.Y + z.Height / 2))
                || Native.Windows.IsOwnAt(z.Location) || Native.Windows.IsOwnAt(new Point(right, z.Y))
                || Native.Windows.IsOwnAt(new Point(z.X, bottom)) || Native.Windows.IsOwnAt(new Point(right, bottom));
        }

        private static Point? TargetPoint(Profile profile, ZoneArea zone, ZoneStatus status)
        {
            switch (profile.Target)
            {
                case ClickTarget.Cursor: return null;
                case ClickTarget.ZoneCenter:
                    Rectangle z = status.Area;
                    return new Point(z.X + z.Width / 2, z.Y + z.Height / 2);
                default: return new Point(zone.PointX + status.Offset.X, zone.PointY + status.Offset.Y);
            }
        }

        private static void BuildPreview(int[] pixels, Size size, ZoneStatus status)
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
            _listener.Dispose();
        }
    }
}
