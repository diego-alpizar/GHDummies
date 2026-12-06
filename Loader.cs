using Grasshopper.Kernel;
using Rhino;

namespace GhBuddy
{
    // Grasshopper ejecuta PriorityLoad() una sola vez, cuando carga nuestro .gha.
    // Aqui es donde, en las siguientes fases, nos engancharemos al canvas.
    public class Loader : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            // Fase 0: solo avisamos en la linea de comandos de Rhino que cargamos bien.
            RhinoApp.WriteLine("GH Buddy cargado");

            // Proceed = "sigue cargando el plugin normalmente".
            return GH_LoadingInstruction.Proceed;
        }
    }
}
