using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;
using Point = System.Drawing.Point;
using GHDummies.Hover;

namespace GHDummies.XRay
{
    // F4a (parte c): "Process". Controla QUE se muestra y el recorrido paso a paso;
    // la ventanita flotante que lo dibuja esta en ProcessPanel.cs.
    //  - Lo activo = el ultimo componente bajo el cursor (los cables NO lo cambian), o el paso actual de las flechas ‹ ›.
    //  - El paso actual se resalta en el canvas (borde azul + numero).
    public static class ProcessWidget
    {
        public static readonly Color Blue = Color.FromArgb(47, 107, 255);
        public static readonly Color Muted = Color.FromArgb(135, 143, 160);

        private static GH_Canvas _canvas;
        private static ProcessPanel _panel;

        // Que se esta mostrando.
        private static IGH_DocumentObject _obj;   // un componente o param suelto
        private static bool _fromStep;            // true = lo eligieron las flechas (se resalta en el canvas)

        public static int StepIndex { get; private set; } = -1;   // -1 = ninguno

        private static List<IGH_DocumentObject> _order = new List<IGH_DocumentObject>();
        private static DateTime _orderTime;

        private static ProcessDisplay _disp;
        private static DateTime _dispTime;

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            HoverTracker.HoverChanged += OnHoverChanged;
            canvas.DocumentChanged += (s, e) => { _obj = null; StepIndex = -1; Dirty(); };
            canvas.CanvasPostPaintObjects += PaintStepHighlight;
            // La ventanita se crea cuando el canvas ya esta dentro de la ventana de Grasshopper.
            canvas.CanvasPostPaintWidgets += c => EnsurePanel();
        }

        private static void EnsurePanel()
        {
            if (_panel != null && !_panel.IsDisposed) return;
            Form editor = _canvas?.FindForm();
            if (editor == null || !editor.Visible) return;

            // Posicion inicial: esquina inferior derecha del canvas, a la izquierda de la brujula.
            Point corner = _canvas.PointToScreen(new Point(_canvas.ClientSize.Width - 84, _canvas.ClientSize.Height - 14));
            _panel = new ProcessPanel(editor, corner);
        }

        // ------------------------------------------------------------------
        // Que esta activo
        // ------------------------------------------------------------------

        // Solo los componentes cambian lo que se muestra. Al salir (o pasar por un cable) se queda lo ultimo.
        // Sus inputs y outputs cuentan como el componente: asi no cambia al cruzar el borde.
        private static void OnHoverChanged(HoverInfo info)
        {
            if (info == null || info.Kind == HoverKind.None || info.Owner == null) return;
            if (info.Owner.Name == "Relay") return; // un Relay es parte del cable
            if (info.Owner == _obj && !_fromStep) return; // seguimos en el mismo componente
            _obj = info.Owner;
            _fromStep = false;
            SyncStep(info.Owner);
            Dirty();
        }

        private static void SyncStep(IGH_DocumentObject obj)
        {
            if (obj == null) return;
            int i = Order().IndexOf(obj);
            if (i >= 0) StepIndex = i;
        }

        // Avanzar (+1) o retroceder (-1) un paso.
        public static void Step(int dir)
        {
            _orderTime = DateTime.MinValue; // recalcular el orden por si cambio el script
            var order = Order();
            if (order.Count == 0) return;

            if (StepIndex < 0) StepIndex = dir > 0 ? 0 : order.Count - 1;
            else StepIndex = Math.Max(0, Math.Min(order.Count - 1, StepIndex + dir));

            _obj = order[StepIndex]; _fromStep = true;
            EnsureVisible(_obj);
            Dirty();
        }

        public static List<IGH_DocumentObject> Order()
        {
            if (_canvas?.Document == null) return new List<IGH_DocumentObject>();
            if ((DateTime.Now - _orderTime).TotalMilliseconds > 1000)
            {
                _order = ProcessOrder.Compute(_canvas.Document);
                _orderTime = DateTime.Now;
            }
            return _order;
        }

        // Si el componente del paso no se ve en pantalla, mover la vista hacia el.
        private static void EnsureVisible(IGH_DocumentObject obj)
        {
            if (obj?.Attributes == null || _canvas == null) return;
            RectangleF b = obj.Attributes.Bounds;
            if (_canvas.Viewport.VisibleRegion.Contains(b)) return;
            _canvas.Viewport.MidPoint = new PointF(b.X + b.Width / 2, b.Y + b.Height / 2);
            _canvas.Refresh();
        }

        private static void Dirty()
        {
            _disp = null;
            _canvas?.Invalidate();
            if (_panel != null && !_panel.IsDisposed) _panel.Invalidate();
        }

        // ------------------------------------------------------------------
        // Datos para dibujar
        // ------------------------------------------------------------------

        public static ProcessDisplay GetDisplay()
        {
            if (_disp != null && (DateTime.Now - _dispTime).TotalMilliseconds < 1000) return _disp;
            _disp = BuildDisplay();
            _dispTime = DateTime.Now;
            return _disp;
        }

