using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using GHDummies.Hover;
using GHDummies.Preview;

namespace GHDummies.Suggest
{
    // Una sugerencia dibujada en el canvas ("fantasma").
    public class Ghost
    {
        public SuggestionEntry Entry;
        public RectangleF Rect;   // coordenadas del canvas
        public PointF WireEnd;    // donde termina el cable punteado
    }

    // Fase 3: sugerencias semitransparentes estilo "Node Autocomplete" de Dynamo.
    //  - Cursor sobre un input/output con sugerencias -> se dibujan 2-3 fantasmas con cable punteado.
    //  - Cursor sobre un fantasma -> se resalta y la ventanita muestra su clip.
    //  - Clic en un fantasma -> se crea el componente real y se conecta (GhostPlacer).
    //  - Si el cursor se aleja de la zona (input/output + fantasmas), desaparecen.
    public static class SuggestionController
    {
        public static int DelayMs = 300;   // espera antes de mostrar los fantasmas

        // Medidas de los fantasmas (en unidades del canvas, escalan con el zoom).
        private const float GhostW = 120f;
        private const float GhostH = 30f;
        private const float GhostGap = 8f;       // espacio vertical entre fantasmas
        private const float DistFromGrip = 60f;  // distancia horizontal desde el grip
        private const float KeepMargin = 14f;    // margen extra de la zona donde siguen visibles

        private static GH_Canvas _canvas;
        private static Timer _delay;

        // Lo que estamos mostrando ahora.
        private static readonly List<Ghost> _ghosts = new List<Ghost>();
        private static IGH_DocumentObject _owner;  // objeto del canvas (ej. el param Point)
        private static IGH_Param _port;            // input u output concreto
        private static bool _isOutput;
        private static PointF _grip;               // circulito de donde salen los cables
        private static int _hover = -1;            // indice del fantasma bajo el cursor (-1 = ninguno)

        // Esperando el delay para este puerto.
        private static HoverInfo _pending;

        public static bool Active => _ghosts.Count > 0;

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;

            _delay = new Timer { Interval = DelayMs };
            _delay.Tick += OnDelayElapsed;

            HoverTracker.HoverChanged += OnHoverChanged;
            canvas.MouseMove += OnMouseMove;
            canvas.MouseDown += OnMouseDown;
            canvas.MouseLeave += (s, e) => Hide();
            canvas.DocumentChanged += (s, e) => Hide();
            canvas.CanvasPostPaintObjects += OnPaint;

            // Boton "Smart Connect": al apagarlo se quitan las sugerencias.
            GHDSettings.Changed += (f, on) => { if (f == Feature.SmartConnect && !on) Hide(); };
        }

        // ¿El cursor esta ahora sobre un fantasma? (PreviewController lo usa para no taparlo).
        public static bool IsCursorOverGhost()
        {
            if (!Active || _canvas == null) return false;
            PointF pt = _canvas.Viewport.UnprojectPoint(_canvas.PointToClient(Cursor.Position));
            return GhostAt(pt) >= 0;
        }

        // ------------------------------------------------------------------
        // Eventos
        // ------------------------------------------------------------------

        private static void OnHoverChanged(HoverInfo info)
        {
            if (!GHDSettings.IsOn(Feature.SmartConnect)) return; // boton apagado

            bool isPort = info.Kind == HoverKind.Input || info.Kind == HoverKind.Output;
            if (!isPort)
            {
                // Salimos del puerto: cancelar la espera. Si ya se veian fantasmas,
                // OnMouseMove decide si se quedan (el cursor va hacia ellos) o se esconden.
                _delay.Stop();
                _pending = null;
                return;
            }

            // Mismo puerto que ya esta mostrando fantasmas: no hacer nada.
            if (Active && info.Param == _port && (info.Kind == HoverKind.Output) == _isOutput)
                return;

            var list = SuggestionData.For(info.Owner.Name, PortOf(info), info.Kind == HoverKind.Output);
            if (list.Count == 0) { _delay.Stop(); _pending = null; return; }

            _pending = info;
            _delay.Stop();
            _delay.Start();
        }

        private static void OnDelayElapsed(object sender, EventArgs e)
        {
            _delay.Stop();
            HoverInfo info = _pending;
            _pending = null;
            if (info == null || !info.SameAs(HoverTracker.Current)) return;
            if (!GHDSettings.IsOn(Feature.SmartConnect)) return;
            if (Control.MouseButtons != MouseButtons.None) return; // esta arrastrando algo

            Show(info);
        }

