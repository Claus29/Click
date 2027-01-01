using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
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
        private const int RaiseMs = 500;
        private const int Gap = 1, Thickness = 3, Around = Gap + Thickness;
        private readonly string _number;
        public readonly Size NumberSize;
        private readonly Font _font = new Font("Segoe UI", 13f, FontStyle.Bold, GraphicsUnit.Pixel);
        private Rectangle _outer;
        private Rectangle[] _holes = new Rectangle[0];
        private IntPtr _lastActive;
        private readonly Stopwatch _sinceChange = new Stopwatch();

        public ZoneFrame(int number)
        {
            _number = number.ToString();
            NumberSize = new Size(_number.Length == 1 ? 18 : 8 + 8 * _number.Length, 18);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Opacity = 0.9;
            Text = "Click: zona " + number;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                // No con la propiedad TopMost: al mostrarse, WinForms le daría el foco y se lo quitaría al programa activo.
                p.ExStyle |= Win32.WS_EX_TOPMOST | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
                // No con ShowInTaskbar: WinForms le pondría una ventana dueña oculta, y no se podría dejar debajo de otras.
                p.ExStyle &= ~Win32.WS_EX_APPWINDOW;
                return p;
            }
        }

        /// <summary>Lo que ocupan el marco y su número.</summary>
        public static Rectangle OuterOf(Rectangle zone, Size number)
        {
            Rectangle ring = Rectangle.Inflate(zone, Around, Around);
            return new Rectangle(ring.X, ring.Y - number.Height, Math.Max(ring.Width, number.Width), ring.Height + number.Height);
        }

        /// <summary>El número arriba a la izquierda y, debajo, el recuadro entero. Relativo a OuterOf.</summary>
        public static Region ShapeOf(Rectangle zone, Size number)
        {
            var region = new Region(new Rectangle(0, number.Height, zone.Width + 2 * Around, zone.Height + 2 * Around));
            region.Union(new Rectangle(Point.Empty, number));
            return region;
        }

        /// <summary>Rodea la zona sin tapar las otras. Con una zona vacía, se esconde.</summary>
        /// <param name="moving">El usuario la está arrastrando: se mueve sin esconderse, para que no parpadee.</param>
        /// <param name="window">La ventana sobre la que se queda, o cero para verse por encima de todo.</param>
        public void Surround(Rectangle zone, Rectangle[] others, Color color, bool moving, IntPtr window)
        {
            if (BackColor != color) BackColor = color;
            if (zone.IsEmpty)
            {
                if (Visible) Hide();
                return;
            }
            Rectangle outer = OuterOf(zone, NumberSize);
            Rectangle[] holes = others.Concat(new[] { zone }).Select(r => Rectangle.Inflate(r, Gap, Gap)).Where(outer.IntersectsWith)
                .Select(r => new Rectangle(r.X - outer.X, r.Y - outer.Y, r.Width, r.Height)).ToArray();
            bool reshape = outer.Size != _outer.Size || !holes.SequenceEqual(_holes);
            if (reshape || outer != _outer)
            {
                // Se esconde mientras cambia: nunca debe tapar una zona ni un instante.
                if (Visible && !moving) Hide();
                if (reshape)
                {
                    Region region = ShapeOf(zone, NumberSize);
                    foreach (Rectangle hole in holes) region.Exclude(hole);
                    Region? old = Region;
                    Region = region;
                    old?.Dispose();
                }
                Bounds = outer;
                _outer = outer;
                _holes = holes;
            }
            if (window != IntPtr.Zero) Overlay.JustAbove(this, window);
            else Overlay.OnTop(this);
            bool appears = !Visible;
            if (appears) Show();
            if (window != IntPtr.Zero)
            {
                if (appears) Overlay.JustAbove(this, window);
                return;
            }

            // Algunos programas (sobre todo juegos) se ponen por encima de todo al activarse, a veces un momento después.
            IntPtr active = Win32.GetForegroundWindow();
            if (appears || active != _lastActive) _sinceChange.Restart();
            if (_sinceChange.ElapsedMilliseconds < RaiseMs)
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
