using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;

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
            _timer.Tick += (s, e) => _canvas.Invalidate();

            // Solo animamos mientras hay un cable resaltado (no gastar CPU si no).
            WireInspector.WireChanged += w =>
            {
                if (w != null) { _start = DateTime.Now; _timer.Start(); }
                else _timer.Stop();
            };

            // Se registra despues de WireInspector: se dibuja ENCIMA del cable resaltado.
            canvas.CanvasPostPaintWires += OnPaint;
        }

        private static void OnPaint(GH_Canvas canvas)
        {
            Wire w = WireInspector.Current;
            if (w == null || w.Source.Attributes == null || w.Target.Attributes == null) return;
            WireDescription d = WireInspector.CurrentDescription();
            if (d == null || d.Count == 0) return;

            PointF[] pts = w.Points();   // ya ordenados de la salida a la entrada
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
            float travelled = (float)(DateTime.Now - _start).TotalSeconds * speed;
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
                // Zona interior donde va el dibujo (y hacia arriba, como en Rhino).
                float m = 6f * u;
                float x0 = rect.X + m, y0 = rect.Y + m, w = rect.Width - 2 * m, h = rect.Height - 2 * m;
                PointF Map(PointF q) => new PointF(x0 + q.X * w, y0 + (1 - q.Y) * h);

                float lineW = t.Bars ? Math.Max(0.6f * u, w / Math.Max(1, t.Lines.Count) * 0.45f) : 0.75f * u;
                using (var pen = new Pen(c, lineW) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (t.Bars) { pen.StartCap = LineCap.Flat; pen.EndCap = LineCap.Flat; }
                    foreach (PointF[] line in t.Lines)
                    {
                        if (line.Length < 2) continue;
                        g.DrawLines(pen, Array.ConvertAll(line, Map));
                    }
                }

                int nDots = t.Dots.Count + t.Hollow.Count;
                float r0 = nDots > 60 ? 0.6f * u : nDots > 25 ? 0.85f * u : nDots > 12 ? 1.25f * u : 1.6f * u;
                using (var fill = new SolidBrush(c))
                using (var ring = new Pen(c, 0.5f * u))
                {
                    foreach (PointF q in t.Dots)
                    {
                        PointF s = Map(q);
                        g.FillEllipse(fill, s.X - r0, s.Y - r0, 2 * r0, 2 * r0);
                    }
                    foreach (PointF q in t.Hollow)
                    {
                        PointF s = Map(q);
                        g.DrawEllipse(ring, s.X - r0, s.Y - r0, 2 * r0, 2 * r0);
                    }
                }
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
