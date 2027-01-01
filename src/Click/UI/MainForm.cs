using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    internal sealed class MainForm : Form
    {
        private const int ToggleHotkey = 1, StopHotkey = 2;

        private readonly string _settingsPath;
        private readonly AppSettings _settings;
        private readonly Engine _engine;
        private readonly List<ZoneFrame> _frames = new List<ZoneFrame>();
        private readonly System.Windows.Forms.Timer _refresh = new System.Windows.Forms.Timer { Interval = 60 };
        private readonly System.Windows.Forms.Timer _saveLater = new System.Windows.Forms.Timer { Interval = 800 };
        private bool _loading;
        private bool _picking;

        // Mover y desactivar zonas con el ratón
        private enum Adjust { None, Move, Switch }
        private const int NoZone = -1, StoppedDelayMs = 300, NoticeMs = 5000;
        private readonly List<ZoneGrip> _grips = new List<ZoneGrip>();
        private readonly Stopwatch _adjustKeyHeld = new Stopwatch(), _sinceNotice = new Stopwatch();
        private Adjust _adjust;
        private int _dragged = NoZone;
        private ZoneArea _dragStart = new ZoneArea();
        private Rectangle _dragStartArea, _dragArea;
        private string _notice = "";

        private readonly Updater _updater = new Updater();
        private readonly System.Windows.Forms.Timer _checkUpdates = new System.Windows.Forms.Timer { Interval = 30 * 60 * 1000 };
        private readonly Button _updateButton = Theme.Button(SearchUpdates);
        private const string SearchUpdates = "Buscar actualizaciones";
        private bool _updateFound, _updating;

        // Estado
        private readonly Panel _banner = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
        private readonly Label _stateText = new Label { AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 15f, FontStyle.Bold), Margin = Padding.Empty };
        private readonly Label _detailText = new Label { AutoSize = true, ForeColor = Color.White, Margin = new Padding(3, 2, 0, 0) };
        private readonly Label _clicksText = new Label { AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Anchor = AnchorStyles.Right, Margin = new Padding(12, 0, 12, 0) };
        private readonly Button _startButton = Theme.Button("Iniciar");

        // Perfil
        private readonly ComboBox _profiles = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Margin = new Padding(0, 4, 8, 3) };

        // Zonas
        private readonly ComboBox _windows = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DropDownWidth = 460, MaxDropDownItems = 15, Margin = new Padding(0, 2, 0, 4) };
        private readonly WindowTracker _chosen = new WindowTracker();
        private readonly ZoneList _zoneList = new ZoneList { Size = new Size(358, 90), Margin = new Padding(0, 0, 0, 4) };
        private readonly Button _addZone = Theme.Button("Añadir zona", true);
        private readonly Button _zoneUp = Theme.Button("Subir"), _zoneDown = Theme.Button("Bajar"), _removeZone = Theme.Button("Quitar");
        private readonly CheckBox _follow = new CheckBox { Text = "Cada zona sigue a la ventana de su programa", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };

        // La zona elegida en la lista
        private readonly Label _zoneTitle = new Label();
        private readonly ZonePanel _zonePanel = new ZonePanel();
        private readonly Button _pickPoint = Theme.Button("Marcar punto"), _testClick = Theme.Button("Probar");
        private readonly Label _pointText = Theme.Label("", true);
        private readonly Button _pickColor = Theme.Button("Añadir color", true);
        private readonly Button _typeColor = Theme.Button("Escribir código");
        private readonly CheckBox _zoneOn = new CheckBox { Text = "Activada", AutoSize = true, Margin = new Padding(8, 9, 0, 0) };
        private readonly FlowLayoutPanel _colors = new FlowLayoutPanel { AutoSize = false, Size = new Size(358, 58), AutoScroll = true, Margin = new Padding(0, 2, 0, 2) };
        private readonly NumericUpDown _tolerance = Number(0, 100);
        private readonly NumericUpDown _minPercent = Number(1, 100);

        // Clic
        private readonly RadioButton _targetPoint = Radio("En el punto de cada zona");
        private readonly RadioButton _targetCenter = Radio("En el centro de cada zona");
        private readonly RadioButton _targetCursor = Radio("Donde esté el ratón");
        private readonly ComboBox _button = Choice(100, "Izquierdo", "Derecho");
        private readonly ComboBox _double = Choice(90, "Simple", "Doble");

        private readonly CheckBox _returnMouse = new CheckBox { Text = "Devolver el ratón a su sitio después de cada clic", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        private readonly CheckBox _returnWindow = new CheckBox { Text = "Al terminar, volver a la ventana que estabas usando", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };

        private readonly NumericUpDown _still = Number(0, Limits.MaxStill), _keyboardStill = Number(0, Limits.MaxStill);

        // Ritmo
        private readonly NumericUpDown _interval = Number(Limits.MinInterval, Limits.MaxInterval);
        private readonly NumericUpDown _delay = Number(0, Limits.MaxInterval);
        private readonly NumericUpDown _maxClicks = Number(0, Limits.MaxClicks);
        private readonly Label _rateText = Theme.Label("", true);

        // Modo y teclas
        private readonly RadioButton _automatic = Radio("Automático: clic mientras esté el color");
        private readonly RadioButton _holdMode = Radio("Con permiso: solo si además mantengo");
        private readonly ComboBox _holdKey = KeyChoice.Combo(KeyChoice.Hold);
        private readonly ComboBox _toggleKey = KeyChoice.Combo(KeyChoice.Global);
        private readonly ComboBox _stopKey = KeyChoice.Combo(KeyChoice.Global);
        private readonly ComboBox _moveKey = KeyChoice.Combo(KeyChoice.Adjust), _offKey = KeyChoice.Combo(KeyChoice.Adjust);
        private string _hotkeyWarning = "";
        private readonly Label _keysWarning = new Label { AutoSize = true, MaximumSize = new Size(340, 0), ForeColor = Theme.Warning, Visible = false, Margin = new Padding(0, 4, 0, 0) };

        private Profile Current => _settings.Current;
        private int SelectedIndex => _zoneList.SelectedIndex;
        private ZoneArea? Selected => SelectedIndex >= 0 && SelectedIndex < Current.Zones.Count ? Current.Zones[SelectedIndex] : null;

        public MainForm(string settingsPath, bool justUpdated)
        {
            _settingsPath = settingsPath;
            _settings = AppSettings.Load(settingsPath);
            _engine = new Engine(NewConfig());

            BuildLayout();
            WireEvents();
            LoadProfileList();
            ShowProfile();
            _refresh.Start();

            if (justUpdated) _updateButton.Text = "Actualizado a " + Updater.Current;
            Shown += async (s, e) =>
            {
                await Updater.DeleteOldVersionAsync();
                await CheckUpdates(false);
            };
            _checkUpdates.Start();
        }

        // ---------- Construcción de la ventana ----------

        private static NumericUpDown Number(int min, int max) => new NumericUpDown
        {
            Minimum = min, Maximum = max, Width = max > Limits.MaxStill ? 84 : max > 1000 ? 62 : 58, Margin = new Padding(0, 3, 4, 3),
            TextAlign = HorizontalAlignment.Right
        };

        private static RadioButton Radio(string text) => new RadioButton { Text = text, AutoSize = true, Padding = new Padding(0, 0, 4, 0), Margin = new Padding(0, 4, 6, 3) };

        private static ComboBox Choice(int width, params string[] items)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = new Padding(0, 3, 12, 3) };
            combo.Items.AddRange(items.Cast<object>().ToArray());
            return combo;
        }

        private void BuildLayout()
        {
            SuspendLayout();
            Text = "Click por color " + Updater.Current;
            Font = new Font("Segoe UI", 9f);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            _startButton.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _startButton.Padding = new Padding(16, 5, 16, 5);
            _startButton.Margin = Padding.Empty;
            _startButton.Anchor = AnchorStyles.Right;
            var bannerGrid = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 1,
                Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10)
            };
            bannerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bannerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bannerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            FlowLayoutPanel stateColumn = Theme.Row(_stateText, _detailText);
            stateColumn.FlowDirection = FlowDirection.TopDown;
            bannerGrid.Controls.Add(stateColumn);
            bannerGrid.Controls.Add(_clicksText);
            bannerGrid.Controls.Add(_startButton);
            _banner.AutoSize = true;
            _banner.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _banner.Controls.Add(bannerGrid);

            Button newProfile = Theme.Button("Nuevo"), rename = Theme.Button("Cambiar nombre"), delete = Theme.Button("Eliminar");
            newProfile.Click += (s, e) => NewProfile();
            rename.Click += (s, e) => RenameProfile();
            delete.Click += (s, e) => DeleteProfile();
            FlowLayoutPanel profileRow = Theme.Row(Theme.Label("Perfil"), _profiles, newProfile, rename, delete);
            _updateButton.Anchor = AnchorStyles.Right;
            _updateButton.Margin = new Padding(0, 3, 0, 3);
            var topRow = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 8)
            };
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            topRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            topRow.Controls.Add(profileRow);
            topRow.Controls.Add(_updateButton);

            Control zones = Theme.Section("1. Zonas: la de más arriba manda",
                Theme.Row(Theme.Label("Ventana"), _windows), _zoneList, Theme.Row(_addZone, _zoneUp, _zoneDown, _removeZone));
            Control zone = Theme.Section(_zoneTitle, _zonePanel,
                Theme.Row(_pickColor, _typeColor, _zoneOn), _colors, Theme.Row(_pickPoint, _testClick, _pointText),
                Theme.Row(Theme.Label("Tolerancia"), _tolerance, Theme.Label("%     Mínimo de la zona"), _minPercent, Theme.Label("%")));
            Control click = Theme.Section("3. Dónde y cómo hace clic",
                _targetPoint, Theme.Row(_targetCenter, _targetCursor), _follow,
                Theme.Row(Theme.Label("Botón"), _button, Theme.Label("Clic"), _double), _returnMouse, _returnWindow,
                Theme.Row(Theme.Label("Esperar sin tocar ratón"), _still, Theme.Label("ms, teclado"), _keyboardStill, Theme.Label("ms")));
            Control pace = Theme.Section("4. Ritmo",
                Theme.Row(Theme.Label("Un clic cada"), _interval, Theme.Label("ms"), _rateText),
                Theme.Row(Theme.Label("Esperar antes del primero"), _delay, Theme.Label("ms")),
                Theme.Row(Theme.Label("Parar después de"), _maxClicks, Theme.Label("clics (0 = sin límite)")));
            Control mode = Theme.Section("5. Modo y teclas",
                _automatic, Theme.Row(_holdMode, _holdKey),
                Theme.Row(Theme.Label("Iniciar / pausar"), _toggleKey, Theme.Label("Emergencia"), _stopKey),
                Theme.Row(Theme.Label("Mover zonas"), _moveKey, Theme.Label("Desactivar"), _offKey),
                Theme.Label("Con su tecla: arrastra o doble clic (color) · clic (desactivar)", true),
                _keysWarning);

            // Cada grupo de opciones necesita su propio contenedor para no desmarcar las del otro.
            GroupRadios(_targetPoint, _targetCenter, _targetCursor);
            GroupRadios(_automatic, _holdMode);

            TableLayoutPanel left = Column(zones, zone), right = Column(click, pace, mode);
            right.Margin = new Padding(10, 0, 0, 0);

            var root = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2,
                Padding = new Padding(12, 12, 12, 2)
            };
            root.Controls.Add(_banner, 0, 0);
            root.SetColumnSpan(_banner, 2);
            root.Controls.Add(topRow, 0, 1);
            root.SetColumnSpan(topRow, 2);
            root.Controls.Add(left, 0, 2);
            root.Controls.Add(right, 1, 2);
            Controls.Add(root);
            ResumeLayout(false);
            PerformLayout();
        }

        private static TableLayoutPanel Column(params Control[] cards)
        {
            var column = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = Padding.Empty, Dock = DockStyle.Fill };
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (Control card in cards) column.Controls.Add(card);
            // La última tarjeta ocupa lo que sobre, para que las dos columnas acaben a la misma altura.
            for (int i = 0; i < cards.Length; i++)
                column.RowStyles.Add(i == cards.Length - 1 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            return column;
        }

        private static void GroupRadios(params RadioButton[] radios)
        {
            foreach (RadioButton radio in radios)
            {
                radio.AutoCheck = false;
                radio.Click += (s, e) =>
                {
                    foreach (RadioButton other in radios) other.Checked = other == radio;
                };
            }
        }

        private void WireEvents()
        {
            _startButton.Click += (s, e) => Toggle();
            _updateButton.Click += async (s, e) =>
            {
                if (_updateFound) await InstallUpdate();
                else await CheckUpdates(true);
            };
            _checkUpdates.Tick += async (s, e) => await CheckUpdates(false);
            _profiles.SelectedIndexChanged += (s, e) =>
            {
                if (_loading || _profiles.SelectedItem == null) return;
                _engine.Stop();
                _settings.CurrentProfile = (string)_profiles.SelectedItem;
                ShowProfile();
                SaveSoon();
            };

            _windows.DropDown += (s, e) => FillWindows();
            _windows.SelectedIndexChanged += (s, e) => { if (!_loading) ChooseWindow(((WindowChoice)_windows.SelectedItem!).Window); };
            _testClick.Click += (s, e) => TestClick();
            _zoneList.SelectedIndexChanged += (s, e) => { if (!_loading) ShowSelectedZone(); };
            _addZone.Click += (s, e) => AddZone();
            _zoneUp.Click += (s, e) => MoveZone(-1);
            _zoneDown.Click += (s, e) => MoveZone(1);
            _removeZone.Click += (s, e) => RemoveZone();
            _zonePanel.Pick.Click += (s, e) => PickZone();
            _pickPoint.Click += (s, e) => PickPoint();
            _pickColor.Click += (s, e) => PickColor();
            _typeColor.Click += (s, e) => TypeColor();
            _zoneOn.CheckedChanged += (s, e) => { if (!_loading) SwitchZone(SelectedIndex); };
            _follow.CheckedChanged += (s, e) => { if (!_loading) SetFollow(_follow.Checked); };

            foreach (RadioButton radio in new[] { _targetPoint, _targetCenter, _targetCursor, _automatic, _holdMode })
                radio.CheckedChanged += (s, e) => { if (((RadioButton)s!).Checked) ReadControls(); };
            foreach (NumericUpDown number in new[] { _tolerance, _minPercent, _interval, _delay, _maxClicks, _still, _keyboardStill })
                number.ValueChanged += (s, e) => ReadControls();
            _returnMouse.CheckedChanged += (s, e) => ReadControls();
            _returnWindow.CheckedChanged += (s, e) => ReadControls();
            foreach (ComboBox combo in new[] { _button, _double, _holdKey, _toggleKey, _stopKey, _moveKey, _offKey })
                combo.SelectedIndexChanged += (s, e) => ReadControls();

            _refresh.Tick += (s, e) => RefreshStatus();
            _saveLater.Tick += (s, e) => SaveNow();
        }

        // ---------- Controles <-> perfil ----------

        private void LoadProfileList()
        {
            _loading = true;
            _profiles.Items.Clear();
            foreach (Profile p in _settings.Profiles) _profiles.Items.Add(p.Name);
            _profiles.SelectedItem = Current.Name;
            _loading = false;
        }

        private void ShowProfile()
        {
            _loading = true;
            Profile p = Current;
            WindowChoice.Show(_windows, p.Background);
            _follow.Checked = p.FollowWindow;
            _targetPoint.Checked = p.Target == ClickTarget.FixedPoint;
            _targetCenter.Checked = p.Target == ClickTarget.ZoneCenter;
            _targetCursor.Checked = p.Target == ClickTarget.Cursor;
            _button.SelectedIndex = (int)p.Button;
            _double.SelectedIndex = p.DoubleClick ? 1 : 0;
            _returnMouse.Checked = p.ReturnMouse;
            _returnWindow.Checked = p.ReturnWindow;
            _still.Value = p.StillMs;
            _keyboardStill.Value = p.KeyboardStillMs;
            _interval.Value = p.IntervalMs;
            _delay.Value = p.InitialDelayMs;
            _maxClicks.Value = p.MaxClicks;
            _automatic.Checked = p.Mode == ClickMode.Automatic;
            _holdMode.Checked = p.Mode == ClickMode.HoldKey;
            KeyChoice.Select(_holdKey, p.HoldKey);
            KeyChoice.Select(_toggleKey, _settings.ToggleKey);
            KeyChoice.Select(_stopKey, _settings.StopKey);
            KeyChoice.Select(_moveKey, _settings.MoveKey);
            KeyChoice.Select(_offKey, _settings.OffKey);
            _loading = false;
            ShowZones(0);
        }

        /// <summary>Pone al día la lista después de cambiar las zonas y elige una.</summary>
        private void ShowZones(int selected)
        {
            _loading = true;
            _zoneList.ShowZones(Current.Zones, selected);
            _loading = false;
            ShowSelectedZone();
            Apply();
        }

        private void ShowSelectedZone()
        {
            ZoneArea? zone = Selected;
            _engine.PreviewZone = SelectedIndex;
            _zoneTitle.Text = zone == null ? "2. Añade una zona para empezar" : "2. Zona " + (SelectedIndex + 1) + ": qué color busca";
            _loading = true;
            _zoneOn.Checked = zone != null && !zone.Off;
            _tolerance.Value = zone?.Tolerance ?? new ZoneArea().Tolerance;
            _minPercent.Value = zone?.MinPercent ?? new ZoneArea().MinPercent;
            _loading = false;
            ShowColors();
            ShowZoneTexts();
        }

        private void ShowZoneTexts()
        {
            ZoneArea? zone = Selected;
            _zonePanel.ShowZone(zone);
            _pointText.Text = zone == null ? "" : Current.Target != ClickTarget.FixedPoint ? "No hace falta: ver el apartado 3"
                : zone.HasPoint ? "Hace clic en " + zone.PointX + ", " + zone.PointY : "Falta marcar dónde hace clic";
            foreach (Control control in new Control[] { _zonePanel.Pick, _pickColor, _typeColor, _zoneOn, _tolerance, _minPercent, _removeZone })
                control.Enabled = zone != null;
            _pickPoint.Enabled = zone != null && zone.Exists && Current.Target == ClickTarget.FixedPoint;
            _testClick.Enabled = Current.Background != null && zone != null && zone.Exists && (zone.HasPoint || Current.Target == ClickTarget.ZoneCenter);
            _zoneUp.Enabled = SelectedIndex > 0;
            _zoneDown.Enabled = zone != null && SelectedIndex < Current.Zones.Count - 1;
        }

        private void ReadControls()
        {
            if (_loading) return;
            Profile p = Current;
            if (Selected is ZoneArea zone)
            {
                zone.Tolerance = (int)_tolerance.Value;
                zone.MinPercent = (int)_minPercent.Value;
            }
            p.Target = _targetPoint.Checked ? ClickTarget.FixedPoint : _targetCenter.Checked ? ClickTarget.ZoneCenter : ClickTarget.Cursor;
            p.Button = (ClickButton)_button.SelectedIndex;
            p.DoubleClick = _double.SelectedIndex == 1;
            p.ReturnMouse = _returnMouse.Checked;
            p.ReturnWindow = _returnWindow.Checked;
            p.StillMs = (int)_still.Value;
            p.KeyboardStillMs = (int)_keyboardStill.Value;
            p.IntervalMs = (int)_interval.Value;
            p.InitialDelayMs = (int)_delay.Value;
            p.MaxClicks = (int)_maxClicks.Value;
            p.Mode = _automatic.Checked ? ClickMode.Automatic : ClickMode.HoldKey;
            p.HoldKey = ((KeyChoice)_holdKey.SelectedItem!).Code;

            int toggle = ((KeyChoice)_toggleKey.SelectedItem!).Code, stop = ((KeyChoice)_stopKey.SelectedItem!).Code;
            bool keysChanged = toggle != _settings.ToggleKey || stop != _settings.StopKey;
            _settings.ToggleKey = toggle;
            _settings.StopKey = stop;
            _settings.MoveKey = ((KeyChoice)_moveKey.SelectedItem!).Code;
            _settings.OffKey = ((KeyChoice)_offKey.SelectedItem!).Code;
            Apply();
            if (keysChanged) RegisterHotkeys();
        }

        private EngineConfig NewConfig() => new EngineConfig(Current, _settings.ToggleKey, _settings.StopKey,
            _settings.MoveKeyFor(Current), _settings.OffKeyFor(Current));

        private void Configure() => _engine.Configure(NewConfig());

        /// <summary>Pasa el perfil actual al motor, lo guarda y pone al día los textos.</summary>
        private void Apply()
        {
            Profile p = Current;
            Configure();
            ShowKeyWarnings();
            SaveSoon();

            ShowZoneTexts();
            bool screen = p.Background == null;
            _follow.Enabled = screen && p.Zones.Any(z => z.Window != null);
            _targetCursor.Enabled = _keyboardStill.Enabled = screen;
            _still.Enabled = _returnMouse.Enabled = screen && p.Target != ClickTarget.Cursor;
            _holdKey.Enabled = p.Mode == ClickMode.HoldKey;
            double perSecond = 1000.0 / p.IntervalMs;
            _rateText.Text = perSecond >= 1 ? "≈ " + perSecond.ToString("0.#") + " por segundo"
                : "= " + (p.IntervalMs / 1000.0).ToString("0.#") + " segundos";
        }

        private void ShowColors()
        {
            _colors.SuspendLayout();
            foreach (Control old in _colors.Controls.Cast<Control>().ToArray()) old.Dispose();
            ZoneArea? zone = Selected;
            if (zone != null && zone.Colors.Count == 0) _colors.Controls.Add(Theme.Label("Ningún color todavía: añade el que activa el clic.", true));
            foreach (string hex in zone?.Colors.ToArray() ?? new string[0])
            {
                Color color = ZoneList.Swatch(hex);
                // El texto va en negro o blanco según lo claro que sea el fondo.
                bool light = color.R * 299 + color.G * 587 + color.B * 114 > 140000;
                Button chip = Theme.Button(hex + "  ×");
                chip.BackColor = color;
                chip.ForeColor = light ? Color.Black : Color.White;
                chip.AccessibleName = "Quitar el color " + hex;
                chip.Margin = new Padding(0, 0, 6, 4);
                chip.Click += (s, e) =>
                {
                    zone!.Colors.Remove(hex);
                    // El botón no puede destruirse dentro de su propio clic.
                    BeginInvoke(new Action(() => ShowZones(SelectedIndex)));
                };
                _colors.Controls.Add(chip);
            }
            _colors.ResumeLayout();
        }

        private void AddColor(int rgb)
        {
            string hex = ColorMatch.ToHex(rgb);
            if (!(Selected is ZoneArea zone) || zone.Colors.Contains(hex)) return;
            zone.Colors.Add(hex);
            ShowZones(SelectedIndex);
        }

        // ---------- Elegir sobre la pantalla ----------

        private void FillWindows()
        {
            _loading = true;
            WindowChoice.Fill(_windows, Current.Background, Current.Background is WindowRef chosen ? _chosen.Find(chosen) : IntPtr.Zero);
            _loading = false;
        }

        private void ChooseWindow(WindowRef? window)
        {
            _engine.Stop();
            // En una ventana las zonas van siempre con ella: se empieza a contar desde donde están ahora.
            if (window != null && !Current.FollowWindow) SetFollow(true);
            Current.WorkIn(window);
            _loading = true;
            _follow.Checked = Current.FollowWindow;
            _targetCenter.Checked = Current.Target == ClickTarget.ZoneCenter;
            _targetCursor.Checked = Current.Target == ClickTarget.Cursor;
            _loading = false;
            Apply();
        }

        /// <summary>La ventana elegida, lista para usarla. Si no se puede, avisa y devuelve cero.</summary>
        private IntPtr ReadyWindow()
        {
            IntPtr window = _chosen.Find(Current.Background!);
            string? problem = Native.Windows.WhyNot(window);
            if (problem == null) return window;
            Warn(problem);
            return IntPtr.Zero;
        }

        /// <summary>Un solo clic en la zona elegida, para ver si ese programa los acepta en segundo plano.</summary>
        private void TestClick()
        {
            if (!(Selected is ZoneArea zone) || Current.Background == null) return;
            IntPtr window = ReadyWindow();
            if (window == IntPtr.Zero) return;
            if (!Current.Background.SameProgram(zone.Window))
            {
                Warn(NotInWindow(SelectedIndex));
                return;
            }
            bool sent = BackgroundMouse.Click(window, PointOf(zone), Current.Button == ClickButton.Right, Current.DoubleClick, ClickTiming.PhaseMs(1000, false));
            Notify(!sent ? "Windows no deja hacer clic en esa ventana." : "Clic de prueba enviado. Si no ha hecho nada, ese programa no los acepta así.");
        }

        private static string NotInWindow(int zone) =>
            "La zona " + (zone + 1) + " no es de la ventana elegida. Pulsa «Cambiar sitio» para marcarla en ella, o desactívala.";

        /// <summary>Imagen de la ventana elegida, o null si no se puede leer.</summary>
        private Bitmap? TakePicture(IntPtr window, out Rectangle area)
        {
            using (var reader = new WindowReader())
            {
                bool ok = reader.Read(window);
                area = reader.Area;
                if (!ok || reader.IsBlack) return null;
                var pixels = new int[area.Width * area.Height];
                reader.CopyTo(pixels, area);
                var picture = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb);
                BitmapData data = picture.LockBits(new Rectangle(Point.Empty, area.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                picture.UnlockBits(data);
                return picture;
            }
        }

        /// <summary>Oculta el programa, congela la pantalla y deja elegir. onPicked se llama aún oculto.</summary>
        private void Pick(PickMode mode, int zone, Action<PickerForm> onPicked)
        {
            if (_picking) return;
            Bitmap? picture = null;
            Rectangle area = Rectangle.Empty;
            if (Current.Background != null)
            {
                IntPtr window = ReadyWindow();
                if (window == IntPtr.Zero) return;
                picture = TakePicture(window, out area);
                if (picture == null)
                {
                    Warn("Esa ventana sale en negro: su programa no se deja leer en segundo plano.\n\nElige «Toda la pantalla» para usarlo como siempre.");
                    return;
                }
            }
            _picking = true;
            _engine.Stop();
            foreach (ZoneFrame frame in _frames) frame.Hide();
            foreach (ZoneGrip grip in _grips) grip.Hide();
            Hide();
            try
            {
                // Deja tiempo a la animación de Windows: si no, saldríamos en la captura.
                Application.DoEvents();
                Thread.Sleep(250);
                using (var picker = new PickerForm(mode, zone + 1, picture, area))
                {
                    DialogResult result = picker.ShowDialog();
                    picker.Hide();
                    Application.DoEvents();
                    if (result == DialogResult.OK) onPicked(picker);
                }
            }
            finally
            {
                picture?.Dispose();
                _picking = false;
                Show();
                Activate();
            }
        }

        private void AddZone() => Pick(PickMode.Zone, Current.Zones.Count, picker =>
        {
            var zone = new ZoneArea();
            Place(zone, picker.PickedZone);
            Current.Zones.Add(zone);
            ShowZones(Current.Zones.Count - 1);
        });

        private void PickZone()
        {
            int index = SelectedIndex;
            if (index < 0) return;
            Pick(PickMode.Zone, index, picker =>
            {
                Place(Current.Zones[index], picker.PickedZone);
                ShowZones(index);
            });
        }

        private void Place(ZoneArea zone, Rectangle z)
        {
            // El punto fijo se guarda relativo a la posición anterior de la ventana: hay que ponerlo al día.
            Point offset = CurrentOffset(zone);
            zone.PointX += offset.X;
            zone.PointY += offset.Y;
            zone.X = z.X;
            zone.Y = z.Y;
            zone.Width = z.Width;
            zone.Height = z.Height;
            var center = new Point(z.X + z.Width / 2, z.Y + z.Height / 2);
            if (Current.Background is WindowRef chosen)
            {
                IntPtr window = _chosen.Find(chosen);
                if (Native.Windows.Describe(window) is WindowRef now) zone.Window = now;
                // Un punto que era de otra ventana ya no sirve.
                if (Native.Windows.TryGetArea(window, out Rectangle inside) && !inside.Contains(zone.PointX, zone.PointY)) zone.HasPoint = false;
            }
            else if (!Native.Windows.IsOwnAt(center))
            {
                zone.Window = Native.Windows.Describe(center);
            }
            else if (zone.Window != null)
            {
                // Se ha soltado sobre la ventana de Click: sigue siendo del mismo programa que antes.
                zone.Window.X += offset.X;
                zone.Window.Y += offset.Y;
            }
        }

        private void RemoveZone()
        {
            int index = SelectedIndex;
            if (index < 0) return;
            if (MessageBox.Show(this, "¿Quitar la zona " + (index + 1) + " con sus colores?", "Click",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            _engine.Stop();
            Current.Zones.RemoveAt(index);
            ShowZones(index);
        }

        private void MoveZone(int step)
        {
            int from = SelectedIndex, to = from + step;
            List<ZoneArea> zones = Current.Zones;
            if (from < 0 || to < 0 || to >= zones.Count) return;
            _engine.Stop();
            ZoneArea zone = zones[from];
            zones.RemoveAt(from);
            zones.Insert(to, zone);
            ShowZones(to);
        }

        private void PickColor()
        {
            if (Selected != null) Pick(PickMode.Color, SelectedIndex, picker => AddColor(picker.PickedColor));
        }

        private void PickPoint()
        {
            if (!(Selected is ZoneArea zone)) return;
            Pick(PickMode.Point, SelectedIndex, picker =>
            {
                Point offset = CurrentOffset(zone);
                zone.PointX = picker.PickedPoint.X - offset.X;
                zone.PointY = picker.PickedPoint.Y - offset.Y;
                zone.HasPoint = true;
                Apply();
            });
        }

        private void TypeColor()
        {
            string value = "";
            while (true)
            {
                string? answer = InputDialog.Ask(this, "Añadir color", "Código del color, como #FFD700 o 255, 215, 0", value);
                if (answer == null) return;
                if (ColorMatch.TryParse(answer, out int rgb))
                {
                    AddColor(rgb);
                    return;
                }
                value = answer;
                Warn("«" + answer + "» no es un código de color válido.");
            }
        }

        // ---------- Mover y desactivar zonas con el ratón ----------

        /// <summary>
        /// Lo que se está haciendo con las zonas mientras se mantiene una de sus teclas. Con Click parado hace falta además
        /// que su ventana esté delante, y un momento: si no, los marcos asomarían con cada Ctrl+C o cada mayúscula.
        /// </summary>
        private Adjust WhatToAdjust(bool running)
        {
            // Aunque suelte antes la tecla, lo empezado con el botón del ratón se termina.
            if (_grips.Any(g => g.Pressed)) return _adjust;
            Adjust held = _picking ? Adjust.None : IsHeld(_settings.MoveKeyFor(Current)) ? Adjust.Move
                : IsHeld(_settings.OffKeyFor(Current)) ? Adjust.Switch : Adjust.None;
            if (held == Adjust.None)
            {
                _adjustKeyHeld.Reset();
                return _adjust = Adjust.None;
            }
            _adjustKeyHeld.Start();
            // Una vez empezado, dura hasta soltar la tecla.
            if (_adjust != Adjust.None || running && Engine.CanAdjust(Current, _engine.Status.Window) || _adjustKeyHeld.ElapsedMilliseconds >= StoppedDelayMs && Win32.GetForegroundWindow() == Handle)
                _adjust = held;
            return _adjust;
        }

        private static bool IsHeld(int key) => key != 0 && (Win32.GetAsyncKeyState(key) & 0x8000) != 0;

        private void ShowGrips(Rectangle[] areas)
        {
            IntPtr window = Current.Background == null ? IntPtr.Zero : _engine.Status.Window;
            while (_grips.Count < areas.Length)
            {
                int index = _grips.Count;
                var grip = new ZoneGrip();
                grip.Dragged += moved => DragZone(index, moved);
                grip.Dropped += DropZone;
                grip.Clicked += () => { if (_adjust == Adjust.Switch) SwitchZone(index); };
                grip.DoubleClicked += point => { if (_adjust == Adjust.Move) TakeColor(index, point); };
                _grips.Add(grip);
            }
            // De atrás adelante: si dos se pisan, se coge la que manda.
            for (int i = _grips.Count - 1; i >= 0; i--)
            {
                _grips[i].Draggable = _adjust != Adjust.Switch;
                _grips[i].Cover(i < areas.Length ? areas[i] : Rectangle.Empty, i < _frames.Count ? _frames[i].NumberSize : Size.Empty, window);
            }
        }

        private void DragZone(int index, Size moved)
        {
            if (_dragged == NoZone)
            {
                ZoneStatus[] seen = _engine.Status.Zones;
                if (!_engine.StatusIsCurrent || index >= Current.Zones.Count || index >= seen.Length || seen[index].Area.IsEmpty) return;
                _dragged = index;
                _dragStart = Current.Zones[index].Copy();
                _dragStartArea = seen[index].Area;
                ShowZones(index);
            }
            Rectangle desktop = SystemInformation.VirtualScreen;
            _dragArea = _dragStartArea;
            if (Current.Background != null && !_engine.Status.WindowArea.IsEmpty) desktop = _engine.Status.WindowArea;
            _dragArea.X = Limits.Clamp(_dragStartArea.X + moved.Width, desktop.Left, Math.Max(desktop.Left, desktop.Right - _dragArea.Width));
            _dragArea.Y = Limits.Clamp(_dragStartArea.Y + moved.Height, desktop.Top, Math.Max(desktop.Top, desktop.Bottom - _dragArea.Height));
            Current.Zones[_dragged].MoveFrom(_dragStart, _dragArea.X - _dragStartArea.X, _dragArea.Y - _dragStartArea.Y);
            Configure();
            RefreshStatus();
        }

        private void DropZone()
        {
            if (_dragged == NoZone) return;
            int index = _dragged;
            // Sin las asas delante, se ve a qué ventana pertenece el sitio nuevo.
            ShowGrips(new Rectangle[0]);
            _dragged = NoZone;
            Place(Current.Zones[index], _dragArea);
            ShowZones(index);
            Notify("Zona " + (index + 1) + " movida.");
        }

        /// <summary>La zona pasa a buscar solo el color que hay en ese punto.</summary>
        private void TakeColor(int index, Point point)
        {
            ZoneStatus[] seen = _engine.Status.Zones;
            if (index >= Current.Zones.Count || index >= seen.Length || seen[index].Area.IsEmpty) return;
            // Si se ha pulsado en el marco, cuenta el borde de la zona.
            Rectangle area = seen[index].Area;
            point.X = Limits.Clamp(point.X, area.Left, area.Right - 1);
            point.Y = Limits.Clamp(point.Y, area.Top, area.Bottom - 1);

            ShowGrips(new Rectangle[0]);
            // Que se repinte sin el asa. Sin atender mensajes mientras tanto: el refresco la volvería a poner.
            Thread.Sleep(120);
            var pixel = new int[1];
            var one = new Rectangle(point, new Size(1, 1));
            if (Current.Background is WindowRef chosen)
            {
                using (var reader = new WindowReader())
                {
                    if (!reader.Read(_chosen.Find(chosen)) || !reader.Area.Contains(one)) return;
                    reader.CopyTo(pixel, one);
                }
            }
            else
            {
                using (var reader = new ScreenReader())
                {
                    if (!reader.Read(one)) return;
                    reader.CopyTo(pixel, one);
                }
            }
            string hex = ColorMatch.ToHex(pixel[0]);
            List<string> colors = Current.Zones[index].Colors;
            string before = colors.Count == 0 || colors.Count == 1 && colors[0] == hex ? "" : " (antes, " + string.Join(", ", colors) + ")";
            colors.Clear();
            colors.Add(hex);
            ShowZones(index);
            Notify("La zona " + (index + 1) + " busca ahora " + hex + before + ".");
        }

        /// <summary>Desactiva una zona, que se queda en su sitio, o la vuelve a activar.</summary>
        private void SwitchZone(int index)
        {
            if (index < 0 || index >= Current.Zones.Count) return;
            ZoneArea zone = Current.Zones[index];
            zone.Off = !zone.Off;
            // Estando desactivada no se comprobó si le faltaba algo.
            string? missing = !zone.Off && _engine.Running ? WhatIsMissing() : null;
            if (missing != null) _engine.Stop(missing);
            ShowZones(index);
            Notify(missing ?? "Zona " + (index + 1) + (zone.Off ? " desactivada: se queda en su sitio, en gris." : " activada."));
        }

        private void Notify(string text)
        {
            _notice = text;
            _sinceNotice.Restart();
        }

        /// <summary>Cuánto se ha movido la ventana seguida desde que se eligió la zona.</summary>
        private Point CurrentOffset(ZoneArea zone)
        {
            if (!(Current.Background is WindowRef chosen)) return Current.FollowWindow ? WindowOffset(zone) : Point.Empty;
            return chosen.SameProgram(zone.Window) && Native.Windows.TryGetArea(_chosen.Find(chosen), out Rectangle area)
                ? new Point(area.X - zone.Window!.X, area.Y - zone.Window.Y) : Point.Empty;
        }

        /// <summary>Dónde hace clic ahora una zona, en coordenadas de pantalla.</summary>
        private Point PointOf(ZoneArea zone)
        {
            Point point = Current.Target == ClickTarget.FixedPoint ? new Point(zone.PointX, zone.PointY)
                : new Point(zone.X + zone.Width / 2, zone.Y + zone.Height / 2);
            point.Offset(CurrentOffset(zone));
            return point;
        }

        private static Point WindowOffset(ZoneArea zone) =>
            zone.Window != null && new WindowTracker().TryGetOffset(zone.Window, out Point offset) ? offset : Point.Empty;

        private void SetFollow(bool follow)
        {
            foreach (ZoneArea zone in Current.Zones)
            {
                if (zone.Window == null) continue;
                Point offset = WindowOffset(zone);
                if (!follow)
                {
                    // Se queda fija donde está ahora.
                    zone.X += offset.X;
                    zone.Y += offset.Y;
                    zone.PointX += offset.X;
                    zone.PointY += offset.Y;
                }
                // Al activarlo, la zona ya está bien donde está: se empieza a contar desde aquí.
                zone.Window.X += offset.X;
                zone.Window.Y += offset.Y;
            }
            Current.FollowWindow = follow;
            Apply();
        }

        // ---------- Perfiles ----------

        private string? AskProfileName(string title, string value)
        {
            while (true)
            {
                string? name = InputDialog.Ask(this, title, "Nombre del perfil", value);
                if (string.IsNullOrEmpty(name)) return null;
                if (_settings.Profiles.All(p => p.Name != name)) return name;
                value = name!;
                Warn("Ya hay un perfil que se llama «" + name + "».");
            }
        }

        private void NewProfile()
        {
            string? name = AskProfileName("Nuevo perfil", "");
            if (name == null) return;
            _engine.Stop();
            _settings.Profiles.Add(new Profile { Name = name });
            _settings.CurrentProfile = name;
            LoadProfileList();
            ShowProfile();
        }

        private void RenameProfile()
        {
            string? name = AskProfileName("Cambiar nombre", Current.Name);
            if (name == null) return;
            Current.Name = name;
            _settings.CurrentProfile = name;
            LoadProfileList();
            SaveSoon();
        }

        private void DeleteProfile()
        {
            if (MessageBox.Show(this, "¿Eliminar el perfil «" + Current.Name + "»?", "Click",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            _engine.Stop();
            _settings.Profiles.Remove(Current);
            if (_settings.Profiles.Count == 0) _settings.Profiles.Add(new Profile());
            _settings.CurrentProfile = _settings.Profiles[0].Name;
            LoadProfileList();
            ShowProfile();
        }

        // ---------- Actualizaciones ----------

        /// <summary>Mira si hay versión nueva. Si no lo ha pedido el usuario, los fallos no molestan.</summary>
        private async Task CheckUpdates(bool asked)
        {
            if (_updating || _updateFound) return;
            _updating = true;
            if (asked) ShowUpdateButton("Buscando…", false);
            try
            {
                UpdateInfo? found = await _updater.CheckAsync();
                if (IsDisposed) return;
                _updateFound = found != null;
                if (found != null) ShowUpdateButton("Actualizar a " + found.Version, true);
                else if (asked) ShowUpdateButton("Tienes la última versión", false);
            }
            catch (UpdateException e)
            {
                if (!asked || IsDisposed) return;
                ShowUpdateButton(SearchUpdates, false);
                Warn(e.Message);
            }
            finally
            {
                _updating = false;
            }
        }

        private async Task InstallUpdate()
        {
            if (_updating) return;
            _updating = true;
            _engine.Stop();
            string label = _updateButton.Text;
            _updateButton.Enabled = false;
            _updateButton.Text = "Actualizando…";
            try
            {
                await _updater.InstallAsync();
                if (IsDisposed) return;
                SaveNow();
                Updater.StartNewVersion();
                Close(); // la copia nueva está esperando a que esta termine
            }
            catch (UpdateException e)
            {
                if (IsDisposed) return;
                _updateButton.Text = label;
                _updateButton.Enabled = true;
                Warn(e.Message);
            }
            finally
            {
                _updating = false;
            }
        }

        private void ShowUpdateButton(string text, bool highlight)
        {
            _updateButton.Text = text;
            _updateButton.BackColor = highlight ? Theme.Clicking : Theme.Card;
            _updateButton.ForeColor = highlight ? Color.White : Theme.Text;
            _updateButton.FlatAppearance.BorderColor = highlight ? Theme.Clicking : Theme.Border;
        }

        // ---------- Iniciar y parar ----------

        private void Toggle()
        {
            if (_picking) return;
            if (_engine.Running)
            {
                _engine.Stop();
                return;
            }
            string? missing = WhatIsMissing();
            if (missing != null)
            {
                Warn(missing);
                return;
            }
            if (Current.Target != ClickTarget.Cursor && Current.Zones.Any(z => !z.Off && IsBlockedByAdministrator(z)))
            {
                Warn("El programa donde hay que hacer clic se abrió como administrador y Windows no dejará pasar los clics.\n\n" +
                     "Cierra Click, haz clic derecho sobre Click.exe y elige «Ejecutar como administrador».");
                return;
            }
            _engine.Start();
        }

        private bool IsBlockedByAdministrator(ZoneArea zone)
        {
            if (!zone.Exists) return false;
            return Native.Windows.IsMorePrivileged(Current.Background is WindowRef chosen ? _chosen.Find(chosen) : Native.Windows.RootAt(PointOf(zone)));
        }

        private const string AllOff = "Todas las zonas están desactivadas.";

        private string? WhatIsMissing()
        {
            Profile p = Current;
            if (p.Zones.Count == 0) return "Primero añade una zona.";
            if (p.Zones.All(z => z.Off)) return AllOff + " Elige una en la lista y marca «Activada».";
            for (int i = 0; i < p.Zones.Count; i++)
            {
                ZoneArea zone = p.Zones[i];
                if (zone.Off) continue;
                if (!zone.Exists) return "Primero elige el sitio de la zona " + (i + 1) + ", o quítala.";
                if (p.Background != null && !p.Background.SameProgram(zone.Window)) return NotInWindow(i);
                if (zone.Colors.Count == 0) return "La zona " + (i + 1) + " no tiene ningún color. Elígela en la lista y añade el que activa el clic.";
                if (p.Target != ClickTarget.FixedPoint) continue;
                if (!zone.HasPoint) return "Falta marcar el punto de la zona " + (i + 1) + ": dónde hay que hacer clic cuando aparezca su color.";
                if (p.Background == null && PanicCorner.Contains(new Point(zone.PointX, zone.PointY), Engine.ScreenCorners()))
                    return "El punto de la zona " + (i + 1) + " está en la esquina superior izquierda, que sirve para la parada de emergencia. Marca otro.";
            }
            return null;
        }

        private void Warn(string text) => MessageBox.Show(this, text, "Click", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        private void RefreshStatus()
        {
            EngineStatus status = _engine.Status;
            Profile p = Current;
            bool running = _engine.Running;
            EngineState state = running ? status.State : EngineState.Stopped;

            Color color;
            string title, detail;
            switch (state)
            {
                case EngineState.Clicking:
                    color = Theme.Clicking;
                    title = "Haciendo clic en la zona " + (status.ActiveZone + 1);
                    string[] others = Enumerable.Range(1, status.Zones.Length).Where(n => n - 1 != status.ActiveZone && status.Zones[n - 1].ColorPresent)
                        .Select(n => n.ToString()).ToArray();
                    detail = others.Length > 0 ? "También tienen su color, y esperan turno: " + string.Join(", ", others) + "."
                        : status.ActiveZone > 0 ? "Si una zona de más arriba recupera su color, pasa a ella." : "Su color está en la zona.";
                    break;
                case EngineState.WaitingKey:
                    color = Theme.Accent;
                    title = "Esperando la tecla";
                    detail = "Color en la zona " + (status.ActiveZone + 1) + ": mantén pulsada " + KeyChoice.NameOf(p.HoldKey) + ".";
                    break;
                case EngineState.WaitingKeyboard:
                    color = Theme.Accent;
                    title = "Esperando a que dejes el teclado";
                    detail = "Color en la zona " + (status.ActiveZone + 1) + ". Hará clic cuando lleves " + (p.KeyboardStillMs / 1000.0).ToString("0.###") + " s sin tocarlo.";
                    break;
                case EngineState.WaitingMouse:
                    color = Theme.Accent;
                    title = "Esperando a que sueltes el ratón";
                    detail = "Color en la zona " + (status.ActiveZone + 1) + ". Hará clic cuando lleve " + (p.StillMs / 1000.0).ToString("0.###") + " s quieto.";
                    break;
                case EngineState.Waiting:
                    color = Theme.Accent;
                    title = "Esperando el color";
                    detail = p.Zones.All(z => z.Off) ? AllOff : p.Background == null ? "Se activará cuando aparezca en una zona."
                        : "Vigila la ventana elegida aunque otra la tape.";
                    break;
                default:
                    color = Theme.Stopped;
                    title = "Parado";
                    detail = running ? "Arrancando…" : _engine.StopReason ?? "Pulsa " + KeyChoice.NameOf(_settings.ToggleKey) + " o Iniciar para empezar.";
                    break;
            }
            // Un problema en una zona se avisa siempre, aunque las otras sigan funcionando.
            bool adjusting = WhatToAdjust(running) != Adjust.None;
            int failing = Array.FindIndex(status.Zones, z => z.Problem != null);
            if (status.Problem != null) detail = status.Problem;
            else if (failing >= 0) detail = "Zona " + (failing + 1) + ": " + status.Zones[failing].Problem;
            if (adjusting)
            {
                color = Theme.Warning;
                title = _adjust == Adjust.Move ? "Mover zonas" : "Desactivar zonas";
                detail = _adjust == Adjust.Move ? "Arrastra una zona, o haz doble clic en ella para que busque ese color."
                    : "Haz clic en una zona para desactivarla, o para volver a activarla.";
            }
            if (_sinceNotice.IsRunning && _sinceNotice.ElapsedMilliseconds < NoticeMs) detail = _notice;

            SetText(_stateText, title);
            SetText(_detailText, detail);
            SetText(_clicksText, status.Clicks == 1 ? "1 clic" : status.Clicks.ToString("N0") + " clics");
            SetText(_startButton, (running ? "Pausar" : "Iniciar") + " (" + KeyChoice.NameOf(_settings.ToggleKey) + ")");
            if (_banner.BackColor != color) _banner.BackColor = color;

            // Justo después de añadir o quitar una zona, el motor puede no haberla leído todavía.
            ZoneStatus[] zones = p.Zones.Select((z, i) => i < status.Zones.Length ? status.Zones[i] : new ZoneStatus()).ToArray();
            for (int i = 0; i < zones.Length; i++)
                _zoneList.ShowReading(i, zones[i], state == EngineState.Clicking && status.ActiveZone == i);
            _zonePanel.ShowReading(Selected == null ? new ZoneStatus() : zones[SelectedIndex], Selected);
            // Con una lectura anterior al último cambio, una zona recién movida volvería un instante a su sitio.
            if (_picking || _dragged == NoZone && !_engine.StatusIsCurrent) return;

            Rectangle[] areas = zones.Select(z => z.Area).ToArray(), none = new Rectangle[0];
            if (_dragged != NoZone && _dragged < areas.Length) areas[_dragged] = _dragArea;
            ShowFrames(running || adjusting ? areas : none, state == EngineState.Clicking ? status.ActiveZone : ZonePriority.None);
            // El motor debe saberlo antes de que aparezcan las asas y hasta después de que se escondan.
            if (adjusting) _engine.Adjusting = true;
            ShowGrips(adjusting ? areas : none);
            if (!adjusting) _engine.Adjusting = false;
        }

        /// <summary>El marco solo se ve en marcha o al tocar las zonas. En verde, la que se está pulsando; en gris, las desactivadas.</summary>
        private void ShowFrames(Rectangle[] areas, int clicking)
        {
            while (_frames.Count < areas.Length) _frames.Add(new ZoneFrame(_frames.Count + 1));
            bool moving = _adjust == Adjust.Move;
            IntPtr window = Current.Background == null ? IntPtr.Zero : _engine.Status.Window;
            for (int i = 0; i < _frames.Count; i++)
            {
                bool off = i < Current.Zones.Count && Current.Zones[i].Off;
                _frames[i].Surround(i < areas.Length ? areas[i] : Rectangle.Empty,
                    areas.Where((area, other) => other != i && !area.IsEmpty).ToArray(),
                    off ? Theme.Off : moving ? Theme.Warning : i == clicking ? Theme.Clicking : Theme.Accent, moving, window);
            }
        }

        private static void SetText(Control control, string text)
        {
            if (control.Text != text) control.Text = text;
        }

        // ---------- Teclas globales ----------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterHotkeys();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterHotkeys();
            base.OnHandleDestroyed(e);
        }

        private void UnregisterHotkeys()
        {
            Win32.UnregisterHotKey(Handle, ToggleHotkey);
            Win32.UnregisterHotKey(Handle, StopHotkey);
        }

        private void RegisterHotkeys()
        {
            UnregisterHotkeys();
            string warning = "";
            if (_settings.ToggleKey == _settings.StopKey)
            {
                warning = "Elige dos teclas distintas para iniciar y para emergencia.";
                Win32.RegisterHotKey(Handle, StopHotkey, Win32.MOD_NOREPEAT, (uint)_settings.StopKey);
            }
            else
            {
                bool toggle = Win32.RegisterHotKey(Handle, ToggleHotkey, Win32.MOD_NOREPEAT, (uint)_settings.ToggleKey);
                bool stop = Win32.RegisterHotKey(Handle, StopHotkey, Win32.MOD_NOREPEAT, (uint)_settings.StopKey);
                if (!toggle || !stop)
                    warning = "Otro programa ya usa " + KeyChoice.NameOf(toggle ? _settings.StopKey : _settings.ToggleKey) + ". Elige otra tecla.";
            }
            _hotkeyWarning = warning;
            ShowKeyWarnings();
        }

        private void ShowKeyWarnings()
        {
            string warning = "";
            if (_hotkeyWarning.Length > 0) warning = _hotkeyWarning;
            else if (_settings.MoveKeyFor(Current) != _settings.MoveKey)
                warning = KeyChoice.NameOf(_settings.MoveKey) + " ya es la tecla de permiso: elige otra para mover zonas.";
            else if (_settings.OffKeyFor(Current) != _settings.OffKey)
                warning = KeyChoice.NameOf(_settings.OffKey) + " ya se usa para " + (_settings.OffKey == _settings.MoveKey ? "mover" : "dar permiso") + ": elige otra para desactivar.";
            _keysWarning.Text = warning;
            _keysWarning.Visible = warning.Length > 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_HOTKEY)
            {
                if ((int)m.WParam == StopHotkey) _engine.Stop("Parada de emergencia.");
                else if ((int)m.WParam == ToggleHotkey && (_engine.Running || CanFocus)) Toggle();
                return;
            }
            base.WndProc(ref m);
        }

        // ---------- Guardar y cerrar ----------

        private void SaveSoon()
        {
            _saveLater.Stop();
            _saveLater.Start();
        }

        private void SaveNow()
        {
            _saveLater.Stop();
            try
            {
                _settings.Save(_settingsPath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Warn("No se han podido guardar los perfiles:\n" + e.Message);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _refresh.Stop();
            _checkUpdates.Stop();
            _engine.Dispose();
            foreach (ZoneFrame frame in _frames) frame.Dispose();
            foreach (ZoneGrip grip in _grips) grip.Dispose();
            SaveNow();
            base.OnFormClosed(e);
        }
    }
}
