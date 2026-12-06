using Grasshopper;
using Grasshopper.Kernel;
using GhBuddy.Hover;
using Rhino;

namespace GhBuddy
{
    // Grasshopper ejecuta PriorityLoad() una sola vez, cuando carga nuestro .gha.
    // Aqui nos enganchamos al canvas (la zona donde se ponen los componentes).
    public class Loader : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            RhinoApp.WriteLine("GH Buddy cargado");

            // Normalmente el canvas todavia no existe cuando cargamos:
            // nos avisan cuando se cree.
            Instances.CanvasCreated += canvas => HoverTracker.Attach(canvas);

            // Por si el canvas ya existia.
            if (Instances.ActiveCanvas != null)
                HoverTracker.Attach(Instances.ActiveCanvas);

            // Proceed = "sigue cargando el plugin normalmente".
            return GH_LoadingInstruction.Proceed;
        }
    }
}
