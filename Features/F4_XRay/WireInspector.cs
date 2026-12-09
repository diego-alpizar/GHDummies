using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using GHDummies.Hover;
using GHDummies.Suggest;

namespace GHDummies.XRay
{
    // Un cable concreto: va del output "Source" al input "Target".
    public class Wire
    {
        public IGH_Param Source;
        public IGH_Param Target;

        public bool SameAs(Wire o) => o != null && o.Source == Source && o.Target == Target;

        // Puntos del cable en coordenadas del canvas (se recalcula: sigue a los componentes).
        public PointF[] Points()
        {
            PointF a = Source.Attributes.OutputGrip;
            PointF b = Target.Attributes.InputGrip;
            using (GraphicsPath path = GH_Painter.ConnectionPath(a, b, GH_WireDirection.right, GH_WireDirection.left))
            {
                path.Flatten(); // convierte la curva Bezier en muchos segmentos rectos
                PointF[] pts = path.PathPoints;

                // Grasshopper puede armar la curva de la entrada hacia la salida.
                // La queremos SIEMPRE de la salida (Source) a la entrada (Target): el sentido del flujo.
                if (pts.Length > 1 && Sq(pts[0], a) > Sq(pts[pts.Length - 1], a))
                    Array.Reverse(pts);
                return pts;
            }
        }

        private static float Sq(PointF p, PointF q)
        {
            float dx = p.X - q.X, dy = p.Y - q.Y;
            return dx * dx + dy * dy;
        }
    }

    // F4a (parte a): Rayos X de cables.
    //  - Cursor sobre un cable -> se resalta con el color de su tipo.
    //  - Junto al cursor aparece una etiqueta: "312 puntos", "3 ramas × 5", "1 dominio: de a a b".
    public static class WireInspector
    {
        // Distancia maxima (en pixeles de pantalla) para considerar que el cursor esta sobre un cable.
        private const float HitPixels = 6f;

        private static GH_Canvas _canvas;
        private static Point _mouse;   // ultima posicion del mouse (pixeles del canvas)

        // Cable bajo el cursor ahora mismo (null = ninguno).
        public static Wire Current { get; private set; }

        // Se dispara cuando cambia el cable bajo el cursor (lo usaran las particulas y el widget).
        public static event Action<Wire> WireChanged;

        // Descripcion en cache (para no recorrer los datos en cada repintado).
        private static WireDescription _desc;
        private static DateTime _descTime;

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            canvas.MouseMove += OnMouseMove;
            canvas.MouseLeave += (s, e) => SetCurrent(null);
            canvas.MouseDown += (s, e) => SetCurrent(null);
            canvas.DocumentChanged += (s, e) => SetCurrent(null);
            canvas.CanvasPostPaintWires += OnPaintWires;
            canvas.CanvasPostPaintObjects += OnPaintLabel;

            // Boton "Wire X-Ray": al apagarlo se quita el resaltado.
            GHDSettings.Changed += (f, on) => { if (f == Feature.WireXRay && !on) SetCurrent(null); };
        }

        // Descripcion del cable actual (con cache de 0.3 s, asi se actualiza si cambian los datos).
        public static WireDescription CurrentDescription()
        {
            if (Current == null) return null;
            if (_desc == null || (DateTime.Now - _descTime).TotalMilliseconds > 1000)
            {
                _desc = WireLabel.Describe(Current.Source, Current.Target);
                _descTime = DateTime.Now;
            }
            return _desc;
        }

        // ------------------------------------------------------------------
        // Deteccion
        // ------------------------------------------------------------------

        private static void OnMouseMove(object sender, MouseEventArgs e)
        {
            _mouse = e.Location;

            Wire hit = null;
            // Prioridad: componentes, inputs/outputs y sugerencias de F2 van primero.
            // Tampoco detectamos mientras se arrastra algo (un cable nuevo, un componente...).
            if (GHDSettings.IsOn(Feature.WireXRay)   // boton apagado: no detectar nada
                && _canvas.Document != null
                && HoverTracker.Current.Kind == HoverKind.None
                && !SuggestionController.Active
                && e.Button == MouseButtons.None)
            {
                PointF pt = _canvas.Viewport.UnprojectPoint(e.Location);
                hit = FindWire(_canvas.Document, pt);
            }

            bool changed = SetCurrent(hit);
            // La etiqueta sigue al cursor: repintar aunque sea el mismo cable.
            if (!changed && Current != null) _canvas.Invalidate();
        }

        private static bool SetCurrent(Wire w)
        {
            if (w == null && Current == null) return false;
            if (w != null && w.SameAs(Current)) return false;

            Current = w;
            _desc = null;
            WireChanged?.Invoke(w);
            _canvas?.Invalidate();
            return true;
        }

        // Todos los cables del documento: cada input (de componente o param suelto) con sus Sources.
        public static IEnumerable<Wire> AllWires(GH_Document doc)
        {
            foreach (IGH_DocumentObject obj in doc.Objects)
            {
                if (obj is IGH_Component comp)
                {
                    foreach (IGH_Param input in comp.Params.Input)
                        foreach (IGH_Param src in input.Sources)
                            yield return new Wire { Source = src, Target = input };
                }
                else if (obj is IGH_Param param)
                {
                    foreach (IGH_Param src in param.Sources)
                        yield return new Wire { Source = src, Target = param };
                }
            }
        }

