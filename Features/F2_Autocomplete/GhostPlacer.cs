using System;
using System.Drawing;
using Grasshopper;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Undo;
using Grasshopper.Kernel.Undo.Actions;
using Rhino;

namespace GHDummies.Suggest
{
    // Al hacer clic en una sugerencia: crea el componente real, lo coloca y conecta el cable.
    public static class GhostPlacer
    {
        // port     = el input u output sobre el que estaba el cursor (ej. el output del param Point).
        // isOutput = true si port es un output (entonces el nuevo componente va a la derecha).
        // center   = donde estaba dibujada la sugerencia (coordenadas del canvas).
        public static void Place(GH_Canvas canvas, SuggestionEntry entry, IGH_Param port, bool isOutput, PointF center)
        {
            GH_Document doc = canvas?.Document;
            if (doc == null || entry?.Proxy == null || port == null) return;

            // 1) Crear el objeto (componente o param) a partir de su "molde".
            IGH_DocumentObject obj = Instances.ComponentServer.EmitObject(entry.Proxy.Guid);
            if (obj == null)
            {
                RhinoApp.WriteLine("GHDummies: no pude crear " + entry.Name);
                return;
            }
            obj.CreateAttributes();

            // 2) Colocarlo donde estaba la sugerencia.
            obj.Attributes.Pivot = center;
            obj.Attributes.ExpireLayout();
            obj.Attributes.PerformLayout();

            // 3) Elegir que se conecta con que.
            IGH_Param source, target;
            if (isOutput)
            {
                source = port;                          // output del objeto original
                target = PickPort(obj, entry.Port, input: true);  // input del nuevo
            }
            else
            {
                source = PickPort(obj, entry.Port, input: false); // output del nuevo
                target = port;                          // input del objeto original
            }

            // 4) Guardar "deshacer" (Ctrl+Z quita el componente y el cable de una vez).
            var undo = new GH_UndoRecord("GHDummies: " + entry.Name);
            undo.AddAction(new GH_AddObjectAction(obj));
            if (target != null && !isOutput) undo.AddAction(new GH_WireAction(target)); // cable a un objeto que ya existia

            // 5) Agregar al documento y conectar.
            doc.AddObject(obj, false);
            if (source != null && target != null)
                target.AddSource(source);

            doc.UndoServer.PushUndoRecord(undo);

            // Dejar seleccionado solo el nuevo componente.
            doc.DeselectAll();
            obj.Attributes.Selected = true;

            // 6) Recalcular y redibujar.
            doc.NewSolution(false);
            canvas.Refresh();
        }

        // Busca el input/output por NickName o nombre. Si no existe, el primero.
        // Si el objeto es un param suelto (ej. Number Slider), el param es el mismo objeto.
        private static IGH_Param PickPort(IGH_DocumentObject obj, string wanted, bool input)
        {
            if (obj is IGH_Param p) return p;
            if (!(obj is IGH_Component comp)) return null;

            var list = input ? comp.Params.Input : comp.Params.Output;
            if (list.Count == 0) return null;

            if (!string.IsNullOrEmpty(wanted))
            {
                foreach (IGH_Param candidate in list)
                {
                    if (string.Equals(candidate.NickName, wanted, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(candidate.Name, wanted, StringComparison.OrdinalIgnoreCase))
                        return candidate;
                }
            }
            return list[0];
        }
    }
}
