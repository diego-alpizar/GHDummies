using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

namespace GHDummies.XRay
{
    // Tipos de dato que sabemos nombrar en espanol (cada uno con su color, CLAUDE.md 6.3).
    public enum DataKind
    {
        Empty, Point, Curve, Number, Integer, Boolean, Interval, Box, Circle,
        Brep, Surface, Mesh, Text, Vector, Plane, Mixed, Other
    }

    // Resultado de "leer" un cable: que lleva, cuantos y como lo decimos.
    public class WireDescription
    {
        public DataKind Kind = DataKind.Empty;
        public string Line1 = "";          // ej. "312 puntos" o "1 dominio: de 0.00 a 3.84"
        public string Line2 = "";          // ej. "3 ramas × 5" (vacio si es una sola lista)
        public Color Color = Color.Gray;   // color del tipo
        public int Count;                  // numero total de items
        public List<object> Sample = new List<object>(); // algunos items (para las particulas)
        public List<object> Items = new List<object>(); // todos los items (para las miniaturas)

        // Miniatura segun el nivel de detalle (0 = resumida, 1 = media, 2 = detallada).
        // Se calcula una sola vez por nivel y se guarda.
        private readonly Dictionary<int, Thumb> _thumbs = new Dictionary<int, Thumb>();
        public Thumb ThumbFor(int level)
        {
            if (_thumbs.TryGetValue(level, out Thumb t)) return t;
            try { t = WireThumbnail.Build(Kind, Items, level); }
            catch { t = new Thumb(); } // si una geometria rara falla, seguimos sin miniatura
            _thumbs[level] = t;
            return t;
        }
    }

    // Convierte los datos de un output (param.VolatileData) en una frase corta en espanol.
    public static class WireLabel
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Colores por tipo (CLAUDE.md 6.3).
        public static Color ColorOf(DataKind k)
        {
            switch (k)
            {
                case DataKind.Point:    return ColorTranslator.FromHtml("#7F77DD");
                case DataKind.Curve:    return ColorTranslator.FromHtml("#D85A30");
                case DataKind.Number:
                case DataKind.Integer:  return ColorTranslator.FromHtml("#1D9E75");
                case DataKind.Boolean:  return ColorTranslator.FromHtml("#BA7517"); // "patron"
                case DataKind.Interval: return ColorTranslator.FromHtml("#D4537E");
                case DataKind.Box:      return ColorTranslator.FromHtml("#888780");
                case DataKind.Circle:   return ColorTranslator.FromHtml("#EF9F27");
                default:                return Color.FromArgb(95, 107, 122);        // gris neutro
            }
        }

        // Nombre en ingles (singular, plural). Los textos en pantalla van en ingles.
        private static (string one, string many) NameOf(DataKind k)
        {
            switch (k)
            {
                case DataKind.Point:    return ("point", "points");
                case DataKind.Curve:    return ("curve", "curves");
                case DataKind.Number:   return ("number", "numbers");
                case DataKind.Integer:  return ("integer", "integers");
                case DataKind.Boolean:  return ("boolean", "booleans");
                case DataKind.Interval: return ("domain", "domains");
                case DataKind.Box:      return ("box", "boxes");
                case DataKind.Circle:   return ("circle", "circles");
                case DataKind.Brep:     return ("brep", "breps");
                case DataKind.Surface:  return ("surface", "surfaces");
                case DataKind.Mesh:     return ("mesh", "meshes");
                case DataKind.Text:     return ("text", "texts");
                case DataKind.Vector:   return ("vector", "vectors");
                case DataKind.Plane:    return ("plane", "planes");
                default:                return ("item", "items");
            }
        }

        // Que tipo es un item suelto del arbol.
        public static DataKind KindOf(object item)
        {
            switch (item)
            {
                case null:          return DataKind.Empty;
                case GH_Point _:    return DataKind.Point;
                case GH_Circle _:   return DataKind.Circle;   // antes que Curve
                case GH_Curve _:
                case GH_Line _:
                case GH_Arc _:
                case GH_Rectangle _: return DataKind.Curve;
                case GH_Number _:   return DataKind.Number;
                case GH_Integer _:  return DataKind.Integer;
                case GH_Boolean _:  return DataKind.Boolean;
                case GH_Interval _: return DataKind.Interval;
                case GH_Box _:      return DataKind.Box;
                case GH_Surface _:  return DataKind.Surface;
                case GH_Brep _:     return DataKind.Brep;
                case GH_Mesh _:     return DataKind.Mesh;
                case GH_String _:   return DataKind.Text;
                case GH_Vector _:   return DataKind.Vector;
                case GH_Plane _:    return DataKind.Plane;
                default:            return DataKind.Other;
            }
        }

