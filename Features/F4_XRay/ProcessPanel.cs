using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GHDummies.XRay
{
    // Ventanita flotante del widget "Process".
    //  - Siempre encima de la ventana de Grasshopper (no de otros programas) y sin robar el teclado.
    //  - Se mueve arrastrandola (por cualquier parte que no sea un boton), tambien encima de las herramientas.
    //  - Cambia de tamano arrastrando los bordes; crece el dibujo, los textos siempre miden lo mismo.
    //  - Boton "–": queda un circulito (que tambien se puede arrastrar); clic para volver a abrir.
    //  - Si mueves o cambias de tamano la ventana de Grasshopper, la ventanita la sigue
    //    y nunca se sale de ella.
    public class ProcessPanel : Form
    {
        // Tamano inicial.
        private const int BaseW = 240, BaseH = 178;
        private const int CollapsedSize = 34;
        private const int Grip = 7; // grosor del borde para cambiar de tamano
        private static readonly Size MinExpanded = new Size(180, 130); // mas chico ya no cabe el diseno

        private static readonly Color Ink = Color.FromArgb(32, 36, 46);
        private static readonly Color Line = Color.FromArgb(218, 224, 236);
        private static readonly Color Hot = Color.FromArgb(235, 241, 255);

        private readonly Form _owner;
        private Rectangle _ownerBounds;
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

            _ownerBounds = owner.Bounds;
            owner.LocationChanged += OnOwnerChanged;
            owner.SizeChanged += OnOwnerChanged;
            owner.VisibleChanged += (s, e) => ShowIfOn();
            GHDSettings.Changed += OnSwitch; // boton "Wire X-Ray"
            owner.FormClosed += (s, e) => Close();

            // Refrescar una vez por segundo (los datos cambian cuando el script recalcula).
            _refresh = new Timer { Interval = 1000 };
            _refresh.Tick += (s, e) => { if (Visible) Invalidate(); };
            _refresh.Start();

            Show(owner);
            KeepInside();
            ShowIfOn();
        }

        // Process es parte de Wire X-Ray: se ve solo si su boton esta prendido.
        private void OnSwitch(Feature f, bool on)
        {
            if (f == Feature.WireXRay) ShowIfOn();
        }

        private void ShowIfOn()
        {
            if (IsDisposed) return;
            bool show = _owner.Visible && GHDSettings.IsOn(Feature.WireXRay);
            if (Visible != show) Visible = show;
            if (show) KeepInside();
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

        // La ventana de Grasshopper se movio o cambio de tamano: seguirla.
        // Mantenemos la distancia al lado mas cercano (izquierdo o derecho, arriba o abajo).
        private void OnOwnerChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            // Al minimizar, Windows manda la ventana a -32000: no seguir eso.
            if (_owner.WindowState == FormWindowState.Minimized || _owner.Left < -10000) return;

            Rectangle was = _ownerBounds, now = _owner.Bounds;
            if (was == now) return;
            _ownerBounds = now;

            int left = Left - was.Left, right = was.Right - Right;
            int top = Top - was.Top, bottom = was.Bottom - Bottom;
            int x = right < left ? now.Right - right - Width : now.Left + left;
            int y = bottom < top ? now.Bottom - bottom - Height : now.Top + top;
            Location = new Point(x, y);
            KeepInside();
        }

        // La zona permitida: el interior de la ventana de Grasshopper, en pixeles de pantalla.
        private Rectangle Area => _owner.RectangleToScreen(_owner.ClientRectangle);

        // Mueve un rectangulo lo minimo necesario para que quede dentro de la zona.
        private static Rectangle Clamp(Rectangle r, Rectangle area)
        {
            r.X = Math.Max(area.Left, Math.Min(r.X, area.Right - r.Width));
            r.Y = Math.Max(area.Top, Math.Min(r.Y, area.Bottom - r.Height));
            return r;
        }

        // Nunca fuera de Grasshopper: mover y, si no cabe, hacer mas chica la ventanita.
        private void KeepInside()
        {
            if (IsDisposed || _owner.WindowState == FormWindowState.Minimized) return;
            Rectangle area = Area, r = Bounds;
            if (area.Width < CollapsedSize || area.Height < CollapsedSize) return;
            r.Width = Math.Max(MinimumSize.Width, Math.Min(r.Width, area.Width));
            r.Height = Math.Max(MinimumSize.Height, Math.Min(r.Height, area.Height));
            r = Clamp(r, area);
            if (r != Bounds) Bounds = r;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _refresh?.Dispose(); GHDSettings.Changed -= OnSwitch; _owner.LocationChanged -= OnOwnerChanged; _owner.SizeChanged -= OnOwnerChanged; }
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

            // Mientras la arrastran: no dejarla salir de la ventana de Grasshopper.
            const int WM_MOVING = 0x216, WM_EXITSIZEMOVE = 0x232;
            if (m.Msg == WM_MOVING)
            {
                var w = Marshal.PtrToStructure<RECT>(m.LParam);
                Rectangle r = Clamp(Rectangle.FromLTRB(w.Left, w.Top, w.Right, w.Bottom), Area);
                w.Left = r.Left; w.Top = r.Top; w.Right = r.Right; w.Bottom = r.Bottom;
                Marshal.StructureToPtr(w, m.LParam, false);
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WM_EXITSIZEMOVE) KeepInside(); // al terminar de mover o cambiar de tamano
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
            // Leer el tamano ANTES de cambiar MinimumSize: eso ya agranda la ventana
            // y OnResize guardaria el tamano minimo en vez del que tenia el usuario.
            Size open = _expandedSize;
            _expanded = expanded;
            MinimumSize = expanded ? MinExpanded : new Size(CollapsedSize, CollapsedSize);
            Size s = expanded ? open : new Size(CollapsedSize, CollapsedSize);
            Bounds = new Rectangle(corner.X - s.Width, corner.Y - s.Height, s.Width, s.Height);
            KeepInside();
            UpdateShape();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Diseno: textos y botones miden siempre lo mismo; solo crece la vista.
        // ------------------------------------------------------------------

        private const float S = 1f;

        // Primera fila: PROCESS · 3/16 · ‹ › · (next: ...) · –
        private static readonly RectangleF StepText = new RectangleF(60, 6, 48, 18);
        private static readonly RectangleF PrevBtn = new RectangleF(108, 6, 20, 18);
        private static readonly RectangleF NextBtn = new RectangleF(129, 6, 20, 18);
        private RectangleF CollapseBtn => new RectangleF(Width - 26, 6, 18, 18);
        private RectangleF ViewRect => new RectangleF(10, 46, Width - 20, Height - 56);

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
                if (_dragging) KeepInside();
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
                g.DrawString("PROCESS", small, muted, 11, 9);
                g.DrawString(d.Title, title, ink, new RectangleF(10, 24, Width - 20, 19), noWrap);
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

            // Primera fila: "3/16" · flechas ‹ › · (si cabe) "next: ..."
            var order = ProcessWidget.Order();
            int count = order.Count, step = ProcessWidget.StepIndex;
            string stepText = count == 0 ? "–" : (step >= 0 ? (step + 1) + "/" + count : "–/" + count);
            RectangleF pb = PrevBtn, nb = NextBtn;
            using (var f = new Font("Segoe UI Semibold", 10.5f, GraphicsUnit.Pixel))
            using (var muted = new SolidBrush(ProcessWidget.Muted))
            {
                var right = new StringFormat(noWrap) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
                g.DrawString(stepText, f, Brushes.Black, StepText, right);

                var nr = new RectangleF(nb.Right + 8, nb.Y, CollapseBtn.X - nb.Right - 14, nb.Height);
                if (nr.Width > 70 && count > 0 && step < count - 1)
                {
                    var middle = new StringFormat(noWrap) { LineAlignment = StringAlignment.Center };
                    g.DrawString("next: " + order[Math.Max(0, step + 1)].Name, f, muted, nr, middle);
                }
            }
            DrawArrow(g, pb, true, _hover == "prev", count > 0 && step != 0, s);
            DrawArrow(g, nb, false, _hover == "next", count > 0 && step != count - 1, s);
        }

        private static void DrawThumbInView(Graphics g, ProcessDisplay d, RectangleF v, float s)
        {
            float side = Math.Min(v.Width - 22, v.Height - 36); // deja libre la franja del texto de abajo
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
            Color c = !enabled ? Color.FromArgb(205, 210, 222) : hot ? ProcessWidget.Blue : Color.Black;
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
