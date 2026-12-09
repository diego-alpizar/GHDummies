using System;
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using GHDummies.Hover;
using GHDummies.Suggest;

namespace GHDummies.Preview
{
    // Une el HoverTracker con la ventanita:
    // el cursor se queda 0.5 s sobre el CENTRO de un componente -> se muestra su clip.
    // En inputs/outputs NO hay clip: ahi van las sugerencias (fase 3).
    public static class PreviewController
    {
        public static int DelayMs = 500;

        private static GH_Canvas _canvas;
        private static ClipPopup _popup;
        private static Timer _delay;   // cuenta los 0.5 s

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            _delay = new Timer { Interval = DelayMs };
            _delay.Tick += OnDelayElapsed;

            HoverTracker.HoverChanged += OnHoverChanged;

            // Boton "Clip Preview": al apagarlo se esconde el clip que este a la vista.
            GHDSettings.Changed += (f, on) =>
            {
                if (f == Feature.ClipPreview && !on) { _delay.Stop(); HidePopup(); }
            };

            // Al hacer clic (ej. arrastrar el componente) o zoom, esconder la ventanita.
            canvas.MouseDown += (s, e) => { _delay.Stop(); HidePopup(); };
            canvas.MouseWheel += (s, e) => { _delay.Stop(); HidePopup(); };
        }

        private static void OnHoverChanged(HoverInfo info)
        {
            if (!GHDSettings.IsOn(Feature.ClipPreview)) return; // boton apagado

            // Fase 3: si el cursor esta sobre una sugerencia, la ventanita muestra SU clip:
            // no la escondemos aunque debajo haya otro componente.
            if (SuggestionController.IsCursorOverGhost()) return;

            _delay.Stop();
            HidePopup();

            // Solo el cuerpo del componente muestra clip.
            if (info.Kind == HoverKind.Component)
                _delay.Start(); // empezar a contar los 0.5 s
        }

        private static void OnDelayElapsed(object sender, EventArgs e)
        {
            _delay.Stop();

            HoverInfo info = HoverTracker.Current;
            if (info.Kind != HoverKind.Component) return;
            if (SuggestionController.IsCursorOverGhost()) return;

            // Si el usuario esta arrastrando algo, no mostrar nada.
            if (Control.MouseButtons != MouseButtons.None) return;

            Clip clip = ClipLibrary.Find(info.Key);
            if (clip == null) return;

            ShowClip(clip, info.Owner.Name, ToScreen(info.Owner.Attributes.Bounds));
        }

        // Mostrar un clip junto a un rectangulo de pantalla. Publico para que la fase 3
        // (sugerencias) pueda mostrar el clip de una sugerencia.
        public static void ShowClip(Clip clip, string title, Rectangle anchorScreen)
        {
            if (clip == null) return;
            if (!GHDSettings.IsOn(Feature.ClipPreview)) return; // apagado: ningun clip, tampoco en las sugerencias

            if (_popup == null || _popup.IsDisposed)
            {
                _popup = new ClipPopup();
                // "Owner" = la ventana de Grasshopper: asi la ventanita queda siempre encima de ella.
                Form owner = _canvas?.FindForm();
                if (owner != null) _popup.Owner = owner;
            }

            _popup.Play(clip, title, anchorScreen, Cursor.Position);
        }

        public static void HidePopup()
        {
            _popup?.Stop();
        }

        // Convierte un rectangulo del canvas (con zoom/paneo) a pixeles de pantalla.
        public static Rectangle ToScreen(RectangleF canvasRect)
        {
            PointF tl = _canvas.Viewport.ProjectPoint(new PointF(canvasRect.Left, canvasRect.Top));
            PointF br = _canvas.Viewport.ProjectPoint(new PointF(canvasRect.Right, canvasRect.Bottom));
            Point a = _canvas.PointToScreen(Point.Round(tl));
            Point b = _canvas.PointToScreen(Point.Round(br));
            return Rectangle.FromLTRB(a.X, a.Y, b.X, b.Y);
        }
    }
}
