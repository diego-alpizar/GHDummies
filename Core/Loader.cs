using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.GUI.Canvas;
using GHDummies.Hover;
using GHDummies.Preview;
using GHDummies.Suggest;
using Rhino;

namespace GHDummies
{
    // Grasshopper ejecuta PriorityLoad() una sola vez, cuando carga nuestro .gha.
    // Aqui nos enganchamos al canvas (la zona donde se ponen los componentes).
    public class Loader : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            RhinoApp.WriteLine("GHDummies cargado");

            // Normalmente el canvas todavia no existe cuando cargamos:
            // nos avisan cuando se cree.
            Instances.CanvasCreated += AttachToCanvas;

            // Por si el canvas ya existia.
            if (Instances.ActiveCanvas != null)
                AttachToCanvas(Instances.ActiveCanvas);

            // Proceed = "sigue cargando el plugin normalmente".
            return GH_LoadingInstruction.Proceed;
        }

        // Conecta todas las partes del plugin al canvas.
        private static void AttachToCanvas(GH_Canvas canvas)
        {
            HoverTracker.Attach(canvas);      // fase 1: que hay bajo el cursor
            PreviewController.Attach(canvas); // fase 2: ventanita con el clip
            SuggestionController.Attach(canvas); // fase 3: sugerencias semitransparentes
            XRay.WireInspector.Attach(canvas);   // F4a: Rayos X de cables (etiqueta de tipo y conteo)
            XRay.WireParticles.Attach(canvas);   // F4a: particulas por tipo (despues del inspector: se dibujan encima)
            XRay.ProcessWidget.Attach(canvas);   // F4a: widget "Process" abajo a la derecha (flechas ‹ ›)
            Sequence.SequenceWindow.Attach(canvas); // F5: ventana Sequence (pegada a Process)
            Toolbar.ToolbarButtons.Attach(canvas); // botones on/off de GHDummies (barra del canvas + menu)
        }
    }
}
