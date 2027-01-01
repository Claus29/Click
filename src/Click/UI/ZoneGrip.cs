using System;
using System.Drawing;
using System.Windows.Forms;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    /// <summary>
    /// Asa casi invisible sobre una zona. Solo existe mientras se mantiene la tecla de mover o la de desactivar: recoge el ratón
    /// para que lo que se haga sobre ella no llegue al programa de debajo.
    /// </summary>
    internal sealed class ZoneGrip : Form
    {
        private Rectangle _zone;
        private Point? _from;
        private Size _moved;
        private bool _dragging, _twice, _draggable = true;

        /// <summary>Cuánto se ha arrastrado desde el principio.</summary>
        public event Action<Size>? Dragged;
        public event Action? Dropped;
        /// <summary>Un clic sin arrastrar.</summary>
        public event Action? Clicked;
        /// <summary>Doble clic en este punto de la pantalla.</summary>
        public event Action<Point>? DoubleClicked;

        public ZoneGrip()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            // Lo mínimo que no es 0 (1 de 255): con 0, los clics la atravesarían.
            Opacity = 0.005;
            Cursor = Cursors.SizeAll;
            Text = "Click: mover zona";
        }

        /// <summary>true mientras el usuario tiene el botón pulsado en ella.</summary>
        public bool Pressed => _from != null;

        /// <summary>false si solo sirve para hacer clic: moverse un poco al pulsar no lo estropea.</summary>
        public bool Draggable
        {
            set
            {
                if (_draggable == value) return;
                _draggable = value;
                Cursor = value ? Cursors.SizeAll : Cursors.Hand;
            }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                // No con la propiedad TopMost: al mostrarse, WinForms le daría el foco y se lo quitaría al programa activo.
                p.ExStyle |= Win32.WS_EX_TOPMOST | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
                // No con ShowInTaskbar: WinForms le pondría una ventana dueña oculta, y no se podría dejar debajo de otras.
                p.ExStyle &= ~Win32.WS_EX_APPWINDOW;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            // Pulsar aquí no le quita el foco al programa que se esté usando.
            if (m.Msg == Win32.WM_MOUSEACTIVATE) m.Result = (IntPtr)Win32.MA_NOACTIVATE;
            else base.WndProc(ref m);
        }

        /// <summary>Cubre la zona, su marco y su número. Con una zona vacía, se esconde.</summary>
        /// <param name="window">La ventana sobre la que se queda, o cero para estar por encima de todo.</param>
        public void Cover(Rectangle zone, Size numberSize, IntPtr window)
        {
            if (zone.IsEmpty)
            {
                if (Visible) Hide();
                return;
            }
            if (zone != _zone)
            {
                Rectangle outer = ZoneFrame.OuterOf(zone, numberSize);
                if (zone.Size != _zone.Size)
                {
                    Region? old = Region;
                    Region = ZoneFrame.ShapeOf(zone, numberSize);
                    old?.Dispose();
                }
                Bounds = outer;
                _zone = zone;
            }
            if (window != IntPtr.Zero) Overlay.JustAbove(this, window);
            else Overlay.OnTop(this);
            if (Visible) return;
            Show();
            if (window != IntPtr.Zero) Overlay.JustAbove(this, window);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _twice = e.Clicks == 2;
            _from = Native.Mouse.Position;
            _moved = Size.Empty;
            _dragging = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_draggable || !(_from is Point from)) return;
            Point now = Native.Mouse.Position;
            var moved = new Size(now.X - from.X, now.Y - from.Y);
            // Un temblor al hacer doble clic no debe mover la zona.
            Size slack = SystemInformation.DragSize;
            if (!_dragging && Math.Abs(moved.Width) < slack.Width && Math.Abs(moved.Height) < slack.Height) return;
            _dragging = true;
            if (moved == _moved) return;
            _moved = moved;
            Dragged?.Invoke(moved);
        }

        // Se actúa al soltar el botón, para que el programa de debajo no reciba medio clic.
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Finish(true);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) Finish(false);
        }

        private void Finish(bool released)
        {
            if (!(_from is Point from)) return;
            _from = null;
            if (_dragging) Dropped?.Invoke();
            else if (released)
            {
                Clicked?.Invoke();
                if (_twice) DoubleClicked?.Invoke(from);
            }
        }
    }
}
