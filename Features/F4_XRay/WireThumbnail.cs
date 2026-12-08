using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;

namespace GHDummies.XRay
{
    // Miniatura abstracta de lo que lleva un cable (lo que de verdad se esta creando).
    // Todo se guarda en coordenadas normalizadas 0..1 (x a la derecha, y hacia ARRIBA),
    // asi se puede dibujar de cualquier tamano.
    public class Thumb
    {
        public List<PointF[]> Lines = new List<PointF[]>(); // polilineas (curvas, bordes, barras)
        public List<PointF> Dots = new List<PointF>();       // puntos llenos
        public List<PointF> Hollow = new List<PointF>();     // puntos vacios (ej. "afuera" = 0)
        public bool Bars;                                     // true = Lines son barras (mas gruesas)
        public string Text;                                   // si no hay dibujo: texto corto ("3.84", "[0,2.5]")
        // Capas con su propio color (dibujos especiales, ej. Curve Closest Point). Se dibujan en orden.
        public List<(Thumb thumb, Color color)> Layers = new List<(Thumb, Color)>();
        public bool IsEmpty => Layers.Count == 0 && Lines.Count == 0 && Dots.Count == 0 && Hollow.Count == 0 && string.IsNullOrEmpty(Text);
    }

    public static class WireThumbnail
    {
        private const int MaxCurves = 2000;     // tope de curvas dibujadas (el nivel completo las dibuja todas)
        private const int MaxCurveList = 3000;  // curvas que juntamos antes de resumir
        private const int CurveSamples = 28;    // puntos por curva
        private const int MaxDots = 5000;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Detalle segun el nivel: 0 = resumida, 1 = media, 2 = detallada, 3 = COMPLETA (todo, sin resumir;
        // la usa el panel Process para ver el modelo entero).
        private static readonly int[] BinByLevel  = { 4, 7, 12, 1000 };  // cuadricula NxN para resumir (1000 = nunca)
        private static readonly int[] BarsByLevel = { 10, 20, 40, 60 };  // barras en graficas de numeros
        public const int FullLevel = 3;

        // Valores del nivel actual (se ponen al empezar Build).
        [ThreadStatic] private static int BinCells;
        private static int MaxShown => BinCells * BinCells; // mas de esto -> se resume
        [ThreadStatic] private static int MaxBars;

        public static Thumb Build(DataKind kind, List<object> items, int level = 0)
        {
            level = Math.Max(0, Math.Min(FullLevel, level));
            BinCells = BinByLevel[level];
            MaxBars = BarsByLevel[level];

            var t = new Thumb();
            if (items == null || items.Count == 0) return t;

            switch (kind)
            {
                case DataKind.Number:
                    if (items.Count == 1) t.Text = Short(((GH_Number)items[0]).Value);
                    else MakeBars(t, items.Cast<GH_Number>().Select(x => x.Value).ToList());
                    return t;

                case DataKind.Integer:
                {
                    var v = items.Cast<GH_Integer>().Select(x => x.Value).ToList();
                    if (v.Count == 1) t.Text = v[0].ToString(Inv);
                    else if (v.All(x => x >= 0 && x <= 2)) MakePattern(t, v.Select(x => x == 2).ToList());
                    else MakeBars(t, v.Select(x => (double)x).ToList());
                    return t;
                }

                case DataKind.Boolean:
                {
                    var v = items.Cast<GH_Boolean>().Select(x => x.Value).ToList();
                    if (v.Count == 1) t.Text = v[0] ? "true" : "false";
                    else MakePattern(t, v);
                    return t;
                }

                case DataKind.Interval:
                {
                    var iv = ((GH_Interval)items[0]).Value;
                    t.Text = "[" + Short(iv.T0) + ", " + Short(iv.T1) + "]";
                    return t;
                }

                case DataKind.Text:
                    t.Text = "abc";
                    return t;
            }

            // Geometria: juntar todo en coordenadas del mundo (vista desde arriba = X,Y) y normalizar.
            var lines = new List<List<Point3d>>();
            var dots = new List<Point3d>();
            var curveList = new List<Curve>();
            int curves = 0;

            foreach (object o in items)
            {
                switch (o)
                {
                    case GH_Point p:
                        if (dots.Count < MaxDots) dots.Add(p.Value);
                        break;
                    case GH_Box b:
                        AddBox(lines, b.Value);
                        break;
                    case GH_Mesh m when m.Value != null:
                        var naked = m.Value.GetNakedEdges();
                        if (naked != null) foreach (var pl in naked) lines.Add(pl.ToList());
                        else AddBox(lines, new Box(m.Value.GetBoundingBox(true)));
                        break;
                    case GH_Brep br when br.Value != null:
                        AddBrep(lines, br.Value, ref curves);
                        break;
                    case GH_Surface s when s.Value != null:
                        AddBrep(lines, s.Value, ref curves);
                        break;
                    default:
                        Curve c = AsCurve(o);
                        if (c != null && curveList.Count < MaxCurveList) curveList.Add(c);
                        break;
                }
            }

            // Version RESUMIDA: si hay muchos puntos o muchas curvas, dejamos uno por celda
            // de una cuadricula de BinCells x BinCells (ej. 244 puntos -> unos 12-16).
            BoundingBox bb = BoundingBox.Empty;
            foreach (var p in dots) bb.Union(p);
            foreach (var c in curveList) bb.Union(c.GetBoundingBox(false));
            foreach (var l in lines) foreach (var p in l) bb.Union(p);

            if (dots.Count > MaxShown) dots = Bin(dots, p => p, bb);
            if (curveList.Count > MaxShown) curveList = Bin(curveList, c => c.GetBoundingBox(false).Center, bb);
            // Muchas curvas pequenas (celdas, circulos): menos puntos por curva, se ven igual y es mas rapido.
            int samples = curveList.Count > 500 ? 10 : curveList.Count > 40 ? 14 : CurveSamples;
            foreach (var c in curveList)
            {
                if (curves >= MaxCurves) break;
                lines.Add(Sample(c, samples));
                curves++;
            }

            Normalize(t, lines, dots);
            return t;
        }

        // Curve Closest Point: la curva, los puntos y una linea de cada punto a su punto mas cercano.
        public static Thumb BuildClosest(List<(Point3d from, Point3d to)> pairs, List<Curve> curves)
        {
            var lines = curves.Select(c => Sample(c, 160)).ToList();
            foreach (var q in pairs) lines.Add(new List<Point3d> { q.from, q.to });

            // Todo junto se normaliza igual; despues lo separamos en capas con su color.
            var all = new Thumb();
            Normalize(all, lines, pairs.Select(q => q.from).ToList());

            var t = new Thumb();
            t.Layers.Add((new Thumb { Lines = all.Lines.Skip(curves.Count).ToList() },
                          Color.FromArgb(130, WireLabel.ColorOf(DataKind.Number))));   // distancias
            t.Layers.Add((new Thumb { Lines = all.Lines.Take(curves.Count).ToList() },
                          WireLabel.ColorOf(DataKind.Curve)));                        // la curva
            t.Layers.Add((new Thumb { Dots = all.Dots }, WireLabel.ColorOf(DataKind.Point)));
            return t;
        }

        // Deja como maximo un elemento por celda: el mas cercano al centro de la celda.
        private static List<T> Bin<T>(List<T> items, Func<T, Point3d> center, BoundingBox bb)
        {
            double sx = Math.Max(bb.Max.X - bb.Min.X, 1e-9), sy = Math.Max(bb.Max.Y - bb.Min.Y, 1e-9);
            var best = new Dictionary<int, (T item, double dist)>();
            foreach (T it in items)
            {
                Point3d p = center(it);
                double u = (p.X - bb.Min.X) / sx * BinCells, v = (p.Y - bb.Min.Y) / sy * BinCells;
                int cx = Math.Min(BinCells - 1, Math.Max(0, (int)u));
                int cy = Math.Min(BinCells - 1, Math.Max(0, (int)v));
                double du = u - (cx + 0.5), dv = v - (cy + 0.5);
                double d = du * du + dv * dv;
                int key = cy * BinCells + cx;
                if (!best.TryGetValue(key, out var cur) || d < cur.dist) best[key] = (it, d);
            }
            return best.Values.Select(x => x.item).ToList();
        }

        // ---- geometria -> listas de puntos 3D ----

        private static Curve AsCurve(object o)
        {
            switch (o)
            {
                case GH_Curve c:     return c.Value;
                case GH_Line l:      return new LineCurve(l.Value);
                case GH_Arc a:       return new ArcCurve(a.Value);
                case GH_Circle ci:   return new ArcCurve(ci.Value);
                case GH_Rectangle r: return r.Value.ToNurbsCurve();
                default:             return null;
            }
        }

        private static List<Point3d> Sample(Curve c, int n = CurveSamples)
        {
            var pts = new List<Point3d>();
            for (int i = 0; i <= n; i++)
                pts.Add(c.PointAt(c.Domain.ParameterAt(i / (double)n)));
            return pts;
        }

        private static void AddBrep(List<List<Point3d>> lines, Brep brep, ref int curves)
        {
            foreach (BrepEdge e in brep.Edges)
            {
                if (curves >= MaxCurves) return;
                lines.Add(Sample(e.DuplicateCurve()));
                curves++;
            }
        }

        private static void AddBox(List<List<Point3d>> lines, Box box)
        {
            Point3d[] c = box.GetCorners();
            if (c == null || c.Length < 8) return;
            int[,] edges = { {0,1},{1,2},{2,3},{3,0},{4,5},{5,6},{6,7},{7,4},{0,4},{1,5},{2,6},{3,7} };
            for (int i = 0; i < 12; i++)
                lines.Add(new List<Point3d> { c[edges[i, 0]], c[edges[i, 1]] });
        }

        // Escala todo (manteniendo proporciones) para que quepa en el cuadro 0..1.
        private static void Normalize(Thumb t, List<List<Point3d>> lines, List<Point3d> dots)
        {
            var all = lines.SelectMany(x => x).Concat(dots).ToList();
            if (all.Count == 0) return;

            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X);
            double minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            double size = Math.Max(maxX - minX, maxY - minY);
            if (size < 1e-9) size = 1;
            double offX = (size - (maxX - minX)) / 2, offY = (size - (maxY - minY)) / 2;

            PointF N(Point3d p) => new PointF((float)((p.X - minX + offX) / size), (float)((p.Y - minY + offY) / size));

            foreach (var l in lines) t.Lines.Add(l.Select(N).ToArray());
            foreach (var d in dots) t.Dots.Add(N(d));
        }

