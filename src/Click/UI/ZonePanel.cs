using System.Drawing;
using System.Windows.Forms;
using ClickPorColor.Core;

namespace ClickPorColor.UI
{
    /// <summary>Sitio y lectura en vivo de la zona elegida en la lista.</summary>
    internal sealed class ZonePanel : TableLayoutPanel
    {
        private const int PreviewWidth = 172, TextWidth = 176;

        public readonly Button Pick = Theme.Button("Cambiar sitio");
        private readonly Label _size = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 1, 0, 1) };
        private readonly Label _levelText = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(0, 1, 0, 0) };
        private readonly ZonePreview _preview = new ZonePreview { Size = new Size(PreviewWidth, 66), Margin = new Padding(0, 0, 10, 4) };
        private readonly LevelBar _level = new LevelBar { Width = PreviewWidth + 10 + TextWidth, Margin = new Padding(0, 0, 0, 4) };

        public ZonePanel()
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ColumnCount = 2;
            Margin = Padding.Empty;
            Pick.Margin = new Padding(0, 0, 0, 2);
            FlowLayoutPanel text = Theme.Row(Pick, _size, _levelText);
            text.FlowDirection = FlowDirection.TopDown;
            Controls.Add(_preview, 0, 0);
            Controls.Add(text, 1, 0);
            Controls.Add(_level, 0, 1);
            SetColumnSpan(_level, 2);
        }

        public void ShowZone(ZoneArea? zone) =>
            _size.Text = zone == null || !zone.Exists ? "Sin elegir" : zone.Width + " × " + zone.Height + " píxeles";

        public void ShowReading(ZoneStatus status, ZoneArea? zone)
        {
            _preview.Set(status.Preview, status.PreviewSize);
            _level.Set(status.Preview == null ? 0 : status.Fraction, zone?.MinPercent ?? 50);
            string text = status.Preview == null || zone == null || zone.Colors.Count == 0 ? "Color detectado: —"
                : "Color detectado: " + (status.Fraction * 100).ToString("0") + " %";
            if (_levelText.Text != text) _levelText.Text = text;
        }
    }
}
