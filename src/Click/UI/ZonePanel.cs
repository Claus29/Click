using System.Drawing;
using System.Windows.Forms;
using ClickPorColor.Core;

namespace ClickPorColor.UI
{
    /// <summary>Controles y lectura en vivo de una zona.</summary>
    internal sealed class ZonePanel : TableLayoutPanel
    {
        private const int ColumnWidth = 176;

        public readonly Button Pick, Remove;
        private readonly Label _size = Theme.Label("", true);
        private readonly Label _window = new Label { AutoSize = false, AutoEllipsis = true, ForeColor = Theme.Muted, Width = ColumnWidth, Height = 18, Margin = new Padding(0, 0, 0, 6) };
        private readonly ZonePreview _preview = new ZonePreview { Size = new Size(ColumnWidth, 66), Margin = new Padding(0, 0, 0, 6) };
        private readonly LevelBar _level = new LevelBar { Width = ColumnWidth, Margin = Padding.Empty };
        private readonly Label _levelText = Theme.Label("", true);

        public ZonePanel(int number)
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ColumnCount = 1;
            Margin = new Padding(0, 0, number == 1 ? 12 : 0, 0);

            Pick = Theme.Button("Elegir zona " + number, true);
            Remove = Theme.Button("Quitar");
            // La zona 1 siempre hace falta; solo se quita la opcional.
            Remove.Visible = number > 1;
            Controls.Add(Theme.Row(Pick, Remove));
            Controls.AddRange(new Control[] { _size, _window, _preview, _level, _levelText });
            _optional = number > 1;
        }

        private readonly bool _optional;

        public void ShowZone(ZoneArea zone)
        {
            _size.Text = zone.Exists ? zone.Width + " × " + zone.Height + " píxeles" : _optional ? "Opcional, sin elegir" : "Sin elegir";
            _window.Text = zone.Window == null ? ""
                : "En: " + (zone.Window.Title.Length > 0 ? zone.Window.Title : zone.Window.Process);
            Remove.Enabled = zone.Exists;
        }

        public void ShowReading(ZoneStatus status, int minPercent, bool hasColors)
        {
            _preview.Set(status.Preview, status.PreviewSize);
            _level.Set(status.Preview == null ? 0 : status.Fraction, minPercent);
            string text = status.Preview == null || !hasColors ? "Color detectado: —"
                : "Color detectado: " + (status.Fraction * 100).ToString("0") + " %";
            if (_levelText.Text != text) _levelText.Text = text;
        }
    }
}