        // ---- numeros y patrones ----

        // Mini grafica de barras con hasta 16 valores repartidos.
        private static void MakeBars(Thumb t, List<double> v)
        {
            t.Bars = true;
            int n = Math.Min(MaxBars, v.Count);
            double lo = Math.Min(0, v.Min()), hi = v.Max();
            if (hi - lo < 1e-12) hi = lo + 1;
            for (int i = 0; i < n; i++)
            {
                double val = v[(int)((long)i * v.Count / n)];
                float x = (i + 0.5f) / n;
                float h = (float)((val - lo) / (hi - lo));
                t.Lines.Add(new[] { new PointF(x, 0), new PointF(x, Math.Max(0.04f, h)) });
            }
        }

        // Rejilla de puntos: llenos = verdadero/adentro, vacios = falso/afuera (hasta NxN).
        private static void MakePattern(Thumb t, List<bool> v)
        {
            int n = Math.Min(MaxShown, v.Count);
            int cols = (int)Math.Ceiling(Math.Sqrt(n));
            int rows = (int)Math.Ceiling(n / (double)cols);
            for (int i = 0; i < n; i++)
            {
                bool val = v[(int)((long)i * v.Count / n)];
                var p = new PointF((i % cols + 0.5f) / cols, 1 - (i / cols + 0.5f) / rows);
                (val ? t.Dots : t.Hollow).Add(p);
            }
        }

