using System.Drawing;
using System.Windows.Forms;

namespace ClickPorColor.UI
{
    internal static class Theme
    {
        public static readonly Color Back = Color.FromArgb(241, 243, 246);
        public static readonly Color Card = Color.White;
        public static readonly Color Text = Color.FromArgb(32, 36, 44);
        public static readonly Color Muted = Color.FromArgb(98, 106, 120);
        public static readonly Color Border = Color.FromArgb(205, 210, 218);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color Stopped = Color.FromArgb(82, 90, 104);
        /// <summary>Zona desactivada.</summary>
        public static readonly Color Off = Color.FromArgb(140, 146, 156);
        public static readonly Color Clicking = Color.FromArgb(21, 128, 61);
        public static readonly Color Warning = Color.FromArgb(180, 83, 9);

        public static Button Button(string text, bool primary = false)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat, Padding = new Padding(6, 2, 6, 2), Margin = new Padding(0, 3, 6, 3),
                BackColor = primary ? Accent : Card, ForeColor = primary ? Color.White : Text,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Border;
            if (primary)
            {
                b.EnabledChanged += (s, e) =>
                {
                    b.BackColor = b.Enabled ? Accent : Back;
                    b.FlatAppearance.BorderColor = b.Enabled ? Accent : Border;
                };
            }
            return b;
        }

        public static Label Label(string text, bool muted = false) => new Label
        {
            Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 6),
            ForeColor = muted ? Muted : Text
        };

        public static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
                Margin = Padding.Empty, Anchor = AnchorStyles.Left
            };
            row.Controls.AddRange(controls);
            return row;
        }

        /// <summary>Tarjeta blanca con título y filas una debajo de otra.</summary>
        public static Control Section(string title, params Control[] rows) => Section(new Label { Text = title }, rows);

        public static Control Section(Label title, params Control[] rows)
        {
            var card = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                BackColor = Card, Padding = new Padding(12, 8, 12, 8), Margin = new Padding(0, 0, 0, 10),
                Dock = DockStyle.Fill
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            title.AutoSize = true;
            title.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            title.Margin = new Padding(0, 0, 0, 4);
            card.Controls.Add(title);
            card.Controls.AddRange(rows);
            return card;
        }
    }

    /// <summary>Ventanita que pide un texto.</summary>
    internal sealed class InputDialog : Form
    {
        private readonly TextBox _box = new TextBox { Width = 290, Margin = new Padding(0, 2, 0, 10) };

        private InputDialog(string title, string prompt, string value)
        {
            Text = title;
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Theme.Card;

            Button ok = Theme.Button("Aceptar", true), cancel = Theme.Button("Cancelar");
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok;
            CancelButton = cancel;
            _box.Text = value;

            var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(14) };
            layout.Controls.Add(Theme.Label(prompt));
            layout.Controls.Add(_box);
            layout.Controls.Add(Theme.Row(ok, cancel));
            Controls.Add(layout);
        }

        public static string? Ask(IWin32Window owner, string title, string prompt, string value = "")
        {
            using (var dialog = new InputDialog(title, prompt, value))
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog._box.Text.Trim() : null;
        }
    }
}
