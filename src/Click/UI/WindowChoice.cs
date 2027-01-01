using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.Native;

namespace ClickPorColor.UI
{
    /// <summary>Una opción de la lista de ventanas: una ventana abierta o toda la pantalla.</summary>
    internal sealed class WindowChoice
    {
        private const string WholeScreen = "Toda la pantalla (usa tu ratón)";

        /// <summary>null = toda la pantalla.</summary>
        public readonly WindowRef? Window;
        private readonly string _text;

        private WindowChoice(WindowRef? window, string text)
        {
            Window = window;
            _text = text;
        }

        public override string ToString() => _text;

        /// <summary>Pone solo lo elegido, sin buscar las demás ventanas.</summary>
        public static void Show(ComboBox combo, WindowRef? chosen)
        {
            combo.Items.Clear();
            combo.Items.Add(new WindowChoice(null, WholeScreen));
            if (chosen != null) combo.Items.Add(new WindowChoice(chosen, Name(chosen)));
            combo.SelectedIndex = chosen == null ? 0 : 1;
        }

        /// <summary>Pone todas las ventanas abiertas ahora y deja marcada la elegida.</summary>
        public static void Fill(ComboBox combo, WindowRef? chosen, IntPtr chosenHandle)
        {
            Show(combo, chosen);
            var seen = new List<string>();
            if (chosen != null) seen.Add(Name(chosen));
            foreach (WindowRef window in Native.Windows.Open().Where(w => w.Handle != chosenHandle))
            {
                string name = Name(window);
                seen.Add(name);
                int same = seen.Count(n => n == name);
                string text = name + (same > 1 ? " (" + same + ")" : "") + (Win32.IsIconic(window.Handle) ? " (minimizada)" : "");
                combo.Items.Add(new WindowChoice(window, text));
            }
        }

        private static string Name(WindowRef w) => w.Title + " · " + w.Process;
    }
}
