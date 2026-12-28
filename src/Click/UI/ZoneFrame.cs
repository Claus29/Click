using System;
using System.Drawing;
using System.Windows.Forms;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    /// <summary>
    /// Borde numerado alrededor de una zona. Va por fuera y nunca pisa ninguna de las zonas,
    /// así que no sale en las lecturas. Los clics lo atraviesan.
    /// </summary>
    internal sealed class ZoneFrame : Form
    {
        private const int Gap = 1, Thickness = 3, Around = Gap + Thickness;
        private static readonly Size NumberSize = new Size(18, 18);

        private readonly string _number;
        private readonly Font _font = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private Rectangle _zone, _other;
        private IntPtr _lastActive;

        public ZoneFrame(int number)
        {
            _number = number.ToString();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Opacity = 0.9;
            Text = "Click: zona " + number;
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

        /// <summary>Rodea la zona sin tapar la otra. Con una zona vacía, se esconde.</summary>
        public void Surround(Rectangle zone, Rectangle other, Color color)
        {
            if (BackColor != color) BackColor = color;
            if (zone.IsEmpty)
            {
                if (Visible) Hide();
                return;
            }
            if (zone != _zone || other != _other)
            {
                var ring = Rectangle.Inflate(zone, Around, Around);
                var outer = new Rectangle(ring.X, ring.Y - NumberSize.Height, Math.Max(ring.Width, NumberSize.Width), ring.Height + NumberSize.Height);
                var region = new Region(new Rectangle(0, NumberSize.Height, ring.Width, ring.Height));
                region.Union(new Rectangle(Point.Empty, NumberSize));
                foreach (Rectangle keep in new[] { zone, other })
                {
                    if (keep.IsEmpty) continue;
                    Rectangle hole = Rectangle.Inflate(keep, Gap, Gap);
                    hole.Offset(-outer.X, -outer.Y);
                    region.Exclude(hole);
                }
                // Se esconde mientras cambia: nunca debe tapar una zona ni un instante.
                if (Visible) Hide();
                Region? old = Region;
                Region = region;
                old?.Dispose();
                Bounds = outer;
                _zone = zone;
                _other = other;
            }
            bool appears = !Visible;
            if (appears) Show();

            // Algunos programas (sobre todo juegos) se ponen por encima de todo al activarse.
            IntPtr active = Win32.GetForegroundWindow();
            if (appears || active != _lastActive)
                Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOSIZE | Win32.SWP_NOMOVE | Win32.SWP_NOACTIVATE);
            _lastActive = active;
        }

        protected override void OnPaint(PaintEventArgs e) =>
            TextRenderer.DrawText(e.Graphics, _number, _font, new Rectangle(Point.Empty, NumberSize), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        protected override void Dispose(bool disposing)
        {
            if (disposing) _font.Dispose();
            base.Dispose(disposing);
        }
    }
}
