using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace GHDummies
{
    // Informacion del plugin que Grasshopper muestra (nombre, autores, version).
    // Grasshopper necesita exactamente una clase asi en cada .gha.
    public class GHDummiesInfo : GH_AssemblyInfo
    {
        public override string Name => "GHDummies";

        public override Bitmap Icon => GHDummies.Toolbar.ToolbarIcons.Logo(); // buho 24x24 (Resources/Icons/Logo.png)

        public override string Description =>
            "Ayudante para principiantes: video-tooltips, sugerencias, ayuda de errores, rayos X y secuencia.";

        // Identificador unico del plugin. No cambiarlo nunca.
        public override Guid Id => new Guid("6f3c2a9e-4b1d-4e7a-9c55-2d8e1f0b7a31");

        public override string AuthorName => "Diego y Alvaro (IAAC)";

        public override string AuthorContact => "https://github.com/diego-alpizar";

        public override string Version => "0.3.0";
    }
}
