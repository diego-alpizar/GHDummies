using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;

namespace GHDummies.XRay
{
    // Orden en que "fluye" el script: un objeto va despues de todos los que le dan datos
    // (orden topologico). Si hay empate, primero el que esta mas a la izquierda (y luego mas arriba).
    // Los Relay cuentan para las conexiones pero no aparecen en la lista (no hacen nada).
    public static class ProcessOrder
    {
        public static List<IGH_DocumentObject> Compute(GH_Document doc)
        {
            var result = new List<IGH_DocumentObject>();
            if (doc == null) return result;

            // Nodos: componentes y params sueltos (Point, Number Slider, Relay, Panel...).
            var nodes = doc.Objects.Where(o => o is IGH_Component || o is IGH_Param).ToList();
            var set = new HashSet<IGH_DocumentObject>(nodes);

            // De quien depende cada nodo (quien le manda datos).
            var deps = new Dictionary<IGH_DocumentObject, HashSet<IGH_DocumentObject>>();
            foreach (var n in nodes)
            {
                var d = new HashSet<IGH_DocumentObject>();
                foreach (IGH_Param input in InputsOf(n))
                    foreach (IGH_Param src in input.Sources)
                    {
                        IGH_DocumentObject owner = src.Attributes?.GetTopLevel?.DocObject;
                        if (owner != null && owner != n && set.Contains(owner)) d.Add(owner);
                    }
                deps[n] = d;
            }

            // Algoritmo de Kahn: ir sacando los que ya tienen todas sus entradas listas,
            // eligiendo siempre el mas a la izquierda.
            var done = new HashSet<IGH_DocumentObject>();
            var remaining = new List<IGH_DocumentObject>(nodes);
            while (remaining.Count > 0)
            {
                var ready = remaining.Where(n => deps[n].All(done.Contains)).ToList();
                if (ready.Count == 0) ready = remaining; // ciclo raro: seguir por posicion

                IGH_DocumentObject next = ready
                    .OrderBy(n => n.Attributes.Pivot.X)
                    .ThenBy(n => n.Attributes.Pivot.Y)
                    .First();

                done.Add(next);
                remaining.Remove(next);
                if (!IsRelay(next)) result.Add(next);
            }
            return result;
        }

        private static IEnumerable<IGH_Param> InputsOf(IGH_DocumentObject obj)
        {
            if (obj is IGH_Component c) return c.Params.Input;
            if (obj is IGH_Param p) return new[] { p };
            return Enumerable.Empty<IGH_Param>();
        }

        private static bool IsRelay(IGH_DocumentObject obj) => obj.Name == "Relay";
    }
}
