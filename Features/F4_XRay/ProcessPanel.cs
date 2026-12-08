using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GHDummies.XRay
{
    // Ventanita flotante del widget "Process".
    //  - Siempre encima de la ventana de Grasshopper (no de otros programas) y sin robar el teclado.
    //  - Se mueve arrastrandola (por cualquier parte que no sea un boton), tambien encima de las herramientas.
    //  - Cambia de tamano arrastrando los bordes; el diseno se adapta (textos, detalle de la miniatura...).
    //  - Boton "–": queda un circulito (que tambien se puede arrastrar); clic para volver a abrir.
    //  - Si mueves la ventana de Grasshopper, la ventanita se mueve con ella.
    public class ProcessPanel : Form
    {
        // Tamano base del diseno (todo se escala a partir de aqui).
        private const int BaseW = 240, BaseH = 178;
        private const int CollapsedSize = 34;
        private const int Grip = 7; // grosor del borde para cambiar de tamano
        private static readonly Size MinExpanded = new Size(170, 130); // mas chico ya no cabe el diseno

        private static readonly Color Ink = Color.FromArgb(32, 36, 46);
        private static readonly Color Line = Color.FromArgb(218, 224, 236);
        private static readonly Color Hot = Color.FromArgb(235, 241, 255);

        private readonly Form _owner;
        private Point _ownerLoc;
        private readonly Timer _refresh;

        private bool _expanded = true;
        private Size _expandedSize = new Size(BaseW, BaseH);
        private string _hover = "";

        // Arrastre manual (solo en el circulito contraido: distinguir clic de arrastre).
        private bool _pressed, _dragging;
        private Point _pressScreen, _pressLoc;

        // corner = esquina inferior derecha deseada (pantalla).
        public ProcessPanel(Form owner, Point corner)
        {
            _owner = owner;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = false;
            MinimizeBox = false;
            DoubleBuffered = true;
            BackColor = Color.White;
            MinimumSize = MinExpanded;
            MaximumSize = new Size(900, 700);
            Bounds = new Rectangle(corner.X - BaseW, corner.Y - BaseH, BaseW, BaseH);
            UpdateShape();

            _ownerLoc = owner.Location;
            owner.LocationChanged += OnOwnerMoved;
            owner.VisibleChanged += (s, e) => { if (!IsDisposed) Visible = owner.Visible; };
            owner.FormClosed += (s, e) => Close();

            // Refrescar una vez por segundo (los datos cambian cuando el script recalcula).
            _refresh = new Timer { Interval = 1000 };
            _refresh.Tick += (s, e) => { if (Visible) Invalidate(); };
            _refresh.Start();

            Show(owner);
        }

        // No robar el foco: Grasshopper sigue recibiendo el teclado.
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080, CS_DROPSHADOW = 0x00020000;
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        private void OnOwnerMoved(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            Point now = _owner.Location;
            // Al minimizar Windows manda la ventana a -32000: no seguir eso.
            if (now.X > -10000 && _ownerLoc.X > -10000)
                Location = new Point(Location.X + now.X - _ownerLoc.X, Location.Y + now.Y - _ownerLoc.Y);
            _ownerLoc = now;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _refresh?.Dispose(); _owner.LocationChanged -= OnOwnerMoved; }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------
        // Mover y cambiar de tamano (Windows lo hace por nosotros con WM_NCHITTEST)
        // ------------------------------------------------------------------

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            const int HTCLIENT = 1, HTCAPTION = 2, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13,
                      HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }

            if (m.Msg == WM_NCHITTEST && _expanded)
            {
                long lp = m.LParam.ToInt64();
                var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                bool l = p.X < Grip, r = p.X >= Width - Grip, t = p.Y < Grip, b = p.Y >= Height - Grip;
                int hit = HTCLIENT;
                if (t && l) hit = HTTOPLEFT; else if (t && r) hit = HTTOPRIGHT;
                else if (b && l) hit = HTBOTTOMLEFT; else if (b && r) hit = HTBOTTOMRIGHT;
                else if (l) hit = HTLEFT; else if (r) hit = HTRIGHT;
                else if (t) hit = HTTOP; else if (b) hit = HTBOTTOM;
                else if (PartAt(p) == "") hit = HTCAPTION; // cualquier parte que no sea boton = arrastrar
                m.Result = (IntPtr)hit;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_expanded && Width > CollapsedSize + 10) _expandedSize = Size;
            UpdateShape();
            Invalidate();
        }

        private void UpdateShape()
        {
            using (var path = _expanded ? WireInspector.RoundedRect(new RectangleF(0, 0, Width, Height), 10) : Circle())
                Region = new Region(path);
        }

        private GraphicsPath Circle()
        {
            var p = new GraphicsPath();
            p.AddEllipse(0, 0, Width, Height);
            return p;
        }

        // Contraer / expandir manteniendo fija la esquina inferior derecha.
        private void SetExpanded(bool expanded)
        {
            Point corner = new Point(Right, Bottom);
            _expanded = expanded;
            MinimumSize = expanded ? MinExpanded : new Size(CollapsedSize, CollapsedSize);
            Size s = expanded ? _expandedSize : new Size(CollapsedSize, CollapsedSize);
            Bounds = new Rectangle(corner.X - s.Width, corner.Y - s.Height, s.Width, s.Height);
            UpdateShape();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Diseno (escala segun el tamano)
        // ------------------------------------------------------------------

        private float S => Math.Max(0.8f, Math.Min(2.2f, Math.Min(Width / (float)BaseW, Height / (float)BaseH)));

        private RectangleF CollapseBtn { get { float s = S; return new RectangleF(Width - 26 * s, 8 * s, 18 * s, 18 * s); } }
        private RectangleF NextBtn { get { float s = S; return new RectangleF(Width - 32 * s, Height - 27 * s, 22 * s, 20 * s); } }
        private RectangleF PrevBtn { get { float s = S; return new RectangleF(Width - 56 * s, Height - 27 * s, 22 * s, 20 * s); } }
        private RectangleF ViewRect { get { float s = S; return new RectangleF(10 * s, 40 * s, Width - 20 * s, Height - 72 * s); } }

        private string PartAt(Point p)
        {
            if (!_expanded) return "open";
            if (CollapseBtn.Contains(p)) return "collapse";
            if (PrevBtn.Contains(p)) return "prev";
            if (NextBtn.Contains(p)) return "next";
            return "";
        }

        // ------------------------------------------------------------------
        // Mouse (botones)
        // ------------------------------------------------------------------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_expanded && _pressed)
            {
                Point now = Cursor.Position;
                if (!_dragging && (Math.Abs(now.X - _pressScreen.X) > 3 || Math.Abs(now.Y - _pressScreen.Y) > 3)) _dragging = true;
                if (_dragging) Location = new Point(_pressLoc.X + now.X - _pressScreen.X, _pressLoc.Y + now.Y - _pressScreen.Y);
                return;
            }
            string part = PartAt(e.Location);
            if (part != _hover) { _hover = part; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != "") { _hover = ""; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (!_expanded)
            {
                _pressed = true; _dragging = false;
                _pressScreen = Cursor.Position; _pressLoc = Location;
                Capture = true;
                return;
            }

            switch (PartAt(e.Location))
            {
                case "collapse": _hover = ""; SetExpanded(false); break;
                case "prev": ProcessWidget.Step(-1); break;
                case "next": ProcessWidget.Step(+1); break;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_expanded && _pressed)
            {
                _pressed = false;
                Capture = false;
                if (!_dragging) SetExpanded(true); // fue un clic, no un arrastre
                _dragging = false;
            }
        }

        // ------------------------------------------------------------------
        // Dibujo
        // ------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (_expanded) PaintCard(g); else PaintCollapsed(g);
        }

        private void PaintCollapsed(Graphics g)
        {
            bool hot = _hover == "open";
            g.Clear(hot ? Hot : Color.White);
            using (var border = new Pen(hot ? ProcessWidget.Blue : Line, 1.5f))
                g.DrawEllipse(border, 0.75f, 0.75f, Width - 2.5f, Height - 2.5f);
            DrawGlyph(g, new RectangleF(8, 8, Width - 16, Height - 16), ProcessWidget.Blue);
        }

        private void PaintCard(Graphics g)
        {
            float s = S;
            ProcessDisplay d = ProcessWidget.GetDisplay();
            g.Clear(Color.White);

            using (GraphicsPath card = WireInspector.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10))
            using (var border = new Pen(Line, 1f))
                g.DrawPath(border, card);

            var noWrap = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

            // Cabecera: "PROCESS" + titulo
            using (var small = new Font("Segoe UI Semibold", 8.5f * s, GraphicsUnit.Pixel))
            using (var title = new Font("Segoe UI Semibold", 12.5f * s, GraphicsUnit.Pixel))
            using (var muted = new SolidBrush(ProcessWidget.Muted))
            using (var ink = new SolidBrush(Ink))
            {
                g.DrawString("PROCESS", small, muted, 11 * s, 7 * s);
                g.DrawString(d.Title, title, ink, new RectangleF(11 * s, 18 * s, Width - 44 * s, 18 * s), noWrap);
            }

            // Boton contraer "–"
            RectangleF cb = CollapseBtn;
            bool cHot = _hover == "collapse";
            if (cHot) using (var hb = new SolidBrush(Hot)) g.FillEllipse(hb, cb);
            using (var pen = new Pen(cHot ? ProcessWidget.Blue : ProcessWidget.Muted, 1.5f * s))
                g.DrawLine(pen, cb.X + 5 * s, cb.Y + cb.Height / 2, cb.Right - 5 * s, cb.Y + cb.Height / 2);

            // Vista desde arriba (fondo y cuadricula del estilo de los clips, CLAUDE.md 6.1)
            RectangleF v = ViewRect;
            if (v.Width > 20 && v.Height > 20)
            {
                using (GraphicsPath vp = WireInspector.RoundedRect(v, 6 * s))
                {
                    using (var vb = new SolidBrush(Color.FromArgb(246, 248, 252))) g.FillPath(vb, vp);
                    var oldClip = g.Clip;
                    g.SetClip(vp);
                    float cell = 12 * s;
                    using (var grid = new Pen(Color.FromArgb(226, 231, 241), 1f))
                    {
                        for (float x = v.X + cell; x < v.Right; x += cell) g.DrawLine(grid, x, v.Y, x, v.Bottom);
                        for (float y = v.Y + cell; y < v.Bottom; y += cell) g.DrawLine(grid, v.X, y, v.Right, y);
                    }
                    DrawThumbInView(g, d, v, s);
                    g.Clip = oldClip;
                }

                // Textos de lo que se ve, abajo a la izquierda de la vista (con mas alto, tambien la estructura)
                string caption = d.Caption;
                if (!string.IsNullOrEmpty(d.Caption2) && v.Height > 150) caption += "\n" + d.Caption2;
                if (!string.IsNullOrEmpty(caption))
                    using (var f = new Font("Segoe UI", 10f * s, GraphicsUnit.Pixel))
                    using (var bc = new SolidBrush(Color.FromArgb(225, 255, 255, 255)))
                    using (var tc = new SolidBrush(Color.FromArgb(85, 92, 108)))
                    {
                        SizeF ts = g.MeasureString(caption, f);
                        float w = Math.Min(ts.Width, v.Width - 12 * s);
                        var cr = new RectangleF(v.X + 5 * s, v.Bottom - ts.Height - 5 * s, w + 6 * s, ts.Height);
                        using (GraphicsPath tag = WireInspector.RoundedRect(cr, 3 * s)) g.FillPath(bc, tag);
                        g.DrawString(caption, f, tc, new RectangleF(cr.X + 3 * s, cr.Y, w, ts.Height),
                                     new StringFormat { Trimming = StringTrimming.EllipsisCharacter });
                    }
            }

            // Pie: (si es ancha) "next: ..." · "3/16" · flechas ‹ ›
            var order = ProcessWidget.Order();
            int count = order.Count, step = ProcessWidget.StepIndex;
            string stepText = count == 0 ? "–" : (step >= 0 ? (step + 1) + "/" + count : "–/" + count);
            RectangleF pb = PrevBtn, nb = NextBtn;
            using (var f = new Font("Segoe UI", 10.5f * s, GraphicsUnit.Pixel))
            using (var tc = new SolidBrush(ProcessWidget.Muted))
            {
                SizeF ts = g.MeasureString(stepText, f);
                float stepX = pb.X - ts.Width - 4 * s;
                g.DrawString(stepText, f, tc, stepX, pb.Y + (pb.Height - ts.Height) / 2);

                if (Width >= 300 * Math.Min(s, 1.3f) && count > 0 && step < count - 1)
                {
                    string next = "next: " + order[Math.Max(0, step + 1)].Name;
                    var nr = new RectangleF(11 * s, pb.Y + (pb.Height - ts.Height) / 2, stepX - 18 * s, ts.Height);
                    if (nr.Width > 40) g.DrawString(next, f, tc, nr, noWrap);
                }
            }
            DrawArrow(g, pb, true, _hover == "prev", count > 0 && step != 0, s);
            DrawArrow(g, nb, false, _hover == "next", count > 0 && step != count - 1, s);
        }

        private static void DrawThumbInView(Graphics g, ProcessDisplay d, RectangleF v, float s)
        {
            float side = Math.Min(v.Width, v.Height) - 22 * s;
            // El panel muestra TODO lo que hay en el modelo (sin resumir).
            Thumb t = d.ThumbFor(WireThumbnail.FullLevel);

            if (!string.IsNullOrEmpty(t.Text))
            {
                using (var f = new Font("Segoe UI Semibold", 20f * s, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(d.Color))
                {
                    SizeF ts = g.MeasureString(t.Text, f);
                    g.DrawString(t.Text, f, b, v.X + (v.Width - ts.Width) / 2, v.Y + (v.Height - ts.Height) / 2 - 6 * s);
                }
                return;
            }
            if (t.IsEmpty || side <= 4) return;

            // La miniatura esta en un cuadrado 0..1: la centramos (las barras usan todo el ancho).
            RectangleF area = t.Bars
                ? new RectangleF(v.X + 16 * s, v.Y + 10 * s, v.Width - 32 * s, v.Height - 32 * s)
                : new RectangleF(v.X + (v.Width - side) / 2, v.Y + 8 * s, side, side);
            // Grosor: crece muy poco con el tamano (mas grande = mas resolucion, no lineas mas gordas).
            float u = Math.Max(0.9f, Math.Min(1.6f, side / 180f));
            WireThumbnail.Draw(g, t, area, d.Color, u, 1.6f);
        }

        private static void DrawArrow(Graphics g, RectangleF b, bool left, bool hot, bool enabled, float s)
        {
            if (hot && enabled) using (var hb = new SolidBrush(Hot)) g.FillEllipse(hb, b.X + 1, b.Y, b.Height, b.Height);
            Color c = !enabled ? Color.FromArgb(205, 210, 222) : hot ? ProcessWidget.Blue : Color.FromArgb(80, 88, 104);
            float cx = b.X + 1 + b.Height / 2f, cy = b.Y + b.Height / 2f, a = 3.6f * s;
            using (var pen = new Pen(c, 1.7f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (left) g.DrawLines(pen, new[] { new PointF(cx + a * 0.5f, cy - a), new PointF(cx - a * 0.5f, cy), new PointF(cx + a * 0.5f, cy + a) });
                else g.DrawLines(pen, new[] { new PointF(cx - a * 0.5f, cy - a), new PointF(cx + a * 0.5f, cy), new PointF(cx - a * 0.5f, cy + a) });
            }
        }

        // Icono: tres nodos conectados (un mini script).
        private static void DrawGlyph(Graphics g, RectangleF r, Color c)
        {
            var a = new PointF(r.X + r.Width * 0.12f, r.Y + r.Height * 0.70f);
            var b = new PointF(r.X + r.Width * 0.50f, r.Y + r.Height * 0.30f);
            var d = new PointF(r.X + r.Width * 0.88f, r.Y + r.Height * 0.62f);
            using (var pen = new Pen(Color.FromArgb(160, c), 1.3f)) g.DrawLines(pen, new[] { a, b, d });
            using (var br = new SolidBrush(c))
                foreach (var p in new[] { a, b, d })
                    g.FillEllipse(br, p.X - 2.6f, p.Y - 2.6f, 5.2f, 5.2f);
        }
    }
}