        private static void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!Active) return;

            PointF pt = _canvas.Viewport.UnprojectPoint(e.Location);

            // 1) ¿Sobre que fantasma esta el cursor?
            int idx = GhostAt(pt);
            if (idx != _hover)
            {
                _hover = idx;
                if (idx >= 0)
                {
                    Ghost g = _ghosts[idx];
                    Clip clip = ClipLibrary.Find(g.Entry.Name);
                    PreviewController.ShowClip(clip, g.Entry.Name + "  ·  clic para agregar",
                                               PreviewController.ToScreen(g.Rect));
                }
                else
                {
                    PreviewController.HidePopup();
                }
                _canvas.Invalidate();
            }

            // 2) ¿Sigue dentro de la zona? Si no, esconder.
            if (!KeepZone().Contains(pt))
            {
                HoverInfo cur = HoverTracker.Current;
                bool stillOnPort = cur.Param == _port && (cur.Kind == HoverKind.Output) == _isOutput;
                if (!stillOnPort) Hide();
            }
        }

        private static void OnMouseDown(object sender, MouseEventArgs e)
        {
            if (!Active) return;

            PointF pt = _canvas.Viewport.UnprojectPoint(e.Location);
            int idx = GhostAt(pt);

            if (e.Button == MouseButtons.Left && idx >= 0)
            {
                Ghost g = _ghosts[idx];
                IGH_Param port = _port;
                bool isOutput = _isOutput;
                PointF center = new PointF(g.Rect.X + g.Rect.Width / 2, g.Rect.Y + g.Rect.Height / 2);

                Hide();
                PreviewController.HidePopup();

                // Grasshopper tambien recibe este clic (para seleccionar o arrastrar).
                // Lo dejamos terminar y despues cancelamos lo que haya empezado,
                // y entonces creamos el componente.
                _canvas.BeginInvoke((Action)(() =>
                {
                    _canvas.ActiveInteraction = null;
                    GhostPlacer.Place(_canvas, g.Entry, port, isOutput, center);
                }));
                return;
            }

            // Clic en cualquier otro lado: quitar las sugerencias.
            Hide();
        }

        // ------------------------------------------------------------------
        // Mostrar / esconder
        // ------------------------------------------------------------------

        // El input/output concreto, para las claves por salida ("Hexagonal:P").
        // Un param suelto (Point, Curve...) no tiene salidas con nombre: se usa su clave general.
        private static IGH_Param PortOf(HoverInfo info) => info.IsFloatingParam ? null : info.Param;

        private static void Show(HoverInfo info)
        {
            bool isOutput = info.Kind == HoverKind.Output;
            var list = SuggestionData.For(info.Owner.Name, PortOf(info), isOutput);
            if (list.Count == 0) return;

            _ghosts.Clear();
            _owner = info.Owner;
            _port = info.Param;
            _isOutput = isOutput;
            _hover = -1;
            _grip = GripOf(info);

            // Fantasmas en columna, centrados verticalmente en el grip,
            // a la derecha (output) o a la izquierda (input).
            float total = list.Count * GhostH + (list.Count - 1) * GhostGap;
            float y = _grip.Y - total / 2;
            float x = isOutput ? _grip.X + DistFromGrip : _grip.X - DistFromGrip - GhostW;

            foreach (SuggestionEntry entry in list)
            {
                var rect = new RectangleF(x, y, GhostW, GhostH);
                var end = isOutput
                    ? new PointF(rect.Left, rect.Top + GhostH / 2)
                    : new PointF(rect.Right, rect.Top + GhostH / 2);
                _ghosts.Add(new Ghost { Entry = entry, Rect = rect, WireEnd = end });
                y += GhostH + GhostGap;
            }

            _canvas.Invalidate();
        }

        public static void Hide()
        {
            _delay?.Stop();
            _pending = null;
            if (!Active) return;

            if (_hover >= 0) PreviewController.HidePopup();
            _ghosts.Clear();
            _hover = -1;
            _owner = null;
            _port = null;
            _canvas?.Invalidate();
        }

        // ------------------------------------------------------------------
        // Geometria
        // ------------------------------------------------------------------

        // El circulito del input/output.
        private static PointF GripOf(HoverInfo info)
        {
            bool output = info.Kind == HoverKind.Output;
            IGH_Attributes att = info.IsFloatingParam ? info.Owner.Attributes : info.Param.Attributes;
            return output ? att.OutputGrip : att.InputGrip;
        }

        private static int GhostAt(PointF pt)
        {
            for (int i = 0; i < _ghosts.Count; i++)
                if (_ghosts[i].Rect.Contains(pt)) return i;
            return -1;
        }

        // Zona donde los fantasmas siguen visibles: desde el grip hasta los fantasmas.
        private static RectangleF KeepZone()
        {
            var zone = new RectangleF(_grip.X - 10, _grip.Y - 10, 20, 20);
            foreach (Ghost g in _ghosts)
                zone = RectangleF.Union(zone, g.Rect);
            zone.Inflate(KeepMargin, KeepMargin);
            return zone;
        }

        // ------------------------------------------------------------------
        // Dibujo (coordenadas del canvas: se mueve y escala con el zoom)
        // ------------------------------------------------------------------

        private static void OnPaint(GH_Canvas canvas)
        {
            if (!Active) return;

            // Si borraron el objeto mientras se veian los fantasmas, no dibujar.
            if (_owner == null || _owner.OnPingDocument() != canvas.Document) return;

            Graphics g = canvas.Graphics;
            SmoothingMode savedSmoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color blue = Color.FromArgb(40, 110, 220);

            for (int i = 0; i < _ghosts.Count; i++)
            {
                Ghost ghost = _ghosts[i];
                bool hot = i == _hover;
                int alpha = hot ? 235 : 120;

                // 1) Cable punteado (curva suave, como los cables de Grasshopper).
                using (var wire = new Pen(Color.FromArgb(hot ? 230 : 140, hot ? blue : Color.Gray), hot ? 2.5f : 1.8f))
                {
                    wire.DashStyle = DashStyle.Dash;
                    float dx = Math.Abs(ghost.WireEnd.X - _grip.X) * 0.5f;
                    float dir = _isOutput ? 1 : -1;
                    g.DrawBezier(wire, _grip,
                        new PointF(_grip.X + dir * dx, _grip.Y),
                        new PointF(ghost.WireEnd.X - dir * dx, ghost.WireEnd.Y),
                        ghost.WireEnd);
                }

                // 2) Caja semitransparente con borde punteado.
                using (GraphicsPath box = RoundedRect(ghost.Rect, 5f))
                {
                    using (var fill = new SolidBrush(Color.FromArgb(alpha, 250, 250, 252)))
                        g.FillPath(fill, box);
                    using (var border = new Pen(Color.FromArgb(hot ? 255 : 170, hot ? blue : Color.DimGray), hot ? 2f : 1.2f))
                    {
                        border.DashStyle = DashStyle.Dash;
                        g.DrawPath(border, box);
                    }
                }

                // 3) Icono del componente (semitransparente si no esta resaltado).
                float iconSize = 20f;
                float iconX = ghost.Rect.X + 6;
                float iconY = ghost.Rect.Y + (GhostH - iconSize) / 2;
                Bitmap icon = SafeIcon(ghost.Entry.Proxy);
                if (icon != null)
                    DrawImageAlpha(g, icon, new RectangleF(iconX, iconY, iconSize, iconSize), hot ? 1f : 0.55f);

                // 4) Nombre.
                using (var font = new Font("Segoe UI", 8.5f, hot ? FontStyle.Bold : FontStyle.Regular))
                using (var text = new SolidBrush(Color.FromArgb(hot ? 255 : 170, 30, 30, 35)))
                {
                    var fmt = new StringFormat
                    {
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    var textRect = new RectangleF(iconX + iconSize + 5, ghost.Rect.Y,
                                                  ghost.Rect.Right - (iconX + iconSize + 5) - 4, GhostH);
                    g.DrawString(ghost.Entry.Name, font, text, textRect, fmt);
                }
            }

            g.SmoothingMode = savedSmoothing;
        }

        private static Bitmap SafeIcon(IGH_ObjectProxy proxy)
        {
            try { return proxy?.Icon; } catch { return null; }
        }

        private static void DrawImageAlpha(Graphics g, Image img, RectangleF dest, float alpha)
        {
            var matrix = new ColorMatrix { Matrix33 = alpha };
            using (var attrs = new ImageAttributes())
            {
                attrs.SetColorMatrix(matrix);
                var pts = new[]
                {
                    new PointF(dest.Left, dest.Top),
                    new PointF(dest.Right, dest.Top),
                    new PointF(dest.Left, dest.Bottom)
                };
                g.DrawImage(img, pts, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, attrs);
            }
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
