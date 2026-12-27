using System;
using System.Drawing;

namespace ClickPorColor.Core
{
    /// <summary>
    /// Sabe cuánto tiempo lleva el usuario sin tocar el ratón, sin confundir sus movimientos
    /// con los que hace el propio programa.
    /// </summary>
    public sealed class HandActivity
    {
        // Un ratón óptico puede temblar un píxel o dos sin que nadie lo toque.
        private const int Tremor = 2;

        private Point _rest, _clicked;
        private double _last;
        // Hasta el primer clic no hay ningún punto del que volver.
        private bool _movedSinceClick = true;

        public HandActivity(Point cursor, double nowMs)
        {
            _rest = cursor;
            _last = nowMs;
        }

        /// <summary>Anota lo que se ve ahora. Un botón pulsado cuenta como actividad hasta que se suelta.</summary>
        public void Observe(Point cursor, bool buttonHeld, double nowMs)
        {
            bool moved = !Near(cursor, _rest) && !IsLeftBehind(cursor);
            if (moved)
            {
                _rest = cursor;
                _movedSinceClick = true;
            }
            if (moved || buttonHeld) _last = nowMs;
        }

        /// <summary>Dónde tiene el usuario el ratón, aunque el cursor no haya vuelto aún del último clic.</summary>
        public Point Position(Point cursor) => IsLeftBehind(cursor) ? _rest : cursor;

        /// <summary>El programa acaba de hacer clic en un punto y ha dejado el cursor en otro (o en el mismo).</summary>
        /// <param name="byHand">true si el usuario movió el ratón durante el clic.</param>
        public void AfterClick(Point clicked, Point left, bool byHand, double nowMs)
        {
            _clicked = clicked;
            _rest = left;
            _movedSinceClick = byHand;
            if (byHand) _last = nowMs;
        }

        /// <summary>El cursor sigue en el punto de clic, y no lo ha llevado ahí el usuario.</summary>
        private bool IsLeftBehind(Point cursor) => !_movedSinceClick && Near(cursor, _clicked);

        private static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) <= Tremor && Math.Abs(a.Y - b.Y) <= Tremor;

        public double StillMs(double nowMs) => nowMs - _last;
    }
}
