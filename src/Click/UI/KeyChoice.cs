using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace ClickPorColor.UI
{
    /// <summary>
    /// Teclas que se pueden elegir. Es una lista cerrada a propósito: una letra como tecla global
    /// dejaría de poder escribirse en el resto de programas.
    /// </summary>
    internal sealed class KeyChoice
    {
        public readonly int Code;
        private readonly string _name;

        private KeyChoice(int code, string name)
        {
            Code = code;
            _name = name;
        }

        public override string ToString() => _name;

        // F12 la reserva Windows para depuradores.
        public static readonly KeyChoice[] Global = Enumerable.Range(1, 11)
            .Select(n => new KeyChoice(0x6F + n, "F" + n))
            .Concat(new[]
            {
                new KeyChoice(0x13, "Pausa"), new KeyChoice(0x91, "Bloq Despl"), new KeyChoice(0x2D, "Insert"),
                new KeyChoice(0x24, "Inicio"), new KeyChoice(0x23, "Fin"),
                new KeyChoice(0x21, "Re Pág"), new KeyChoice(0x22, "Av Pág")
            }).ToArray();

        /// <summary>Para mantener pulsada valen también las que no bloquean nada.</summary>
        public static readonly KeyChoice[] Hold = Global.Concat(new[]
        {
            new KeyChoice(0x11, "Ctrl"), new KeyChoice(0x10, "Mayús"), new KeyChoice(0x12, "Alt"),
            new KeyChoice(0x20, "Espacio"), new KeyChoice(0x04, "Botón central del ratón"),
            new KeyChoice(0x05, "Botón lateral 1 del ratón"), new KeyChoice(0x06, "Botón lateral 2 del ratón")
        }).ToArray();

        /// <summary>Para mover o desactivar zonas: teclas que por sí solas no hacen nada.</summary>
        public static readonly KeyChoice[] Adjust =
        {
            new KeyChoice(0x11, "Ctrl"), new KeyChoice(0x10, "Mayús"), new KeyChoice(0x12, "Alt"), new KeyChoice(0, "Ninguna")
        };

        public static string NameOf(int code) => Hold.FirstOrDefault(k => k.Code == code)?.ToString() ?? "tecla " + code;

        public static ComboBox Combo(IEnumerable<KeyChoice> keys)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90, Margin = new Padding(0, 3, 10, 3), DropDownWidth = 170 };
            foreach (KeyChoice key in keys) combo.Items.Add(key);
            return combo;
        }

        public static void Select(ComboBox combo, int code)
        {
            combo.SelectedItem = combo.Items.Cast<KeyChoice>().FirstOrDefault(k => k.Code == code) ?? combo.Items[0];
        }
    }
}
