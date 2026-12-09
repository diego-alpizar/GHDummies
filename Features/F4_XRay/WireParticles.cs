using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;

namespace GHDummies.XRay
{
    // F4a (parte b): por el cable resaltado viaja una MINIATURA de lo que lleva
    // (lo que de verdad se esta creando, visto desde arriba): la media forma, la forma completa,
    // la rejilla de puntos, los circulos... Los numeros se ven como mini grafica de barras y
    // los patrones (0/2, true/false) como puntos llenos y vacios.
    //  - Velocidad constante en pantalla (igual en cables cortos y largos), de la salida a la entrada.
    //  - "Zoom semantico", como los componentes de Grasshopper:
    //      zoom normal  -> tamano fijo en pantalla, version resumida
    //      zoom medio   -> el cuadro crece con el zoom, mas detalle + texto debajo
    //      zoom grande  -> aun mas detalle
    //  - Dos modos (flecha del boton "Wire X-Ray"):
    //      Play One -> solo el cable bajo el cursor
    //      Play All -> todos los cables a la vez, cada uno con el color de su tipo
    public static class WireParticles
    {
        // Ajustes (en pixeles de pantalla).
        public static float SpeedPx = 45f;     // velocidad: pixeles por segundo (lento)
        public static float SpacingPx = 260f;  // distancia entre una miniatura y la siguiente (cables largos)
        public static float SizePx = 36f;      // lado del cuadrito con zoom normal

        // A partir de que zoom se pasa al nivel de detalle 1 y 2.
        public static float ZoomLevel1 = 1.5f;
        public static float ZoomLevel2 = 2.5f;

        private const int Fps = 30;

        private static GH_Canvas _canvas;
        private static Timer _timer;
        private static DateTime _start;

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            _timer = new Timer { Interval = 1000 / Fps };
            _timer.Tick += (s, e) => { Watch(_canvas.Document); _canvas.Invalidate(); };

            WireInspector.WireChanged += w =>
            {
                if (w != null) _start = DateTime.Now;
                UpdateTimer();
            };
            GHDSettings.Changed += (f, on) => { if (f == Feature.WireXRay) UpdateTimer(); };
            GHDSettings.XRayModeChanged += m => UpdateTimer();
            UpdateTimer(); // por si Play All quedo elegido la ultima vez

            // Se registra despues de WireInspector: se dibuja ENCIMA del cable resaltado.
            canvas.CanvasPostPaintWires += OnPaint;
        }

        private static bool PlayAll => GHDSettings.IsOn(Feature.WireXRay) && GHDSettings.XRay == XRayMode.PlayAll;

        // Solo animamos cuando hay algo que animar (no gastar CPU si no).
        private static void UpdateTimer()
        {
            bool run = GHDSettings.IsOn(Feature.WireXRay) && (PlayAll || WireInspector.Current != null);
            if (PlayAll && !_wasAll) _startAll = DateTime.Now;
            _wasAll = PlayAll;
            _timer.Interval = 1000 / (PlayAll ? FpsAll : Fps);
            if (run) _timer.Start(); else _timer.Stop();
        }

        // ------------------------------------------------------------------
        // Play All: que lleva cada cable (se guarda hasta que el script recalcula)
        // ------------------------------------------------------------------

        private const int FpsAll = 20;       // un poco menos: se redibuja todo el tiempo
        private const int MaxWires = 250;    // tope en scripts enormes
        private static bool _wasAll;
        private static DateTime _startAll;
        private static GH_Document _doc;
        private static readonly Dictionary<IGH_Param, WireDescription> _cache = new Dictionary<IGH_Param, WireDescription>();

        // Vigilar el documento abierto: cuando recalcula, los datos guardados ya no sirven.
        private static void Watch(GH_Document doc)
        {
            if (doc == _doc) return;
            if (_doc != null) _doc.SolutionEnd -= OnSolution;
            _doc = doc;
            _cache.Clear();
            if (_doc != null) _doc.SolutionEnd += OnSolution;
        }

        private static void OnSolution(object sender, GH_SolutionEventArgs e) => _cache.Clear();

        private static WireDescription Describe(IGH_Param source)
        {
            if (!_cache.TryGetValue(source, out WireDescription d))
                _cache[source] = d = WireLabel.Describe(source, null);
            return d;
        }

