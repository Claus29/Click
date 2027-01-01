using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using ClickPorColor.Core;

namespace ClickPorColor.UI
{
    internal enum PickMode { Zone, Color, Point }

    /// <summary>
    /// Congela la pantalla y deja marcar sobre ella una zona, un color o un punto.
    /// Todas las coordenadas son píxeles reales del escritorio completo.
    /// </summary>
    internal sealed class PickerForm : Form
    {
        private const int LoupeCells = 13, LoupeCellSize = 11;
        private static readonly Size LoupeSize = new Size(LoupeCells * LoupeCellSize + 2, LoupeCells * LoupeCellSize + 26);

        private readonly PickMode _mode;
        private readonly int _zoneNumber;
        private readonly Rectangle _desktop, _allowed;
        private readonly Bitmap _screen;
        private readonly Bitmap? _dark;
        private readonly Font _font = new Font("Segoe UI", 10f, FontStyle.Bold);
        private Point _cursor;
        private Point? _dragStart;

        public Rectangle PickedZone { get; private set; }
        public Point PickedPoint { get; private set; }
        public int PickedColor { get; private set; }

        /// <param name="window">Imagen de la única ventana donde se puede elegir, o null para toda la pantalla.</param>
        /// <param name="windowArea">Lo que ocupa esa ventana.</param>
        public PickerForm(PickMode mode, int zoneNumber, Bitmap? window = null, Rectangle windowArea = default)
        {
            _mode = mode;
            _zoneNumber = zoneNumber;
            _desktop = SystemInformation.VirtualScreen;
            _screen = new Bitmap(_desktop.Width, _desktop.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(_screen))
                g.CopyFromScreen(_desktop.Location, Point.Empty, _desktop.Size);

            _allowed = new Rectangle(Point.Empty, _desktop.Size);
            if (window != null)
            {
                // Se enseña tal como la ve Click, aunque en la pantalla la tape otra.
                windowArea.Offset(-_desktop.X, -_desktop.Y);
                using (Graphics g = Graphics.FromImage(_screen)) g.DrawImageUnscaled(window, windowArea.Location);
                _allowed.Intersect(windowArea);
            }
            if (mode == PickMode.Zone || window != null)
            {
                _dark = new Bitmap(_screen);
                using (Graphics g = Graphics.FromImage(_dark))
                using (var shade = new SolidBrush(Color.FromArgb(window != null ? 190 : 130, 0, 0, 0)))
                {
                    if (window != null) g.ExcludeClip(_allowed);
                    g.FillRectangle(shade, 0, 0, _dark.Width, _dark.Height);
                }
            }

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            Text = "Click: elegir";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            Bounds = _desktop;
            _cursor = ToLocal(Native.Mouse.Position);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Bounds = _desktop;
            Activate();
        }

        private Point ToLocal(Point p) => new Point(p.X - _desktop.X, p.Y - _desktop.Y);

