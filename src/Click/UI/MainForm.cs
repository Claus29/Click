using System;
using System.Drawing;
using System.IO;
using System.Linq;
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
        private readonly ZoneFrame[] _frames = { new ZoneFrame(1), new ZoneFrame(2) };
        private readonly System.Windows.Forms.Timer _refresh = new System.Windows.Forms.Timer { Interval = 60 };
        private readonly System.Windows.Forms.Timer _saveLater = new System.Windows.Forms.Timer { Interval = 800 };
        private bool _loading;
        private bool _picking;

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
        private readonly ZonePanel[] _zones = { new ZonePanel(1), new ZonePanel(2) };
        private readonly CheckBox _follow = new CheckBox { Text = "Cada zona sigue a la ventana de su programa", AutoSize = true, Margin = new Padding(0, 6, 0, 0) };

        // Colores
        private readonly Button _pickColor = Theme.Button("Cuentagotas", true);
        private readonly Button _typeColor = Theme.Button("Escribir código");
        private readonly FlowLayoutPanel _colors = new FlowLayoutPanel { AutoSize = false, Size = new Size(340, 64), AutoScroll = true, Margin = new Padding(0, 4, 0, 4) };
        private readonly NumericUpDown _tolerance = Number(0, 100);
        private readonly NumericUpDown _minPercent = Number(1, 100);

        // Clic
        private readonly RadioButton _targetPoint = Radio("En un punto fijo para cada zona");
        private readonly RadioButton _targetCenter = Radio("En el centro de la zona");
        private readonly RadioButton _targetCursor = Radio("Donde esté el ratón");
        private readonly Button[] _pickPoint = { Theme.Button("Punto 1", true), Theme.Button("Punto 2", true) };
        private readonly Label[] _pointText = { Theme.Label("", true), Theme.Label("", true) };
        private readonly ComboBox _button = Choice(100, "Izquierdo", "Derecho");
        private readonly ComboBox _double = Choice(90, "Simple", "Doble");

        private readonly CheckBox _returnMouse = new CheckBox { Text = "Devolver el ratón a su sitio después de cada clic", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };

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
        private readonly Label _keysWarning = new Label { AutoSize = true, MaximumSize = new Size(340, 0), ForeColor = Theme.Warning, Visible = false, Margin = new Padding(0, 4, 0, 0) };

        private Profile Current => _settings.Current;

        public MainForm(string settingsPath, bool justUpdated)
        {
            _settingsPath = settingsPath;
            _settings = AppSettings.Load(settingsPath);
            _engine = new Engine(new EngineConfig(Current, _settings.ToggleKey, _settings.StopKey));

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

            Control zone = Theme.Section("1. Zonas que se vigilan",
                Theme.Label("Si las dos tienen el color, se pulsa siempre la zona 1.", true),
                Theme.Row(_zones[0], _zones[1]), _follow);
            Control colors = Theme.Section("2. Colores que activan el clic",
                Theme.Row(_pickColor, _typeColor), _colors,
                Theme.Row(Theme.Label("Tolerancia"), _tolerance, Theme.Label("%     Mínimo de la zona"), _minPercent, Theme.Label("%")));
            Control click = Theme.Section("3. Dónde y cómo hace clic",
                _targetPoint, Theme.Row(_pickPoint[0], _pointText[0], _pickPoint[1], _pointText[1]), Theme.Row(_targetCenter, _targetCursor),
                Theme.Row(Theme.Label("Botón"), _button, Theme.Label("Clic"), _double), _returnMouse,
                Theme.Row(Theme.Label("Esperar sin tocar ratón"), _still, Theme.Label("ms, teclado"), _keyboardStill, Theme.Label("ms")));
            Control pace = Theme.Section("4. Ritmo",
                Theme.Row(Theme.Label("Un clic cada"), _interval, Theme.Label("ms"), _rateText),
                Theme.Row(Theme.Label("Esperar antes del primero"), _delay, Theme.Label("ms")),
                Theme.Row(Theme.Label("Parar después de"), _maxClicks, Theme.Label("clics (0 = sin límite)")));
            Control mode = Theme.Section("5. Modo y teclas",
                _automatic, Theme.Row(_holdMode, _holdKey),
                Theme.Row(Theme.Label("Iniciar / pausar"), _toggleKey, Theme.Label("Emergencia"), _stopKey),
                _keysWarning);

            // Cada grupo de opciones necesita su propio contenedor para no desmarcar las del otro.
            GroupRadios(_targetPoint, _targetCenter, _targetCursor);
            GroupRadios(_automatic, _holdMode);

            TableLayoutPanel left = Column(zone, colors), right = Column(click, pace, mode);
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

            for (int i = 0; i < _zones.Length; i++)
            {
                int index = i;
                _zones[i].Pick.Click += (s, e) => PickZone(index);
                _zones[i].Remove.Click += (s, e) => RemoveZone(index);
                _pickPoint[i].Click += (s, e) => PickPoint(index);
            }
            _pickColor.Click += (s, e) => PickColor();
            _typeColor.Click += (s, e) => TypeColor();
            _follow.CheckedChanged += (s, e) => { if (!_loading) SetFollow(_follow.Checked); };

            foreach (RadioButton radio in new[] { _targetPoint, _targetCenter, _targetCursor, _automatic, _holdMode })
                radio.CheckedChanged += (s, e) => { if (((RadioButton)s!).Checked) ReadControls(); };
            foreach (NumericUpDown number in new[] { _tolerance, _minPercent, _interval, _delay, _maxClicks, _still, _keyboardStill })
                number.ValueChanged += (s, e) => ReadControls();
            _returnMouse.CheckedChanged += (s, e) => ReadControls();
            foreach (ComboBox combo in new[] { _button, _double, _holdKey, _toggleKey, _stopKey })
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
            _follow.Checked = p.FollowWindow;
            _tolerance.Value = p.Tolerance;
            _minPercent.Value = p.MinPercent;
            _targetPoint.Checked = p.Target == ClickTarget.FixedPoint;
            _targetCenter.Checked = p.Target == ClickTarget.ZoneCenter;
            _targetCursor.Checked = p.Target == ClickTarget.Cursor;
            _button.SelectedIndex = (int)p.Button;
            _double.SelectedIndex = p.DoubleClick ? 1 : 0;
            _returnMouse.Checked = p.ReturnMouse;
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
            _loading = false;
            ShowColors();
            Apply();
        }

        private void ReadControls()
        {
            if (_loading) return;
            Profile p = Current;
            p.Tolerance = (int)_tolerance.Value;
            p.MinPercent = (int)_minPercent.Value;
            p.Target = _targetPoint.Checked ? ClickTarget.FixedPoint : _targetCenter.Checked ? ClickTarget.ZoneCenter : ClickTarget.Cursor;
            p.Button = (ClickButton)_button.SelectedIndex;
            p.DoubleClick = _double.SelectedIndex == 1;
            p.ReturnMouse = _returnMouse.Checked;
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
            Apply();
            if (keysChanged) RegisterHotkeys();
        }

        /// <summary>Pasa el perfil actual al motor, lo guarda y pone al día los textos.</summary>
        private void Apply()
        {
            Profile p = Current;
            _engine.Configure(new EngineConfig(p, _settings.ToggleKey, _settings.StopKey));
            SaveSoon();

            ZoneArea[] zones = p.Zones;
            for (int i = 0; i < zones.Length; i++)
            {
                _zones[i].ShowZone(zones[i]);
                _pointText[i].Text = zones[i].HasPoint ? zones[i].PointX + ", " + zones[i].PointY : "Sin marcar";
                _pickPoint[i].Enabled = p.Target == ClickTarget.FixedPoint && zones[i].Exists;
            }
            _follow.Enabled = zones.Any(z => z.Window != null);
            _still.Enabled = _returnMouse.Enabled = p.Target != ClickTarget.Cursor;
            _holdKey.Enabled = p.Mode == ClickMode.HoldKey;
            double perSecond = 1000.0 / p.IntervalMs;
            _rateText.Text = perSecond >= 1 ? "≈ " + perSecond.ToString("0.#") + " por segundo"
                : "= " + (p.IntervalMs / 1000.0).ToString("0.#") + " segundos";
        }

        private void ShowColors()
        {
            _colors.SuspendLayout();
            foreach (Control old in _colors.Controls.Cast<Control>().ToArray()) old.Dispose();
            if (Current.Colors.Count == 0) _colors.Controls.Add(Theme.Label("Ningún color todavía.", true));
            foreach (string hex in Current.Colors.ToArray())
            {
                ColorMatch.TryParse(hex, out int rgb);
                Color color = Color.FromArgb(255, Color.FromArgb(rgb));
                // El texto va en negro o blanco según lo claro que sea el fondo.
                bool light = color.R * 299 + color.G * 587 + color.B * 114 > 140000;
                Button chip = Theme.Button(hex + "  ×");
                chip.BackColor = color;
                chip.ForeColor = light ? Color.Black : Color.White;
                chip.AccessibleName = "Quitar el color " + hex;
                chip.Margin = new Padding(0, 0, 6, 4);
                chip.Click += (s, e) =>
                {
                    Current.Colors.Remove(hex);
                    // El botón no puede destruirse dentro de su propio clic.
                    BeginInvoke(new Action(ShowColors));
                    Apply();
                };
                _colors.Controls.Add(chip);
            }
            _colors.ResumeLayout();
        }

        private void AddColor(int rgb)
        {
            string hex = ColorMatch.ToHex(rgb);
            if (Current.Colors.Contains(hex)) return;
            Current.Colors.Add(hex);
            ShowColors();
            Apply();
        }

        // ---------- Elegir sobre la pantalla ----------

        /// <summary>Oculta el programa, congela la pantalla y deja elegir. onPicked se llama aún oculto.</summary>
        private void Pick(PickMode mode, int zone, Action<PickerForm> onPicked)
        {
            if (_picking) return;
            _picking = true;
            _engine.Stop();
            foreach (ZoneFrame frame in _frames) frame.Hide();
            Hide();
            try
            {
                // Deja tiempo a la animación de Windows: si no, saldríamos en la captura.
                Application.DoEvents();
                Thread.Sleep(250);
                using (var picker = new PickerForm(mode, zone + 1))
                {
                    DialogResult result = picker.ShowDialog();
                    picker.Hide();
                    Application.DoEvents();
                    if (result == DialogResult.OK) onPicked(picker);
                }
            }
            finally
            {
                _picking = false;
                Show();
                Activate();
            }
        }

        private void PickZone(int index) => Pick(PickMode.Zone, index, picker =>
        {
            ZoneArea zone = Current.Zones[index];
            // El punto fijo se guarda relativo a la posición anterior de la ventana: hay que ponerlo al día.
            Point offset = CurrentOffset(zone);
            zone.PointX += offset.X;
            zone.PointY += offset.Y;
            Rectangle z = picker.PickedZone;
            zone.X = z.X;
            zone.Y = z.Y;
            zone.Width = z.Width;
            zone.Height = z.Height;
            zone.Window = Native.Windows.Describe(new Point(z.X + z.Width / 2, z.Y + z.Height / 2));
            Apply();
        });

        private void RemoveZone(int index)
        {
            _engine.Stop();
            ZoneArea zone = Current.Zones[index];
            zone.Width = zone.Height = 0;
            zone.HasPoint = false;
            zone.Window = null;
            Apply();
        }

        private void PickColor() => Pick(PickMode.Color, 0, picker => AddColor(picker.PickedColor));

        private void PickPoint(int index) => Pick(PickMode.Point, index, picker =>
        {
            ZoneArea zone = Current.Zones[index];
            Point offset = CurrentOffset(zone);
            zone.PointX = picker.PickedPoint.X - offset.X;
            zone.PointY = picker.PickedPoint.Y - offset.Y;
            zone.HasPoint = true;
            Apply();
        });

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

        /// <summary>Cuánto se ha movido la ventana seguida desde que se eligió la zona.</summary>
        private Point CurrentOffset(ZoneArea zone) => Current.FollowWindow ? WindowOffset(zone) : Point.Empty;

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
            if (Current.Target != ClickTarget.Cursor && Current.Zones.Any(IsBlockedByAdministrator))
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
            Point target = Current.Target == ClickTarget.FixedPoint ? new Point(zone.PointX, zone.PointY)
                : new Point(zone.X + zone.Width / 2, zone.Y + zone.Height / 2);
            target.Offset(CurrentOffset(zone));
            return Native.Windows.IsMorePrivilegedAt(target);
        }

        private string? WhatIsMissing()
        {
            Profile p = Current;
            if (!p.Zone1.Exists) return "Primero elige la zona 1.";
            if (p.Colors.Count == 0) return "Primero añade al menos un color que active los clics.";
            if (p.Target != ClickTarget.FixedPoint) return null;
            for (int i = 0; i < p.Zones.Length; i++)
            {
                ZoneArea zone = p.Zones[i];
                if (!zone.Exists) continue;
                if (!zone.HasPoint) return "Primero marca el punto " + (i + 1) + ": dónde hay que hacer clic para la zona " + (i + 1) + ".";
                if (PanicCorner.Contains(new Point(zone.PointX, zone.PointY), Engine.ScreenCorners()))
                    return "El punto " + (i + 1) + " está en la esquina superior izquierda, que sirve para la parada de emergencia. Marca otro.";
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
                    detail = status.ActiveZone == 0 && status.Zones[1].ColorPresent ? "La zona 2 también tiene el color: espera su turno."
                        : status.ActiveZone == 1 ? "Si la zona 1 recupera el color, vuelve a ella." : "El color está en la zona.";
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
                    detail = "Se activará cuando aparezca en una zona.";
                    break;
                default:
                    color = Theme.Stopped;
                    title = "Parado";
                    detail = running ? "Arrancando…" : _engine.StopReason ?? "Pulsa " + KeyChoice.NameOf(_settings.ToggleKey) + " o Iniciar para empezar.";
                    break;
            }
            // Un problema en una zona se avisa siempre, aunque la otra siga funcionando.
            int failing = Array.FindIndex(status.Zones, z => z.Problem != null);
            if (status.Problem != null) detail = status.Problem;
            else if (failing >= 0) detail = "Zona " + (failing + 1) + ": " + status.Zones[failing].Problem;

            SetText(_stateText, title);
            SetText(_detailText, detail);
            SetText(_clicksText, status.Clicks == 1 ? "1 clic" : status.Clicks.ToString("N0") + " clics");
            SetText(_startButton, (running ? "Pausar" : "Iniciar") + " (" + KeyChoice.NameOf(_settings.ToggleKey) + ")");
            if (_banner.BackColor != color) _banner.BackColor = color;

            for (int i = 0; i < _zones.Length; i++)
            {
                ZoneStatus zone = status.Zones[i];
                _zones[i].ShowReading(zone, p.MinPercent, p.Colors.Count > 0);
                // El marco solo se ve en marcha. En verde señala la zona que se está pulsando.
                bool framed = running && p.Zones[i].Exists;
                Color border = state == EngineState.Clicking && status.ActiveZone == i ? Theme.Clicking : Theme.Accent;
                if (!_picking) _frames[i].Surround(framed ? zone.Area : Rectangle.Empty, status.Zones[1 - i].Area, border);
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
            SaveNow();
            base.OnFormClosed(e);
        }
    }
}
