using System;
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;

namespace GHDummies.Hover
{
    // Que tipo de cosa hay bajo el cursor.
    public enum HoverKind
    {
        None,       // nada (canvas vacio)
        Component,  // el cuerpo de un componente o de un param suelto
        Input,      // un input (lado izquierdo)
        Output      // un output (lado derecho)
    }

    // Describe lo que hay bajo el cursor. Las siguientes fases (clips, sugerencias) usan esto.
    public class HoverInfo
    {
        public HoverKind Kind = HoverKind.None;

        // El componente (o param suelto, ej. el param "Curve") que esta en el canvas.
        public IGH_DocumentObject Owner;

        // El input u output concreto. Para un param suelto es el mismo Owner.
        public IGH_Param Param;

        // Rectangulo de lo detectado en el momento de detectarlo (coordenadas del canvas).
        // Para dibujar usa LiveBounds(), que sigue al componente si lo mueves.
        public RectangleF Bounds;

        // Rectangulo ACTUAL: se recalcula cada vez, asi sigue al componente mientras lo arrastras.
        public RectangleF LiveBounds()
        {
            if (Owner?.Attributes == null) return Bounds;

            if (Kind == HoverKind.Component)
                return Owner.Attributes.Bounds;

            if (IsFloatingParam)
            {
                // Param suelto: el rectangulo es el circulito (grip) de la izquierda o derecha.
                IGH_Attributes att = Owner.Attributes;
                PointF grip = Kind == HoverKind.Input ? att.InputGrip : att.OutputGrip;
                return new RectangleF(grip.X - Bounds.Width / 2, grip.Y - Bounds.Height / 2, Bounds.Width, Bounds.Height);
            }

            // Input/output de un componente: su propia zona.
            return Param?.Attributes != null ? Param.Attributes.Bounds : Bounds;
        }

        public static readonly HoverInfo Nothing = new HoverInfo();

        // True si dos HoverInfo apuntan a lo mismo (para no redibujar sin necesidad).
        public bool SameAs(HoverInfo other)
        {
            return other != null && Kind == other.Kind && Owner == other.Owner && Param == other.Param;
        }

        // ¿Es un param suelto (ej. Curve, Point, Number) y no un componente con inputs/outputs?
        public bool IsFloatingParam => Owner is IGH_Param;

        // Clave para buscar el clip en la fase 2. Ejemplos:
        //   "Curve"          -> el param Curve
        //   "Curve:out"      -> el output del param Curve
        //   "Loft:in:C"      -> el input C del componente Loft
        public string Key
        {
            get
            {
                if (Kind == HoverKind.None || Owner == null) return "";
                string name = Owner.Name;
                switch (Kind)
                {
                    case HoverKind.Component:
                        return name;
                    case HoverKind.Input:
                        return IsFloatingParam ? name + ":in" : name + ":in:" + Param.NickName;
                    case HoverKind.Output:
                        return IsFloatingParam ? name + ":out" : name + ":out:" + Param.NickName;
                }
                return "";
            }
        }

        // Texto legible para mostrar en pantalla.
        public string Describe()
        {
            if (Kind == HoverKind.None || Owner == null) return "";

            string where = "[" + Owner.Category + " > " + Owner.SubCategory + "]";
            string what = IsFloatingParam ? "Param" : "Componente";

            switch (Kind)
            {
                case HoverKind.Component:
                    return what + ": " + Owner.Name + "  " + where;
                case HoverKind.Input:
                    return IsFloatingParam
                        ? "Input del param " + Owner.Name
                        : "Input '" + Param.Name + "' (" + Param.NickName + ") de " + Owner.Name;
                case HoverKind.Output:
                    return IsFloatingParam
                        ? "Output del param " + Owner.Name
                        : "Output '" + Param.Name + "' (" + Param.NickName + ") de " + Owner.Name;
            }
            return "";
        }
    }

    // Escucha el mouse sobre el canvas de Grasshopper y averigua que hay debajo.
    public static class HoverTracker
    {
        // Lo que hay bajo el cursor ahora mismo.
        public static HoverInfo Current { get; private set; } = HoverInfo.Nothing;

        // Se dispara cada vez que cambia lo que hay bajo el cursor (lo usaran las fases 2 y 3).
        public static event Action<HoverInfo> HoverChanged;

        // Fase 1: mostrar el rectangulo y la etiqueta de depuracion. Se puede apagar despues.
        public static bool ShowDebugOverlay = false;

        // Distancia (en unidades del canvas) para considerar que el cursor esta "sobre" un grip.
        private const float GripRadius = 8f;

        private static GH_Canvas _canvas;

        // Se llama desde Loader cuando existe el canvas.
        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            canvas.MouseMove += OnMouseMove;
            canvas.MouseLeave += OnMouseLeave;
            canvas.CanvasPostPaintObjects += OnPostPaintObjects;
        }

        private static void OnMouseMove(object sender, MouseEventArgs e)
        {
            HoverInfo info = HoverInfo.Nothing;
            GH_Document doc = _canvas.Document;

            if (doc != null)
            {
                // Convertir la posicion del mouse (pixeles de pantalla) a coordenadas del canvas.
                PointF pt = _canvas.Viewport.UnprojectPoint(e.Location);
                info = FindUnderCursor(doc, pt);
            }

            SetCurrent(info);
        }