        private static ProcessDisplay BuildDisplay()
        {
            var d = new ProcessDisplay();
            var parms = new List<IGH_Param>();

            if (_obj != null)
            {
                d.Title = _obj.Name;
                if (_obj is IGH_Component comp) parms.AddRange(comp.Params.Output);
                else if (_obj is IGH_Param p) parms.Add(p);
            }
            else
            {
                d.Title = "Hover a component or use ‹ ›";
                return d;
            }

            // Juntar los datos de todos los params. Si hay geometria, mostramos solo la geometria.
            var items = new List<object>();
            foreach (var p in parms)
                if (p.VolatileData != null)
                    foreach (object o in p.VolatileData.AllData(true)) items.Add(o);

            var geo = items.Where(o => IsGeometry(WireLabel.KindOf(o))).ToList();
            if (geo.Count > 0) items = geo;

            if (items.Count == 0)
            {
                d.Caption = "no data yet";
                d.Color = Muted;
                return d;
            }

            var kinds = items.Select(WireLabel.KindOf).Distinct().ToList();
            d.Kind = kinds.Count == 1 ? kinds[0] : DataKind.Mixed;
            d.Color = d.Kind == DataKind.Mixed ? Blue : WireLabel.ColorOf(d.Kind);
            d.Items = items;

            // Texto: la descripcion del param principal (el primero con geometria, o el primero con datos).
            IGH_Param main = parms.FirstOrDefault(HasGeometry) ?? parms.FirstOrDefault(p => p.VolatileData != null && !p.VolatileData.IsEmpty);
            if (main != null)
            {
                WireDescription wd = WireLabel.Describe(main, null);
                d.Caption = parms.Count > 1 ? main.NickName + ": " + wd.Line1 : wd.Line1;
                d.Caption2 = wd.Line2;
            }

            // Curve Closest Point: mostrar tambien la curva y la distancia de cada punto.
            if (_obj is IGH_Component ccp && ccp.Name == "Curve Closest Point")
            {
                try { ShowClosest(d, ccp); } catch { } // si algo raro falla, queda el dibujo normal
            }
            return d;
        }

        private static void ShowClosest(ProcessDisplay d, IGH_Component comp)
        {
            IGH_Structure from = comp.Params.Input[0].VolatileData, to = comp.Params.Output[0].VolatileData;
            if (from == null || to == null || from.PathCount == 0) return;

            // Emparejar como Grasshopper: rama con rama e item con item (si falta uno, se repite el ultimo).
            var pairs = new List<(Point3d, Point3d)>();
            for (int i = 0; i < to.PathCount; i++)
            {
                var a = from.get_Branch(Math.Min(i, from.PathCount - 1));
                var z = to.get_Branch(i);
                for (int k = 0; k < z.Count && a.Count > 0 && pairs.Count < 2000; k++)
                    if (a[Math.Min(k, a.Count - 1)] is GH_Point p && z[k] is GH_Point q)
                        pairs.Add((p.Value, q.Value));
            }
            var curves = new List<Curve>();
            foreach (object o in comp.Params.Input[1].VolatileData.AllData(true))
                if (o is GH_Curve c && c.Value != null) curves.Add(c.Value);
            if (pairs.Count == 0 || curves.Count == 0) return;

            d.Special = WireThumbnail.BuildClosest(pairs, curves);
            d.Caption = pairs.Count == 1 ? "1 distance to the curve" : pairs.Count + " distances to the curve";
        }

        private static bool IsGeometry(DataKind k) =>
            k == DataKind.Point || k == DataKind.Curve || k == DataKind.Circle || k == DataKind.Box ||
            k == DataKind.Brep || k == DataKind.Surface || k == DataKind.Mesh;

        private static bool HasGeometry(IGH_Param p)
        {
            if (p.VolatileData == null) return false;
            foreach (object o in p.VolatileData.AllData(true))
                return IsGeometry(WireLabel.KindOf(o)); // basta con mirar el primero
            return false;
        }

        // ------------------------------------------------------------------
        // Resaltado del paso actual en el canvas (coordenadas del canvas)
        // ------------------------------------------------------------------

        private static void PaintStepHighlight(GH_Canvas canvas)
        {
            if (!GHDSettings.IsOn(Feature.WireXRay)) return; // boton apagado
            if (!_fromStep || _obj?.Attributes == null) return;
            if (canvas.Document == null || !canvas.Document.Objects.Contains(_obj)) return;

            Graphics g = canvas.Graphics;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF b = _obj.Attributes.Bounds;
            b.Inflate(6, 6);
            using (GraphicsPath p = WireInspector.RoundedRect(b, 6))
            using (var fill = new SolidBrush(Color.FromArgb(28, Blue)))
            using (var pen = new Pen(Color.FromArgb(220, Blue), 2.2f))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }

            // Circulito con el numero de paso en la esquina superior izquierda.
            string n = (StepIndex + 1).ToString();
            using (var f = new Font("Segoe UI Semibold", 7f))
            using (var bb = new SolidBrush(Blue))
            {
                SizeF s = g.MeasureString(n, f);
                float d = Math.Max(15, s.Width + 6);
                var c = new RectangleF(b.X - d / 2, b.Y - d / 2, d, d);
                g.FillEllipse(bb, c);
                g.DrawString(n, f, Brushes.White, c.X + (d - s.Width) / 2, c.Y + (d - s.Height) / 2);
            }

            g.SmoothingMode = oldSmooth;
        }
    }

    // Lo que muestra la ventanita (titulo, textos y datos para la miniatura).
    public class ProcessDisplay
    {
        public string Title = "";
        public string Caption = "";
        public string Caption2 = "";
        public Color Color = ProcessWidget.Blue;
        public DataKind Kind = DataKind.Empty;
        public List<object> Items = new List<object>();
        public Thumb Special;   // dibujo propio de un componente (ej. Curve Closest Point)

        private readonly Dictionary<int, Thumb> _thumbs = new Dictionary<int, Thumb>();
        public Thumb ThumbFor(int level)
        {
            if (Special != null) return Special;
            if (Items.Count == 0) return new Thumb();
            if (_thumbs.TryGetValue(level, out Thumb t)) return t;
            try { t = WireThumbnail.Build(Kind, Items, level); } catch { t = new Thumb(); }
            _thumbs[level] = t;
            return t;
        }
    }
}
