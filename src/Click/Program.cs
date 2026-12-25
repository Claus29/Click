using System;
using System.Threading;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.UI;

namespace ClickPorColor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using (var single = new Mutex(true, "ClickPorColor.Unico", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("Click ya está abierto.", "Click", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(AppSettings.DefaultPath));
                GC.KeepAlive(single);
            }
        }
    }
}