        private static Rectangle Between(Point a, Point b) => Rectangle.FromLTRB(
            Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Escape) DialogResult = DialogResult.Cancel;
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                DialogResult = DialogResult.Cancel;
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            MoveCursor(e.Location);
            if (_mode == PickMode.Zone) _dragStart = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e) => MoveCursor(e.Location);

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            MoveCursor(e.Location);
            if (_mode == PickMode.Zone)
            {
                if (!(_dragStart is Point start)) return;
                Rectangle zone = Between(start, _cursor);
                _dragStart = null;
                if (zone.Width < 3 || zone.Height < 3)
                {
                    Invalidate(); // clic sin arrastrar: se vuelve a intentar
                    return;
                }
                zone.Offset(_desktop.Location);
                PickedZone = zone;
            }
            PickedPoint = new Point(_cursor.X + _desktop.X, _cursor.Y + _desktop.Y);
            PickedColor = _screen.GetPixel(_cursor.X, _cursor.Y).ToArgb() & 0xFFFFFF;
            // Se acepta al soltar el botón para que el programa de debajo no reciba medio clic.
            DialogResult = DialogResult.OK;
        }

        private void MoveCursor(Point p)
        {
            p.X = Math.Max(_allowed.Left, Math.Min(_allowed.Right - 1, p.X));
            p.Y = Math.Max(_allowed.Top, Math.Min(_allowed.Bottom - 1, p.Y));
            InvalidateDynamic();
            _cursor = p;
            InvalidateDynamic();
        }

        private void InvalidateDynamic()
        {
            Invalidate(Rectangle.Inflate(LoupeBounds(), 2, 2));
            Invalidate(HintBounds());
            if (_dragStart is Point start) Invalidate(Rectangle.Inflate(Between(start, _cursor), 3, 3));
        }

        private Rectangle ScreenAtCursor()
        {
            Rectangle s = Screen.FromPoint(new Point(_cursor.X + _desktop.X, _cursor.Y + _desktop.Y)).Bounds;
            s.Offset(-_desktop.X, -_desktop.Y);
            return s;
        }

        private Rectangle LoupeBounds()
        {
            Rectangle s = ScreenAtCursor();
            int x = _cursor.X + 24, y = _cursor.Y + 24;
            if (x + LoupeSize.Width > s.Right) x = _cursor.X - 24 - LoupeSize.Width;
            if (y + LoupeSize.Height > s.Bottom) y = _cursor.Y - 24 - LoupeSize.Height;
            return new Rectangle(new Point(x, y), LoupeSize);
        }

        private Rectangle HintBounds()
        {
            Rectangle s = ScreenAtCursor();
            Size size = TextRenderer.MeasureText(Hint, _font) + new Size(32, 18);
            // Si el ratón está arriba, el aviso baja para no estorbar.
            int y = _cursor.Y < s.Y + s.Height / 4 ? s.Bottom - size.Height - 80 : s.Y + 40;
            return new Rectangle(s.X + (s.Width - size.Width) / 2, y, size.Width, size.Height);
        }

        private string Hint =>
            _mode == PickMode.Zone ? "Arrastra para marcar la zona " + _zoneNumber + "  ·  Esc: cancelar"
            : _mode == PickMode.Color ? "Haz clic sobre el color que activa la zona " + _zoneNumber + "  ·  Esc: cancelar"
            : "Haz clic donde hay que pulsar para la zona " + _zoneNumber + "  ·  Esc: cancelar";

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(_dark ?? _screen, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);

            Rectangle selection = Rectangle.Empty;
            if (_dragStart is Point start)
            {
                selection = Between(start, _cursor);
                g.DrawImage(_screen, selection, selection, GraphicsUnit.Pixel);
            }
            g.CompositingMode = CompositingMode.SourceOver;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            if (!selection.IsEmpty)
                using (var pen = new Pen(Theme.Accent, 2))
                    g.DrawRectangle(pen, Rectangle.Inflate(selection, 1, 1));

            DrawHint(g);
            DrawLoupe(g, selection);
        }

        private void DrawHint(Graphics g)
        {
            Rectangle r = HintBounds();
            using (var back = new SolidBrush(Color.FromArgb(32, 36, 44))) g.FillRectangle(back, r);
            TextRenderer.DrawText(g, Hint, _font, r, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void DrawLoupe(Graphics g, Rectangle selection)
        {
            Rectangle r = LoupeBounds();
            using (var back = new SolidBrush(Color.FromArgb(32, 36, 44))) g.FillRectangle(back, r);
            for (int cy = 0; cy < LoupeCells; cy++)
            {
                for (int cx = 0; cx < LoupeCells; cx++)
                {
                    int px = _cursor.X + cx - LoupeCells / 2, py = _cursor.Y + cy - LoupeCells / 2;
                    if (px < 0 || py < 0 || px >= _screen.Width || py >= _screen.Height) continue;
                    using (var b = new SolidBrush(_screen.GetPixel(px, py)))
                        g.FillRectangle(b, r.X + 1 + cx * LoupeCellSize, r.Y + 1 + cy * LoupeCellSize, LoupeCellSize, LoupeCellSize);
                }
            }
            int center = LoupeCells / 2 * LoupeCellSize + 1;
            g.DrawRectangle(Pens.Black, r.X + center - 1, r.Y + center - 1, LoupeCellSize + 1, LoupeCellSize + 1);
            g.DrawRectangle(Pens.White, r.X + center, r.Y + center, LoupeCellSize - 1, LoupeCellSize - 1);

            string text = _mode == PickMode.Color ? ColorMatch.ToHex(_screen.GetPixel(_cursor.X, _cursor.Y).ToArgb())
                : !selection.IsEmpty ? selection.Width + " × " + selection.Height
                : (_cursor.X + _desktop.X) + ", " + (_cursor.Y + _desktop.Y);
            TextRenderer.DrawText(g, text, _font, new Rectangle(r.X, r.Bottom - 24, r.Width, 23), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _screen.Dispose();
                _dark?.Dispose();
                _font.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