        private static void OnMouseLeave(object sender, EventArgs e)
        {
            SetCurrent(HoverInfo.Nothing);
        }

        private static void SetCurrent(HoverInfo info)
        {
            if (info.SameAs(Current)) return; // nada cambio: no hacer nada

            Current = info;
            HoverChanged?.Invoke(info);

            // Pedir a Grasshopper que redibuje el canvas (para actualizar el rectangulo y la etiqueta).
            _canvas?.Invalidate();
        }

        // Recorre los objetos del documento (de arriba hacia abajo) y devuelve el primero bajo el cursor.
        private static HoverInfo FindUnderCursor(GH_Document doc, PointF pt)
        {
            var objects = doc.Objects;

            // Recorremos al reves: los ultimos se dibujan encima, asi que tienen prioridad.
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                IGH_DocumentObject obj = objects[i];
                IGH_Attributes att = obj.Attributes;
                if (att == null) continue;

                // Atajo rapido: si el cursor esta lejos del objeto, saltarlo.
                RectangleF near = att.Bounds;
                near.Inflate(GripRadius + 4, GripRadius + 4);
                if (!near.Contains(pt)) continue;

                if (obj is IGH_Component comp)
                {
                    HoverInfo hit = CheckComponent(comp, pt);
                    if (hit != null) return hit;
                }
                else if (obj is IGH_Param param)
                {
                    HoverInfo hit = CheckFloatingParam(param, pt);
                    if (hit != null) return hit;
                }
                // Otros objetos (grupos, scribbles...) se ignoran.
            }

            return HoverInfo.Nothing;
        }

        // Componente normal (ej. Loft): revisar sus inputs, sus outputs y luego el cuerpo.
        private static HoverInfo CheckComponent(IGH_Component comp, PointF pt)
        {
            foreach (IGH_Param input in comp.Params.Input)
            {
                if (HitsParamArea(input.Attributes.Bounds, input.Attributes.InputGrip, pt))
                    return Make(HoverKind.Input, comp, input, input.Attributes.Bounds);
            }

            foreach (IGH_Param output in comp.Params.Output)
            {
                if (HitsParamArea(output.Attributes.Bounds, output.Attributes.OutputGrip, pt))
                    return Make(HoverKind.Output, comp, output, output.Attributes.Bounds);
            }

            if (comp.Attributes.Bounds.Contains(pt))
                return Make(HoverKind.Component, comp, null, comp.Attributes.Bounds);

            return null;
        }

        // Param suelto (ej. Curve, Point, Number Slider): grip izquierdo = input, derecho = output.
        private static HoverInfo CheckFloatingParam(IGH_Param param, PointF pt)
        {
            IGH_Attributes att = param.Attributes;

            if (att.HasInputGrip && Distance(att.InputGrip, pt) <= GripRadius)
                return Make(HoverKind.Input, param, param, GripRect(att.InputGrip));

            if (att.HasOutputGrip && Distance(att.OutputGrip, pt) <= GripRadius)
                return Make(HoverKind.Output, param, param, GripRect(att.OutputGrip));

            if (att.Bounds.Contains(pt))
                return Make(HoverKind.Component, param, param, att.Bounds);

            return null;
        }

        // El cursor esta sobre la zona del input/output (su etiqueta) o cerca de su grip (el circulito).
        private static bool HitsParamArea(RectangleF bounds, PointF grip, PointF pt)
        {
            return bounds.Contains(pt) || Distance(grip, pt) <= GripRadius;
        }

        private static HoverInfo Make(HoverKind kind, IGH_DocumentObject owner, IGH_Param param, RectangleF bounds)
        {
            return new HoverInfo { Kind = kind, Owner = owner, Param = param, Bounds = bounds };
        }

        private static RectangleF GripRect(PointF grip)
        {
            return new RectangleF(grip.X - GripRadius, grip.Y - GripRadius, GripRadius * 2, GripRadius * 2);
        }

        private static float Distance(PointF a, PointF b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // Dibujo de depuracion: rectangulo azul alrededor de lo detectado + etiqueta abajo a la izquierda.
        private static void OnPostPaintObjects(GH_Canvas canvas)
        {
            if (!ShowDebugOverlay) return;

            HoverInfo info = Current;
            if (info.Kind == HoverKind.None) return;

            Graphics g = canvas.Graphics;

            // 1) Rectangulo en coordenadas del canvas (se mueve y escala con el zoom).
            using (var pen = new Pen(Color.FromArgb(220, 0, 140, 255), 2f))
            {
                RectangleF r = info.LiveBounds();
                g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            }

            // 2) Etiqueta fija en pantalla: quitamos el zoom/paneo temporalmente.
            var savedTransform = g.Transform;
            g.ResetTransform();

            string text = info.Describe() + "\nclave: " + info.Key;
            using (var font = new Font("Segoe UI", 10f))
            using (var back = new SolidBrush(Color.FromArgb(220, 30, 30, 30)))
            {
                SizeF size = g.MeasureString(text, font);
                float x = 12;
                float y = canvas.ClientSize.Height - size.Height - 24;
                g.FillRectangle(back, x - 6, y - 4, size.Width + 12, size.Height + 8);
                g.DrawString(text, font, Brushes.White, x, y);
            }

            g.Transform = savedTransform;
            savedTransform.Dispose();
        }
    }
}
