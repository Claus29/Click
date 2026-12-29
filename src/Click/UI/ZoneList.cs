using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ClickPorColor.Core;

namespace ClickPorColor.UI
{
    /// <summary>Lista de zonas por orden de prioridad, con sus colores y lo que se detecta en cada una.</summary>
    internal sealed class ZoneList : ListBox
    {
        private const int MaxSwatches = 5;

        private sealed class Row
        {
            public int Number;
            public string Place = "";
            public Color[] Colors = new Color[0];
            public string Reading = "";
            public Color Mark = Theme.Stopped;
            public bool Off;
            /// <summary>Lo que leen los lectores de pantalla.</summary>
            public override string ToString() => "Zona " + Number + ", " + Place + ", " + Reading;
        }

        public ZoneList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.FixedSingle;
            IntegralHeight = false;
            AccessibleName = "Zonas";
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            FitRows();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            FitRows();
        }

        private void FitRows() => ItemHeight = Font.Height + LogicalToDeviceUnits(8);

        /// <summary>Pone al día las filas y deja elegida la indicada.</summary>
        public void ShowZones(IReadOnlyList<ZoneArea> zones, int selected)
        {
            BeginUpdate();
            while (Items.Count > zones.Count) Items.RemoveAt(Items.Count - 1);
            while (Items.Count < zones.Count) Items.Add(new Row { Number = Items.Count + 1 });
            for (int i = 0; i < zones.Count; i++)
            {
                var row = (Row)Items[i];
                row.Place = PlaceOf(zones[i]);
                row.Colors = zones[i].Colors.Select(Swatch).ToArray();
                row.Off = zones[i].Off;
            }
            SelectedIndex = Math.Min(selected, zones.Count - 1);
            EndUpdate();
            Invalidate();
        }

        public static Color Swatch(string hex)
        {
            ColorMatch.TryParse(hex, out int rgb);
            return Color.FromArgb(255, Color.FromArgb(rgb));
        }

        private static string PlaceOf(ZoneArea zone)
        {
            if (!zone.Exists) return "Sin elegir";
            string size = zone.Width + " × " + zone.Height;
            if (zone.Window == null) return size;
            return (zone.Window.Title.Length > 0 ? zone.Window.Title : zone.Window.Process) + "  ·  " + size;
        }

        public void ShowReading(int index, ZoneStatus status, bool clicking)
        {
            if (index >= Items.Count) return;
            var row = (Row)Items[index];
            string reading = row.Off ? "Desactivada" : status.Problem != null ? "No se ve" : row.Colors.Length == 0 ? "Sin color"
                : status.Area.IsEmpty ? "—" : (status.Fraction * 100).ToString("0") + " %";
            Color mark = row.Off ? Theme.Off : clicking ? Theme.Clicking : status.ColorPresent ? Theme.Accent : Theme.Stopped;
            if (row.Reading == reading && row.Mark == mark) return;
            row.Reading = reading;
            row.Mark = mark;
            Invalidate(GetItemRectangle(index));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var row = (Row)Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Rectangle r = e.Bounds;
            int unit = LogicalToDeviceUnits(1);

            // Se pinta aparte y se copia de golpe, para que no parpadee al cambiar el porcentaje.
            using (BufferedGraphics buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, r))
            {
                Graphics g = buffer.Graphics;
                using (var back = new SolidBrush(selected ? Color.FromArgb(219, 232, 254) : Theme.Card)) g.FillRectangle(back, r);

                const TextFormatFlags middle = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                    TextFormatFlags.PreserveGraphicsTranslateTransform;
                var badge = new Rectangle(r.X + 4 * unit, r.Y + 3 * unit, 26 * unit, r.Height - 6 * unit);
                using (var b = new SolidBrush(row.Mark)) g.FillRectangle(b, badge);
                TextRenderer.DrawText(g, row.Number.ToString(), Font, badge, Color.White, middle | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

                int x = badge.Right + 6 * unit, side = r.Height - 10 * unit;
                foreach (Color color in row.Colors.Take(MaxSwatches))
                {
                    var swatch = new Rectangle(x, r.Y + 5 * unit, side, side);
                    using (var b = new SolidBrush(color)) g.FillRectangle(b, swatch);
                    using (var pen = new Pen(Theme.Muted)) g.DrawRectangle(pen, swatch.X, swatch.Y, swatch.Width - 1, swatch.Height - 1);
                    x += side + 3 * unit;
                }
                if (row.Colors.Length > MaxSwatches)
                {
                    string more = "+" + (row.Colors.Length - MaxSwatches);
                    TextRenderer.DrawText(g, more, Font, new Rectangle(x, r.Y, 30 * unit, r.Height), Theme.Muted, middle);
                    x += 28 * unit;
                }

                int readingWidth = 86 * unit;
                var place = new Rectangle(x, r.Y, r.Right - readingWidth - x, r.Height);
                TextRenderer.DrawText(g, row.Place, Font, place, row.Off ? Theme.Muted : Theme.Text, middle | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, row.Reading, Font, new Rectangle(r.Right - readingWidth, r.Y, readingWidth - 2 * unit, r.Height),
                    row.Mark == Theme.Stopped || row.Off ? Theme.Muted : row.Mark, middle | TextFormatFlags.Right);
                if ((e.State & DrawItemState.Focus) != 0) ControlPaint.DrawFocusRectangle(g, r);
                buffer.Render();
            }
        }
    }
}
