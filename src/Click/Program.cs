using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ClickPorColor.Core;
using ClickPorColor.UI;

namespace ClickPorColor
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool updated = args.Contains(Updater.UpdatedArgument);
            using (var single = new Mutex(false, "ClickPorColor.Unico"))
            {
                // Recién actualizado: la versión vieja todavía puede estar guardando y cerrándose.
                if (!Acquire(single, updated ? 15000 : 0))
                {
                    MessageBox.Show("Click ya está abierto.", "Click", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(AppSettings.DefaultPath, updated));
                single.ReleaseMutex();
            }
        }

        private static bool Acquire(Mutex mutex, int waitMs)
        {
            try
            {
                return mutex.WaitOne(waitMs);
            }
            catch (AbandonedMutexException)
            {
                return true; // la otra copia se cerró de golpe: ahora es nuestro
            }
        }
    }
}
