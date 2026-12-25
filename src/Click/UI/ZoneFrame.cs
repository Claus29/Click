using System.Drawing;
using System.Windows.Forms;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    /// <summary>
    /// Borde alrededor de la zona. Va por fuera, así que nunca sale en la lectura,
    /// y los clics lo atraviesan.
    /// </summary>
    internal sealed class ZoneFrame : Form
    {
        private const int Gap = 1, Thickness = 3;
        private Rectangle _zone;

        public ZoneFrame()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Opacity = 0.9;
            Text = "Click: zona";
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
                return p;
            }
        }

        public void Surround(Rectangle zone, Color color)
        {
            if (BackColor != color) BackColor = color;
            if (zone.IsEmpty)
            {
                if (Visible) Hide();
                return;
            }
            if (zone != _zone)
            {
                Rectangle outer = Rectangle.Inflate(zone, Gap + Thickness, Gap + Thickness);
                Rectangle hole = new Rectangle(Thickness, Thickness, zone.Width + 2 * Gap, zone.Height + 2 * Gap);
                var ring = new Region(new Rectangle(Point.Empty, outer.Size));
                ring.Exclude(hole);
                // Primero se quita el recorte viejo: nunca debe tapar la zona ni un instante.
                if (Visible && zone.Size != _zone.Size) Hide();
                Region? old = Region;
                Region = ring;
                old?.Dispose();
                Bounds = outer;
                _zone = zone;
            }
            if (!Visible) Show();
        }
    }
}