        // Dibuja las lineas y puntos de la miniatura dentro de "area" (y hacia arriba, como en Rhino).
        // "u" = unidad de grosor (1 = tamano normal). Lo usan las particulas y el widget Proceso.
        // "dotScale" agranda solo los puntos (el panel Process usa 1.6).
        public static void Draw(Graphics g, Thumb t, RectangleF area, Color c, float u, float dotScale = 1f)
        {
            foreach (var layer in t.Layers) Draw(g, layer.thumb, area, layer.color, u, dotScale);

            float x0 = area.X, y0 = area.Y, w = area.Width, h = area.Height;
            PointF Map(PointF q) => new PointF(x0 + q.X * w, y0 + (1 - q.Y) * h);

            float lineW = t.Bars ? Math.Max(0.6f * u, w / Math.Max(1, t.Lines.Count) * 0.45f) : 0.75f * u;
            using (var pen = new Pen(c, lineW) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
            {
                if (!t.Bars)
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                }
                foreach (PointF[] line in t.Lines)
                {
                    if (line.Length < 2) continue;
                    g.DrawLines(pen, Array.ConvertAll(line, Map));
                }
            }

            int nDots = t.Dots.Count + t.Hollow.Count;
            float r0 = (nDots > 60 ? 0.6f * u : nDots > 25 ? 0.85f * u : nDots > 12 ? 1.25f * u : 1.6f * u) * dotScale;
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

        private static string Short(double v)
        {
            double a = Math.Abs(v);
            if (a >= 1000) return v.ToString("0", Inv);
            if (a >= 100) return v.ToString("0.#", Inv);
            return v.ToString("0.##", Inv);
        }
    }
}
