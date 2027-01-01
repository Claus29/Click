using System;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Recuerda la ventana que usaba el usuario cuando un clic se la quitó de delante y dice cuándo devolvérsela:
    /// al acabar los clics, no después de cada uno, para que las ventanas no parpadeen.
    /// </summary>
    public sealed class WindowReturn
    {
        /// <summary>Margen tras el último clic: el programa puede tardar en atenderlo, o el color volver enseguida.</summary>
        public const int QuietMs = 300;
        /// <summary>Si Windows no deja devolverla en este tiempo, no se insiste.</summary>
        public const int GiveUpMs = 600;

        private double _lastClick;
        private double? _since;

        /// <summary>La ventana que hay que devolver, o cero.</summary>
        public IntPtr Home { get; private set; }

        /// <param name="foreground">La ventana activa antes del clic.</param>
        /// <param name="clicked">La ventana que va a recibir el clic.</param>
        public void BeforeClick(IntPtr foreground, IntPtr clicked)
        {
            // Si ya estaba en la ventana del clic no hay nada que devolver, aunque el clic abra otra.
            if (Home == IntPtr.Zero && foreground != clicked) Home = foreground;
        }

        public void AfterClick(double nowMs)
        {
            _lastClick = nowMs;
            _since = null;
        }

        /// <summary>El usuario ha elegido una ventana por su cuenta: la suya ya no es la de antes.</summary>
        public void Forget()
        {
            Home = IntPtr.Zero;
            _since = null;
        }

        /// <summary>true si hay que poner ahora delante la ventana Home. Se pregunta después de cada lectura.</summary>
        /// <param name="moreClicks">Queda algún clic por hacer enseguida.</param>
        /// <param name="userWaiting">El usuario está escribiendo o moviendo el ratón, o ha parado el programa: no se espera.</param>
        public bool IsDue(bool moreClicks, bool userWaiting, IntPtr foreground, double nowMs)
        {
            if (Home == IntPtr.Zero) return false;
            if (moreClicks || !userWaiting && nowMs - _lastClick < QuietMs)
            {
                _since = null;
                return false;
            }
            _since = _since ?? nowMs;
            if (foreground != Home && nowMs - _since.Value < GiveUpMs) return true;
            Forget();
            return false;
        }

        /// <summary>
        /// Lo mismo cuando se pulsa en segundo plano: el clic no debería quitarle la ventana al usuario. Si aun así
        /// pasa, se le devuelve en el momento.
        /// </summary>
        /// <param name="taken">El programa pulsado se ha puesto delante.</param>
        public bool IsDueInBackground(bool taken, double nowMs)
        {
            if (Home == IntPtr.Zero) return false;
            if (!taken)
            {
                _since = null;
                if (nowMs - _lastClick >= QuietMs) Forget();
                return false;
            }
            _since = _since ?? nowMs;
            if (nowMs - _since.Value < GiveUpMs) return true;
            Forget();
            return false;
        }
    }
}