        // Funcion principal: describe lo que sale de "source" y entra en "target".
        public static WireDescription Describe(IGH_Param source, IGH_Param target)
        {
            var d = new WireDescription();
            IGH_Structure tree = source?.VolatileData;

            if (tree == null || tree.IsEmpty || tree.DataCount == 0)
            {
                d.Line1 = "empty: no data";
                d.Color = ColorOf(DataKind.Empty);
                return d;
            }

            // Recorrer todos los items (sin los nulos) y contar por tipo.
            var items = new List<object>();
            foreach (object o in tree.AllData(true)) items.Add(o);
            d.Count = items.Count;

            var kinds = items.Select(KindOf).Distinct().ToList();
            d.Kind = kinds.Count == 1 ? kinds[0] : DataKind.Mixed;
            d.Color = ColorOf(d.Kind);

            // Muestra de hasta 12 items repartidos (para las particulas).
            int step = Math.Max(1, items.Count / 12);
            for (int i = 0; i < items.Count && d.Sample.Count < 12; i += step) d.Sample.Add(items[i]);

            d.Items = items;

            d.Line1 = MainLine(d.Kind, items);
            d.Line2 = TreeLine(tree);

            // Pista didactica: el input de destino aplana o injerta los datos al entrar.
            if (target != null)
            {
                if (target.DataMapping == GH_DataMapping.Flatten)
                    d.Line2 = Join(d.Line2, "↓ flattened on input: arrives as 1 list");
                else if (target.DataMapping == GH_DataMapping.Graft)
                    d.Line2 = Join(d.Line2, "↑ grafted on input: 1 branch per item");
            }
            return d;
        }

        // Primera linea: cantidad + tipo, y el valor si es uno solo.
        private static string MainLine(DataKind kind, List<object> items)
        {
            int n = items.Count;
            var (one, many) = NameOf(kind);
            string count = n == 1 ? "1 " + one : n + " " + many;

            switch (kind)
            {
                case DataKind.Number:
                {
                    var v = items.Cast<GH_Number>().Select(x => x.Value).ToList();
                    if (n == 1) return "1 number: " + F(v[0]);
                    return count + " (from " + F(v.Min()) + " to " + F(v.Max()) + ")";
                }
                case DataKind.Integer:
                {
                    var v = items.Cast<GH_Integer>().Select(x => x.Value).ToList();
                    if (n == 1) return "1 integer: " + v[0];
                    // Caso Point In Curve (R): 0 = afuera, 1 = en el borde, 2 = adentro.
                    if (v.All(x => x >= 0 && x <= 2) && v.Contains(2))
                    {
                        int fuera = v.Count(x => x == 0), borde = v.Count(x => x == 1), dentro = v.Count(x => x == 2);
                        string s = n + " values: " + dentro + " inside (2) · " + fuera + " outside (0)";
                        if (borde > 0) s += " · " + borde + " on edge (1)";
                        return s;
                    }
                    return count + " (from " + v.Min() + " to " + v.Max() + ")";
                }
                case DataKind.Boolean:
                {
                    var v = items.Cast<GH_Boolean>().Select(x => x.Value).ToList();
                    if (n == 1) return "1 boolean: " + (v[0] ? "true" : "false");
                    return count + ": " + v.Count(x => x) + " true · " + v.Count(x => !x) + " false";
                }
                case DataKind.Interval:
                {
                    var v = items.Cast<GH_Interval>().ToList();
                    if (n == 1) return "1 domain: from " + F(v[0].Value.T0) + " to " + F(v[0].Value.T1);
                    return count;
                }
                case DataKind.Curve:
                {
                    int closed = 0;
                    foreach (object o in items)
                        if (o is GH_Curve c && c.Value != null && c.Value.IsClosed) closed++;
                        else if (o is GH_Rectangle) closed++;
                    int open = n - closed;
                    if (n == 1) return "1 " + (closed == 1 ? "closed" : "open") + " curve";
                    if (open == 0) return n + " closed curves";
                    if (closed == 0) return n + " open curves";
                    return n + " curves (" + closed + " closed, " + open + " open)";
                }
                case DataKind.Circle:
                {
                    if (n == 1) return "1 circle: radius " + F(((GH_Circle)items[0]).Value.Radius);
                    var r = items.Cast<GH_Circle>().Select(x => x.Value.Radius).ToList();
                    return count + " (radius from " + F(r.Min()) + " to " + F(r.Max()) + ")";
                }
                case DataKind.Text:
                    if (n == 1) return "1 text: \"" + Short(((GH_String)items[0]).Value) + "\"";
                    return count;
                case DataKind.Mixed:
                    return n + " items of mixed types";
                default:
                    return count;
            }
        }

        // Segunda linea: estructura del arbol ("3 ramas × 5"), vacia si es una sola lista.
        private static string TreeLine(IGH_Structure tree)
        {
            int ramas = tree.PathCount;
            if (ramas <= 1) return "";

            var tam = new List<int>();
            for (int i = 0; i < ramas; i++) tam.Add(tree.get_Branch(i)?.Count ?? 0);

            if (tam.All(x => x == tam[0])) return ramas + " branches × " + tam[0];
            return ramas + " branches (" + tam.Min() + " to " + tam.Max() + " per branch)";
        }

        private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : a + "  ·  " + b;

        private static string F(double x) => x.ToString("0.00", Inv);

        private static string Short(string s)
        {
            if (s == null) return "";
            return s.Length > 24 ? s.Substring(0, 24) + "…" : s;
        }
    }
}
