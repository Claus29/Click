using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ClickPorColor.UI
{
    /// <summary>Barra que compara el color detectado con el mínimo exigido.</summary>
    internal sealed class LevelBar : Control
    {
        private double _value;
        private int _threshold = 50;

        public LevelBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Height = 14;
        }

        public void Set(double fraction, int thresholdPercent)
        {
            if (_value == fraction && _threshold == thresholdPercent) return;
            _value = fraction;
            _threshold = thresholdPercent;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(226, 230, 236));
            using (var b = new SolidBrush(_value * 100 >= _threshold ? Theme.Clicking : Theme.Muted))
                g.FillRectangle(b, 0, 0, (int)Math.Round(Width * _value), Height);
            int mark = Math.Min(Width - 2, Width * _threshold / 100);
            using (var b = new SolidBrush(Theme.Text)) g.FillRectangle(b, mark, 0, 2, Height);
        }
    }

    /// <summary>Lo que el programa ve ahora mismo dentro de la zona.</summary>
    internal sealed class ZonePreview : Control
    {
        private Bitmap? _image;
        private int[]? _pixels;

        public ZonePreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(226, 230, 236);
        }

        public void Set(int[]? pixels, Size size)
        {
            if (ReferenceEquals(pixels, _pixels)) return;
            _pixels = pixels;
            _image?.Dispose();
            _image = null;
            if (pixels != null)
            {
                _image = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
                BitmapData data = _image.LockBits(new Rectangle(Point.Empty, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                System.Runtime.InteropServices.Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                _image.UnlockBits(data);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (_image == null)
            {
                TextRenderer.DrawText(g, "Sin imagen", Font, ClientRectangle, Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            double scale = Math.Min(Width / (double)_image.Width, Height / (double)_image.Height);
            int w = Math.Max(1, (int)(_image.Width * scale)), h = Math.Max(1, (int)(_image.Height * scale));
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(_image, (Width - w) / 2, (Height - h) / 2, w, h);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _image?.Dispose();
            base.Dispose(disposing);
        }
    }
}
