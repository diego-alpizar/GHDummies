using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;

namespace GHDummies.Preview
{
    // Un clip = una lista de imagenes (frames) que se reproducen en loop.
    public class Clip
    {
        public string Key;          // clave con la que se encontro (ej. "Loft")
        public Bitmap[] Frames;     // los cuadros, ya cargados en memoria
        public bool IsPlaceholder;  // true = clip de prueba generado por codigo
    }

    // Busca los clips en la carpeta "clips" que esta junto al .gha.
    // Cada clip es una carpeta con frame_000.png, frame_001.png, ...
    public static class ClipLibrary
    {
        public const int Width = 240;
        public const int Height = 160;

        // Mientras no tengamos todos los clips: mostrar un clip de prueba si falta uno.
        // Ponerlo en false para la version final (asi no sale nada si no hay clip).
        public static bool ShowPlaceholderWhenMissing = true;

        // Clips ya cargados (para no leer los PNG del disco cada vez).
        // Ignora mayusculas/minusculas: "PolyLine" y "Polyline" son lo mismo.
        private static readonly Dictionary<string, Clip> _cache =
            new Dictionary<string, Clip>(StringComparer.OrdinalIgnoreCase);

        // Carpeta "clips" junto a GHDummies.gha (bin\Debug\net8.0-windows\clips).
        public static string ClipsFolder
        {
            get
            {
                string ghaFolder = Path.GetDirectoryName(typeof(ClipLibrary).Assembly.Location);
                return Path.Combine(ghaFolder, "clips");
            }
        }

        // Devuelve el clip para una clave, o null si no hay (y los placeholders estan apagados).
        public static Clip Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (_cache.TryGetValue(key, out Clip cached)) return cached;

            Clip clip = null;

            // Probar de lo mas especifico a lo mas general:
            //   "Loft:in:C" -> "Loft:in" -> "Loft"
            foreach (string candidate in Candidates(key))
            {
                clip = LoadFromFolder(candidate);
                if (clip != null) break;
            }

            if (clip == null && ShowPlaceholderWhenMissing)
                clip = MakePlaceholder(key);

            _cache[key] = clip;
            return clip;
        }

        private static IEnumerable<string> Candidates(string key)
        {
            string[] parts = key.Split(':');
            for (int n = parts.Length; n >= 1; n--)
                yield return string.Join(":", parts.Take(n));
        }

        // Windows no permite ":" en nombres de carpeta, asi que "Loft:in:C" -> carpeta "Loft.in.C".
        public static string FolderNameFor(string key)
        {
            return key.Replace(':', '.');
        }

        private static Clip LoadFromFolder(string key)
        {
            string folder = Path.Combine(ClipsFolder, FolderNameFor(key));
            if (!Directory.Exists(folder)) return null;

            // Los nombres frame_000, frame_001... ordenan bien alfabeticamente.
            string[] files = Directory.GetFiles(folder, "frame_*.png");
            if (files.Length == 0) return null;
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            var frames = new List<Bitmap>();
            foreach (string file in files)
            {
                try
                {
                    // Copiamos la imagen a memoria para no dejar el archivo bloqueado.
                    using (var stream = File.OpenRead(file))
                    using (var img = Image.FromStream(stream))
                    {
                        frames.Add(new Bitmap(img));
                    }
                }
                catch
                {
                    // Si un PNG esta roto, lo saltamos.
                }
            }

            if (frames.Count == 0) return null;
            return new Clip { Key = key, Frames = frames.ToArray(), IsPlaceholder = false };
        }

        // Clip de prueba: una bolita que gira y el texto "sin clip todavia".
        private static Clip MakePlaceholder(string key)
        {
            const int frameCount = 24;
            var frames = new Bitmap[frameCount];

            using (var titleFont = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (var keyFont = new Font("Consolas", 9f))
            using (var ballBrush = new SolidBrush(Color.FromArgb(40, 110, 220)))
            using (var trackPen = new Pen(Color.FromArgb(200, 200, 205), 2f))
            using (var textBrush = new SolidBrush(Color.FromArgb(90, 90, 90)))
            {
                for (int i = 0; i < frameCount; i++)
                {
                    var bmp = new Bitmap(Width, Height);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.Clear(Color.FromArgb(242, 242, 245));

                        // Circulo guia y bolita girando.
                        float cx = Width / 2f, cy = 62f, r = 26f;
                        g.DrawEllipse(trackPen, cx - r, cy - r, r * 2, r * 2);
                        double angle = 2 * Math.PI * i / frameCount;
                        float bx = cx + r * (float)Math.Cos(angle);
                        float by = cy + r * (float)Math.Sin(angle);
                        g.FillEllipse(ballBrush, bx - 7, by - 7, 14, 14);

                        // Textos centrados.
                        var center = new StringFormat { Alignment = StringAlignment.Center };
                        g.DrawString("Sin clip todavia", titleFont, textBrush, Width / 2f, 104, center);
                        g.DrawString(key, keyFont, textBrush, Width / 2f, 126, center);
                    }
                    frames[i] = bmp;
                }
            }

            return new Clip { Key = key, Frames = frames, IsPlaceholder = true };
        }
    }
}