        private static void OnPaint(GH_Canvas canvas)
        {
            if (!GHDSettings.IsOn(Feature.WireXRay)) return;

            if (!PlayAll)
            {
                Wire w = WireInspector.Current;
                if (w == null || w.Source.Attributes == null || w.Target.Attributes == null) return;
                WireDescription d = WireInspector.CurrentDescription();
                if (d != null && d.Count > 0) DrawFlow(canvas, w.Points(), d, _start);
                return;
            }

            if (canvas.Document == null) return;
            Watch(canvas.Document);
            RectangleF view = canvas.Viewport.VisibleRegion;
            var flows = new List<(PointF[] pts, WireDescription d)>();
            foreach (Wire w in WireInspector.AllWires(canvas.Document))
            {
                if (flows.Count >= MaxWires) break;
                if (w.Source.Attributes == null || w.Target.Attributes == null) continue;
                if (w.Target.WireDisplay == GH_ParamWireDisplay.hidden) continue; // cable escondido por el usuario
                WireDescription d = Describe(w.Source);
                if (d.Count == 0) continue;
                PointF[] pts = w.Points();
                if (pts.Length < 2 || !view.IntersectsWith(BoundsOf(pts))) continue; // fuera de la pantalla
                flows.Add((pts, d));
            }

            // Primero todos los cables de color y despues las miniaturas, para que queden encima.
            Graphics g = canvas.Graphics;
            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var f in flows)
                using (var glow = new Pen(Color.FromArgb(45, f.d.Color), 7f) { LineJoin = LineJoin.Round })
                using (var line = new Pen(f.d.Color, 2.2f) { LineJoin = LineJoin.Round })
                {
                    g.DrawLines(glow, f.pts);
                    g.DrawLines(line, f.pts);
                }
            g.SmoothingMode = oldSmooth;
            foreach (var f in flows) DrawFlow(canvas, f.pts, f.d, _startAll);
        }

        private static RectangleF BoundsOf(PointF[] pts)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (PointF p in pts)
            {
                x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X);
                y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
            }
            return RectangleF.FromLTRB(x0 - 20, y0 - 20, x1 + 20, y1 + 20);
        }

        // Las miniaturas que viajan por un cable. pts = ya ordenados de la salida a la entrada.
        private static void DrawFlow(GH_Canvas canvas, PointF[] pts, WireDescription d, DateTime start)
        {
            if (pts.Length < 2) return;

            // Largo acumulado de la polilinea (para mover la miniatura por distancia).
            float[] acc = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
                acc[i] = acc[i - 1] + Dist(pts[i - 1], pts[i]);
            float total = acc[acc.Length - 1];
            if (total <= 0) return;

            float zoom = Math.Max(canvas.Viewport.Zoom, 0.05f);
            float px = 1f / zoom;  // 1 pixel de pantalla = px unidades del canvas

            // Tamano: con zoom <= 1 es fijo en pantalla; con mas zoom crece como un componente.
            float size = SizePx * Math.Max(px, 1f);
            int level = zoom >= ZoomLevel2 ? 2 : zoom >= ZoomLevel1 ? 1 : 0;

            // Con zoom el cuadro es mas grande: va un poco mas rapido para no tardar en aparecer.
            // (100% = igual · 250% ≈ 2x · 880% ≈ 4.6x en pantalla)
            float zoomBoost = (float)Math.Pow(Math.Max(1f, zoom), 0.7);
            float speed = SpeedPx * px * zoomBoost, spacing = SpacingPx * px;
            // Cable corto: la siguiente sale en cuanto la anterior llega al otro lado (sin esperar).
            // Cable largo: se mantiene la separacion normal (se ven dos o mas a la vez).
            spacing = Math.Max(size * 1.8f, Math.Min(spacing, total));

            Graphics g = canvas.Graphics;
            var oldSmooth = g.SmoothingMode;
            var oldText = g.TextRenderingHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            Thumb thumb = d.ThumbFor(level);

            // Distancia recorrida desde que se resalto el cable. La primera miniatura sale de la salida.
            float travelled = (float)(DateTime.Now - start).TotalSeconds * speed;
            float offset = travelled % spacing;
            // Cada "spacing" sale una miniatura nueva; las que aun no han salido (s > travelled) no se dibujan.
            for (float s = offset; s <= total; s += spacing)
            {
                if (s > travelled) break;

                // Aparece y desaparece suavemente cerca de los extremos.
                float edge = Math.Min(s, total - s);
                float fade = Math.Max(0f, Math.Min(1f, edge / (size * 0.5f)));
                int alpha = (int)(255 * fade);
                if (alpha < 8) continue;

                PointF p = PointAt(pts, acc, s);
                DrawThumb(g, d, thumb, p, size, alpha, level > 0);
            }

            g.SmoothingMode = oldSmooth;
            g.TextRenderingHint = oldText;
        }

        // Dibuja el cuadrito con la miniatura, centrado en p.
        // "u" = unidad de diseno: todo se dibuja como si el cuadro midiera 36, y se escala con el.
        private static void DrawThumb(Graphics g, WireDescription d, Thumb t, PointF p, float size, int alpha, bool caption)
        {
            float u = size / 36f;
            Color c = Color.FromArgb(alpha, d.Color);

            // Con texto (un numero, un dominio): etiqueta redondeada del ancho del texto.
            if (!string.IsNullOrEmpty(t.Text))
            {
                using (var font = new Font("Segoe UI Semibold", 10f * u, GraphicsUnit.Pixel))
                {
                    SizeF ts = g.MeasureString(t.Text, font);
                    var r = new RectangleF(p.X - ts.Width / 2 - 3 * u, p.Y - ts.Height / 2 - 1 * u,
                                           ts.Width + 6 * u, ts.Height + 2 * u);
                    using (GraphicsPath box = WireInspector.RoundedRect(r, 5 * u))
                    using (var back = new SolidBrush(Color.FromArgb(alpha * 245 / 255, 255, 255, 255)))
                    using (var border = new Pen(c, 1.2f * u))
                    using (var text = new SolidBrush(c))
                    {
                        g.FillPath(back, box);
                        g.DrawPath(border, box);
                        g.DrawString(t.Text, font, text, r.X + 3 * u, r.Y + 1 * u);
                    }
                }
                return;
            }

            // Cuadrito blanco con borde del color del tipo.
            var rect = new RectangleF(p.X - size / 2, p.Y - size / 2, size, size);
            using (GraphicsPath box = WireInspector.RoundedRect(rect, 5 * u))
            using (var back = new SolidBrush(Color.FromArgb(alpha * 245 / 255, 255, 255, 255)))
            using (var border = new Pen(c, 1.2f * u))
            {
                using (GraphicsPath shadow = WireInspector.RoundedRect(new RectangleF(rect.X, rect.Y + 1.5f * u, size, size), 5 * u))
                using (var sb = new SolidBrush(Color.FromArgb(alpha * 40 / 255, 0, 0, 0)))
                    g.FillPath(sb, shadow);
                g.FillPath(back, box);
                g.DrawPath(border, box);
            }

            if (t.IsEmpty)
            {
                // Sin miniatura: un rombo pequeno.
                float s = 4.5f * u;
                using (var fill = new SolidBrush(c))
                    g.FillPolygon(fill, new[] { new PointF(p.X, p.Y - s), new PointF(p.X + s, p.Y),
                                                new PointF(p.X, p.Y + s), new PointF(p.X - s, p.Y) });
            }
            else
            {
                // Zona interior donde va el dibujo.
                float m = 6f * u;
                var area = new RectangleF(rect.X + m, rect.Y + m, rect.Width - 2 * m, rect.Height - 2 * m);
                WireThumbnail.Draw(g, t, area, c, u);
            }

            // Con zoom: texto debajo del cuadro ("244 points"), como los detalles extra de un componente.
            if (caption && !string.IsNullOrEmpty(d.Line1))
            {
                using (var font = new Font("Segoe UI", 5.5f * u, GraphicsUnit.Pixel))
                using (var text = new SolidBrush(Color.FromArgb(alpha, 40, 44, 54)))
                using (var back = new SolidBrush(Color.FromArgb(alpha * 220 / 255, 255, 255, 255)))
                {
                    SizeF ts = g.MeasureString(d.Line1, font);
                    var r = new RectangleF(p.X - ts.Width / 2 - 2 * u, rect.Bottom + 2.5f * u, ts.Width + 4 * u, ts.Height);
                    using (GraphicsPath tag = WireInspector.RoundedRect(r, 2.5f * u))
                        g.FillPath(back, tag);
                    g.DrawString(d.Line1, font, text, r.X + 2 * u, r.Y);
                }
            }
        }

        // Punto a una distancia "s" a lo largo de la polilinea.
        private static PointF PointAt(PointF[] pts, float[] acc, float s)
        {
            int i = 1;
            while (i < pts.Length - 1 && acc[i] < s) i++;
            PointF a = pts[i - 1], b = pts[i];
            float seg = acc[i] - acc[i - 1];
            float u = seg > 0 ? (s - acc[i - 1]) / seg : 0;
            return new PointF(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u);
        }

        private static float Dist(PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