        // El cable mas cercano al punto, si esta a menos de HitPixels.
        private static Wire FindWire(GH_Document doc, PointF pt)
        {
            float zoom = _canvas.Viewport.Zoom;
            float maxDist = HitPixels / Math.Max(zoom, 0.01f); // pixeles -> unidades del canvas

            Wire best = null;
            float bestDist = maxDist;

            foreach (Wire w in AllWires(doc))
            {
                if (w.Source.Attributes == null || w.Target.Attributes == null) continue;

                // Atajo: si el punto esta lejos de la caja de los dos extremos, saltarlo.
                PointF a = w.Source.Attributes.OutputGrip, b = w.Target.Attributes.InputGrip;
                RectangleF box = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y),
                                                     Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
                // Los cables que van "hacia atras" hacen una curva ancha: margen generoso en X.
                box.Inflate(Math.Abs(b.X - a.X) * 0.5f + 60f, maxDist + 2f);
                if (!box.Contains(pt)) continue;

                float d = DistanceToPolyline(w.Points(), pt);
                if (d < bestDist) { bestDist = d; best = w; }
            }
            return best;
        }

        private static float DistanceToPolyline(PointF[] pts, PointF p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Length - 1; i++)
                best = Math.Min(best, DistanceToSegment(pts[i], pts[i + 1], p));
            return best;
        }

        private static float DistanceToSegment(PointF a, PointF b, PointF p)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len2 = dx * dx + dy * dy;
            float t = len2 > 0 ? ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2 : 0;
            t = Math.Max(0, Math.Min(1, t));
            float cx = a.X + t * dx - p.X, cy = a.Y + t * dy - p.Y;
            return (float)Math.Sqrt(cx * cx + cy * cy);
        }

        // ------------------------------------------------------------------
        // Dibujo
        // ------------------------------------------------------------------

        // Resaltar el cable (coordenadas del canvas: escala con el zoom).
        private static void OnPaintWires(GH_Canvas canvas)
        {
            Wire w = Current;
            if (w == null || w.Source.Attributes == null || w.Target.Attributes == null) return;
            WireDescription d = CurrentDescription();
            Color c = d?.Color ?? Color.Gray;

            Graphics g = canvas.Graphics;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            PointF[] pts = w.Points();
            using (var glow = new Pen(Color.FromArgb(60, c), 9f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var line = new Pen(c, 3f) { LineJoin = LineJoin.Round })
            {
                g.DrawLines(glow, pts);
                g.DrawLines(line, pts);
            }

            g.SmoothingMode = oldSmooth;
        }

        // Etiqueta junto al cursor (coordenadas de pantalla: tamano fijo, no escala con el zoom).
        private static void OnPaintLabel(GH_Canvas canvas)
        {
            WireDescription d = CurrentDescription();
            if (d == null) return;

            Graphics g = canvas.Graphics;
            var saved = g.Transform;
            g.ResetTransform();
            var oldSmooth = g.SmoothingMode;
            var oldText = g.TextRenderingHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (var f1 = new Font("Segoe UI Semibold", 10f))
            using (var f2 = new Font("Segoe UI", 8.5f))
            {
                SizeF s1 = g.MeasureString(d.Line1, f1);
                SizeF s2 = string.IsNullOrEmpty(d.Line2) ? SizeF.Empty : g.MeasureString(d.Line2, f2);

                const float padX = 10, padY = 6, dot = 8, gap = 6;
                float w = padX + dot + gap + Math.Max(s1.Width, s2.Width) + padX;
                float h = padY + s1.Height + (s2.Height > 0 ? s2.Height - 2 : 0) + padY;

                // Junto al cursor; si no cabe a la derecha o abajo, se pone del otro lado.
                float x = _mouse.X + 16, y = _mouse.Y + 18;
                if (x + w > canvas.ClientSize.Width - 4) x = _mouse.X - 16 - w;
                if (y + h > canvas.ClientSize.Height - 4) y = _mouse.Y - 18 - h;

                var rect = new RectangleF(x, y, w, h);
                using (GraphicsPath box = RoundedRect(rect, 6))
                using (var back = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                using (var border = new Pen(Color.FromArgb(200, d.Color), 1.2f))
                using (var dotBrush = new SolidBrush(d.Color))
                using (var text = new SolidBrush(Color.FromArgb(30, 34, 44)))
                using (var sub = new SolidBrush(Color.FromArgb(105, 112, 128)))
                {
                    // Sombra suave
                    using (GraphicsPath shadow = RoundedRect(new RectangleF(x + 1, y + 2, w, h), 6))
                    using (var sb = new SolidBrush(Color.FromArgb(35, 0, 0, 0)))
                        g.FillPath(sb, shadow);

                    g.FillPath(back, box);
                    g.DrawPath(border, box);
                    g.FillEllipse(dotBrush, x + padX, y + padY + (s1.Height - dot) / 2, dot, dot);
                    g.DrawString(d.Line1, f1, text, x + padX + dot + gap, y + padY);
                    if (s2.Height > 0)
                        g.DrawString(d.Line2, f2, sub, x + padX + dot + gap, y + padY + s1.Height - 2);
                }
            }

            g.SmoothingMode = oldSmooth;
            g.TextRenderingHint = oldText;
            g.Transform = saved;
            saved.Dispose();
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
