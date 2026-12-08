using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace GHDummies.Toolbar
{
    // Iconos de los botones (24x24).
    // Si existe un PNG embebido en Resources/Icons/<Nombre>.png se usa ese (diseno final).
    // Si no, se dibuja un icono provisional aqui mismo, para poder probar ya.
    public static class ToolbarIcons
    {
        public static readonly Color Blue = Color.FromArgb(47, 107, 255);
        public static readonly Color BlueDark = Color.FromArgb(30, 80, 220);
        public static readonly Color Light = Color.FromArgb(235, 238, 244);

        public static Bitmap For(Feature f) => LoadPng(f.ToString()) ?? Draw(f);

        public static Bitmap Logo() => LoadPng("Logo") ?? DrawOwl();

        // Busca un recurso que termine en "Icons.<name>.png" (Resources/Icons/<name>.png en el .csproj).
        private static Bitmap LoadPng(string name)
        {
            Assembly asm = typeof(ToolbarIcons).Assembly;
            foreach (string res in asm.GetManifestResourceNames())
            {
                if (!res.EndsWith("Icons." + name + ".png")) continue;
                using (Stream s = asm.GetManifestResourceStream(res))
                    if (s != null) return new Bitmap(s);
            }
            return null;
        }

        private static Bitmap Canvas(out Graphics g)
        {
            var bmp = new Bitmap(24, 24);
            g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            return bmp;
        }

        private static Bitmap Draw(Feature f)
        {
            Bitmap bmp = Canvas(out Graphics g);
            using (g)
            using (var fill = new SolidBrush(Color.FromArgb(150, Blue)))
            using (var solid = new SolidBrush(BlueDark))
            using (var pen = new Pen(BlueDark, 1.6f))
            using (var dash = new Pen(BlueDark, 1.4f) { DashPattern = new[] { 2f, 2f } })
            {
                switch (f)
                {
                    case Feature.ClipPreview:
                        // Burbuja de tooltip con un "play" adentro.
                        g.FillRectangle(fill, 3, 4, 18, 13);
                        g.DrawRectangle(pen, 3, 4, 18, 13);
                        g.FillPolygon(solid, new[] { new PointF(3, 17), new PointF(8, 17), new PointF(4, 21) });
                        g.FillPolygon(Brushes.White, new[] { new PointF(10, 7.5f), new PointF(10, 13.5f), new PointF(15, 10.5f) });
                        break;
                    case Feature.SmartConnect:
                        // Componente solido -> cable punteado -> componente fantasma.
                        g.FillRectangle(solid, 2, 8, 7, 8);
                        g.DrawBezier(dash, 9, 12, 13, 12, 11, 12, 15, 12);
                        g.FillRectangle(fill, 15, 8, 7, 8);
                        g.DrawRectangle(dash, 15, 8, 7, 8);
                        break;
                    case Feature.WireXRay:
                        // Cable curvo con datos (bolitas) viajando y un marco de escaneo.
                        g.DrawBezier(pen, 2, 18, 10, 18, 14, 6, 22, 6);
                        g.FillEllipse(solid, 6, 14.5f, 4, 4);
                        g.FillEllipse(solid, 14, 6.5f, 4, 4);
                        using (var scan = new Pen(Blue, 1.2f))
                        {
                            g.DrawLine(scan, 8, 3, 4, 3); g.DrawLine(scan, 4, 3, 4, 7);
                            g.DrawLine(scan, 16, 21, 20, 21); g.DrawLine(scan, 20, 21, 20, 17);
                        }
                        break;
                    default:
                        // Tira de pelicula: 3 cuadros en fila (pasos en orden).
                        for (int i = 0; i < 3; i++)
                        {
                            g.FillRectangle(i == 1 ? solid : fill, 2 + i * 7, 7, 6, 10);
                            g.DrawRectangle(pen, 2 + i * 7, 7, 6, 10);
                        }
                        break;
                }
            }
            return bmp;
        }

        // Buho provisional (el logo final ira en Resources/Icons/Logo.png).
        private static Bitmap DrawOwl()
        {
            Bitmap bmp = Canvas(out Graphics g);
            using (g)
            using (var body = new SolidBrush(Color.FromArgb(160, Blue)))
            using (var dark = new SolidBrush(BlueDark))
            {
                g.FillPolygon(body, new[] { new PointF(5, 6), new PointF(8, 3), new PointF(10, 6), new PointF(14, 6), new PointF(16, 3), new PointF(19, 6), new PointF(20, 14), new PointF(12, 22), new PointF(4, 14) });
                g.FillEllipse(Brushes.White, 6, 7, 6, 6);
                g.FillEllipse(Brushes.White, 12, 7, 6, 6);
                g.FillEllipse(dark, 8, 9, 3, 3);
                g.FillEllipse(dark, 13, 9, 3, 3);
                g.FillPolygon(dark, new[] { new PointF(11, 13), new PointF(13, 13), new PointF(12, 15) });
            }
            return bmp;
        }
    }
}
