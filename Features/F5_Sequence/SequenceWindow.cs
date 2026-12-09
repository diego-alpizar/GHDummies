using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using GHDummies.Preview;
using GHDummies.XRay;

namespace GHDummies.Sequence
{
    // Un paso de la secuencia: un componente del script.
    public class SequenceItem
    {
        public string Name;
        public IGH_DocumentObject Obj;
    }

    // F5: ventana "Sequence", pegada al lado de la ventanita Process.
    //  - El boton "Sequence" de la barra de Grasshopper la prende y la apaga (GHDSettings).
    //  - Cerrada es una barra vertical; clic en la barra para abrir o cerrar.
    //  - Clic en un componente del canvas: muestra los clips desde el paso 1 hasta ese componente
    //    (si es el 5, se ven 5 clips). El orden es el mismo de Process (ProcessOrder).
    //    Solo cuentan los componentes unidos por cables al elegido; los sueltos no salen.
    //  - Los clips van en una sola fila. Si no caben: rueda del mouse o barra de desplazamiento.
    //  - Siempre mide lo mismo de alto que Process y crece en proporcion con ella. El borde de afuera
    //    cambia el ancho. Se mueve con Process y con Grasshopper.
    //  - Usa los clips de la demo ("Demo.Mirror"); si un componente no tiene, usa su clip generico.
    //  - Cursor sobre un clip: resalta su componente en el canvas. Clic: va a el.
    public class SequenceWindow : Form
    {
        private const int Bar = 22;                 // ancho de la barra vertical
        private const int Head = 30;                // alto de la cabecera
        private const int Pad = 8, Gap = 8;         // margenes y espacio entre clips
        private const int Caption = 20;             // alto del nombre bajo cada clip
        private const int ScrollH = 8;              // alto de la barra de desplazamiento
        private const int Grip = 7;                 // grosor del borde para cambiar el ancho
        private const int MinW = 120;               // ancho minimo de la parte abierta
        private const int Fps = 12;                 // igual que los clips

        private static readonly Color Blue = ProcessWidget.Blue;
        private static readonly Color Muted = ProcessWidget.Muted;
        private static readonly Color Ink = Color.FromArgb(32, 36, 46);
        private static readonly Color Border = Color.FromArgb(218, 224, 236);
        private static readonly Color Back = Color.FromArgb(246, 248, 252);
        private static readonly Color Hot = Color.FromArgb(235, 241, 255);

        private static GH_Canvas _canvas;
        private static SequenceWindow _window;

        private readonly Form _owner;          // la ventana de Grasshopper
        private readonly ProcessPanel _panel;  // la ventanita Process
        private readonly Timer _timer;

        private bool _open;
        private bool _left = true;             // true = estamos a la izquierda de Process
        private bool _docking, _userSizing;
        private float _ratio = 2.8f;           // ancho abierto / alto de Process (se mantiene la proporcion)

        private List<SequenceItem> _items = new List<SequenceItem>();
        private int _total;                    // cuantos pasos tiene el script
        private IGH_DocumentObject _target;    // el componente elegido (el ultimo de la lista)
        private IGH_DocumentObject _seen;      // lo que estaba seleccionado la ultima vez que miramos
        private IGH_DocumentObject _marked;    // el clip resaltado

        private readonly Dictionary<string, Clip> _clips = new Dictionary<string, Clip>();
        private int _frame;
        private float _scroll;
        private int _hoverTile = -1;
        private bool _hoverBar, _dragScroll;
        private float _dragOffset;

        // ------------------------------------------------------------------
        // Crear la ventana
        // ------------------------------------------------------------------

        public static void Attach(GH_Canvas canvas)
        {
            if (canvas == null || canvas == _canvas) return;
            _canvas = canvas;
            canvas.DocumentChanged += (s, e) => _window?.Clear();
            // Process se crea cuando el canvas ya se dibuja: esperamos a que exista.
            canvas.CanvasPostPaintWidgets += c => EnsureWindow();
            canvas.CanvasPostPaintObjects += PaintHighlight;

            // El boton "Sequence": al prenderlo aparece abierta, al apagarlo se esconde.
            GHDSettings.Changed += (f, on) =>
            {
                if (f != Feature.Sequence) return;
                if (on) EnsureWindow();
                _window?.OnSwitch(on);
            };
        }

        private static void EnsureWindow()
        {
            if (!GHDSettings.IsOn(Feature.Sequence)) return;   // boton apagado
            if (_window != null && !_window.IsDisposed) return;
            Form editor = _canvas?.FindForm();
            if (editor == null || !editor.Visible) return;
            ProcessPanel panel = editor.OwnedForms.OfType<ProcessPanel>().FirstOrDefault(p => !p.IsDisposed);
            if (panel == null) return;
            _window = new SequenceWindow(editor, panel);
        }

        public SequenceWindow(Form owner, ProcessPanel panel)
        {
            _owner = owner;
            _panel = panel;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.White;

            // Seguir a Process y a Grasshopper.
            panel.LocationChanged += OnAnchorChanged;
            panel.SizeChanged += OnAnchorChanged;
            panel.VisibleChanged += OnAnchorChanged;
            panel.FormClosed += OnPanelClosed;
            owner.SizeChanged += OnAnchorChanged;
            owner.VisibleChanged += OnAnchorChanged;

            _timer = new Timer { Interval = 1000 / Fps };
            _timer.Tick += OnTick;
            _timer.Start();

            Bounds = new Rectangle(panel.Left - Bar, panel.Top, Bar, panel.Height);
            Show(owner);
            Dock();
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer?.Dispose();
                _panel.LocationChanged -= OnAnchorChanged;
                _panel.SizeChanged -= OnAnchorChanged;
                _panel.VisibleChanged -= OnAnchorChanged;
                _panel.FormClosed -= OnPanelClosed;
                _owner.SizeChanged -= OnAnchorChanged;
                _owner.VisibleChanged -= OnAnchorChanged;
            }
            base.Dispose(disposing);
        }

        private void OnPanelClosed(object sender, FormClosedEventArgs e) => Close();

        // ------------------------------------------------------------------
        // Pegarse a Process, siempre dentro de la ventana de Grasshopper
        // ------------------------------------------------------------------

        private void OnAnchorChanged(object sender, EventArgs e) => Dock();

        private new void Dock()
        {
            if (IsDisposed || _docking || _userSizing || _panel.IsDisposed) return;
            if (_owner.WindowState == FormWindowState.Minimized) return;
            _docking = true;
            try
            {
                bool show = _owner.Visible && GHDSettings.IsOn(Feature.Sequence);
                if (Visible != show) Visible = show;
                if (!show) return;

                Rectangle area = _owner.RectangleToScreen(_owner.ClientRectangle), p = AnchorRect();
                int wanted = Bar + (_open ? (int)Math.Round(p.Height * _ratio) : 0);
                int roomL = p.Left - area.Left, roomR = area.Right - p.Right;
                _left = roomL >= wanted || roomL >= roomR;   // a la izquierda, o donde haya mas espacio

                int w = _open ? Math.Max(Bar + MinW, Math.Min(wanted, _left ? roomL : roomR)) : Bar;
                int h = p.Height, y = p.Top;                 // igual de alta que Process
                int x = _left ? p.Left - w : p.Right;
                y = Math.Max(area.Top, Math.Min(y, area.Bottom - h));
                x = Math.Max(area.Left, Math.Min(x, area.Right - w));

                var r = new Rectangle(x, y, w, h);
                if (r != Bounds) Bounds = r;
                Invalidate();
            }
            finally { _docking = false; }
        }

        // El lugar al que nos pegamos: Process. Si esta minimizada (circulito) u oculta, su lugar
        // con el alto que tenia: asi Sequence funciona sola.
        private int _anchorHeight = 178;

        private Rectangle AnchorRect()
        {
            Rectangle p = _panel.Bounds;
            bool full = p.Width > 60;
            if (full) _anchorHeight = p.Height;
            else p = new Rectangle(p.X, p.Bottom - _anchorHeight, p.Width, _anchorHeight);
            return _panel.Visible ? p : new Rectangle(p.Right, p.Y, 0, p.Height);
        }

        // El boton de la barra cambio.
        private void OnSwitch(bool on)
        {
            if (on) _open = true;
            else SetHover(false, -1);   // quitar el resaltado del canvas
            Dock();
            if (on) ScrollToEnd();
        }

        private void Toggle()
        {
            _open = !_open;
            Dock();
            ScrollToEnd();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            using (GraphicsPath path = WireInspector.RoundedRect(new RectangleF(0, 0, Width, Height), 8))
                Region = new Region(path);
            ClampScroll();
            Invalidate();
        }

        // Cambiar el ancho: borde de afuera (el lado contrario a Process).
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
            const int WM_ENTERSIZEMOVE = 0x231, WM_EXITSIZEMOVE = 0x232;
            const int HTLEFT = 10, HTRIGHT = 11;

            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }

            if (m.Msg == WM_NCHITTEST && _open)
            {
                long lp = m.LParam.ToInt64();
                Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                if (_left ? p.X < Grip : p.X >= Width - Grip)
                {
                    m.Result = (IntPtr)(_left ? HTLEFT : HTRIGHT);
                    return;
                }
            }

            if (m.Msg == WM_ENTERSIZEMOVE) _userSizing = true;
            base.WndProc(ref m);
            if (m.Msg == WM_EXITSIZEMOVE)
            {
                _userSizing = false;
                SetOpenWidth(Width - Bar);
            }
        }

        private void SetOpenWidth(int width)
        {
            _ratio = Math.Max(MinW, width) / (float)Math.Max(1, _anchorHeight);
            Dock();
        }

        // ------------------------------------------------------------------
        // Que clips mostrar
        // ------------------------------------------------------------------

        // 12 veces por segundo: avanzar los clips; 4 veces: mirar la seleccion; 1 vez: revisar el script.
        private void OnTick(object sender, EventArgs e)
        {
            _frame++;
            if (!Visible) return;
            if (_frame % 3 == 0) CheckSelection();
            if (_frame % Fps == 0) RebuildItems();
            if (!_open) return;
            LoadOneClip();
            Invalidate();
        }

        // Grasshopper no avisa cuando cambia la seleccion: la miramos nosotros.
        private void CheckSelection()
        {
            GH_Document doc = _canvas?.Document;
            if (doc == null || Control.MouseButtons != MouseButtons.None) return; // esperar a que suelte el mouse

            List<IGH_DocumentObject> selected = doc.SelectedObjects();
            IGH_DocumentObject now = null;
            if (selected.Count > 0)
            {
                // Si hay varios seleccionados, el que va mas adelante en el script.
                List<IGH_DocumentObject> order = ProcessWidget.Order();
                int last = selected.Max(o => order.IndexOf(o));
                if (last >= 0) now = order[last];
            }
            if (now == _seen) return;
            _seen = now;
            if (now == null) return;   // clic en el vacio: se queda lo ultimo

            _target = _marked = now;
            RebuildItems();
            ScrollToEnd();
        }

        // La lista: del paso 1 al componente elegido.
        private void RebuildItems()
        {
            if (_canvas?.Document == null) return;
            List<IGH_DocumentObject> order = ProcessWidget.Order();
            if (_target != null && !order.Contains(_target)) { Clear(); return; }   // lo borraron

            var linked = _target == null ? new HashSet<IGH_DocumentObject>() : ConnectedTo(_target);
            List<IGH_DocumentObject> steps = order.Where(linked.Contains).ToList();
            if (steps.Count < 2) steps.Clear();   // el elegido esta suelto: no hay secuencia
            int i = steps.IndexOf(_target);
            SetItems(steps.Take(i + 1).Select(o => new SequenceItem { Name = o.Name, Obj = o }).ToList(), steps.Count);
        }

        // Todo lo que esta unido por cables a "start" (hacia atras o hacia adelante, tambien a traves de Relays).
        private static HashSet<IGH_DocumentObject> ConnectedTo(IGH_DocumentObject start)
        {
            var near = new Dictionary<IGH_DocumentObject, List<IGH_DocumentObject>>();
            void Link(IGH_DocumentObject a, IGH_DocumentObject b)
            {
                if (!near.TryGetValue(a, out var list)) near[a] = list = new List<IGH_DocumentObject>();
                list.Add(b);
            }
            foreach (Wire w in WireInspector.AllWires(_canvas.Document))
            {
                IGH_DocumentObject a = w.Source.Attributes?.GetTopLevel?.DocObject, b = w.Target.Attributes?.GetTopLevel?.DocObject;
                if (a == null || b == null || a == b) continue;
                Link(a, b);
                Link(b, a);
            }

            var found = new HashSet<IGH_DocumentObject> { start };
            var todo = new Queue<IGH_DocumentObject>(found);
            while (todo.Count > 0)
                if (near.TryGetValue(todo.Dequeue(), out var list))
                    foreach (IGH_DocumentObject o in list)
                        if (found.Add(o)) todo.Enqueue(o);
            return found;
        }

        private void SetItems(List<SequenceItem> items, int total)
        {
            _items = items;
            _total = total;
            ClampScroll();
            Invalidate();
        }

        private void Clear()
        {
            _target = _seen = _marked = null;
            SetItems(new List<SequenceItem>(), 0);
        }

        // Cargar los PNG de un clip tarda un poco: uno por tick, asi Grasshopper no se congela.
        private void LoadOneClip()
        {
            Rectangle list = ListRect;
            for (int i = 0; i < _items.Count; i++)
            {
                string name = _items[i].Name;
                if (_clips.ContainsKey(name) || !TileRect(i).IntersectsWith(list)) continue;
                _clips[name] = FindClip(name);
                return;
            }
        }

        // Primero el clip de la demo (carpeta "Demo.<Nombre>"); si no hay, el generico.
        private static Clip FindClip(string name)
        {
            Clip demo = ClipLibrary.Find("Demo:" + name);
            return demo != null && !demo.IsPlaceholder ? demo : ClipLibrary.Find(name);
        }

        // ------------------------------------------------------------------
        // Medidas
        // ------------------------------------------------------------------

        private Rectangle BarRect => new Rectangle(_left ? Width - Bar : 0, 0, Bar, Height);
        private Rectangle Content => new Rectangle(_left ? 0 : Bar, 0, Math.Max(0, Width - Bar), Height);
        private Rectangle ListRect
        {
            get { Rectangle c = Content; return new Rectangle(c.X + Pad, Head, Math.Max(1, c.Width - 2 * Pad), Math.Max(Caption + 10, c.Height - Head - ScrollH - 6)); }
        }

        // Los clips llenan el alto y mantienen su proporcion (3:2).
        private int TileH => ListRect.Height;
        private int TileW => (TileH - Caption) * ClipLibrary.Width / ClipLibrary.Height;
        private int FullWidth => _items.Count == 0 ? 0 : _items.Count * (TileW + Gap) - Gap;
        private float MaxScroll => Math.Max(0, FullWidth - ListRect.Width);

        // Rectangulo de un clip, ya desplazado.
        private Rectangle TileRect(int i)
        {
            Rectangle l = ListRect;
            return new Rectangle(l.X + i * (TileW + Gap) - (int)_scroll, l.Y, TileW, TileH);
        }

        private int TileAt(Point p)
        {
            if (!_open || !ListRect.Contains(p)) return -1;
            for (int i = 0; i < _items.Count; i++)
                if (TileRect(i).Contains(p)) return i;
            return -1;
        }

        private Rectangle Track
        {
            get { Rectangle l = ListRect; return new Rectangle(l.X, l.Bottom, l.Width, ScrollH); }
        }

        private Rectangle Thumb
        {
            get
            {
                Rectangle t = Track;
                if (MaxScroll <= 0) return Rectangle.Empty;
                int w = Math.Min(t.Width, Math.Max(24, (int)(t.Width * (float)t.Width / FullWidth)));
                return new Rectangle(t.X + (int)((t.Width - w) * _scroll / MaxScroll), t.Y, w, ScrollH);
            }
        }

        private void ClampScroll() => _scroll = Math.Max(0, Math.Min(MaxScroll, _scroll));

        // Mostrar el ultimo clip (el componente elegido).
        private void ScrollToEnd()
        {
            _scroll = MaxScroll;
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Mouse
        // ------------------------------------------------------------------

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragScroll)
            {
                Rectangle t = Track, th = Thumb;
                if (t.Width > th.Width)
                    _scroll = (e.X - _dragOffset - t.X) / (t.Width - th.Width) * MaxScroll;
                ClampScroll();
                Invalidate();
                return;
            }
            bool bar = BarRect.Contains(e.Location);
            int tile = bar ? -1 : TileAt(e.Location);
            Cursor = bar || tile >= 0 ? Cursors.Hand : Cursors.Default;
            if (bar != _hoverBar || tile != _hoverTile) SetHover(bar, tile);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHover(false, -1);
        }

        private void SetHover(bool bar, int tile)
        {
            bool redraw = tile != _hoverTile;
            _hoverBar = bar;
            _hoverTile = tile;
            Invalidate();
            if (redraw) _canvas?.Invalidate();   // para mostrar o quitar el resaltado del componente
        }

        // Resalta en el canvas el componente del clip que esta bajo el cursor.
        private static void PaintHighlight(GH_Canvas canvas)
        {
            SequenceWindow w = _window;
            if (w == null || w.IsDisposed || !w.Visible || !w._open) return;
            int i = w._hoverTile;
            if (i < 0 || i >= w._items.Count) return;
            IGH_DocumentObject obj = w._items[i].Obj;
            if (obj?.Attributes == null || canvas.Document == null || !canvas.Document.Objects.Contains(obj)) return;

            Graphics g = canvas.Graphics;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF b = obj.Attributes.Bounds;
            b.Inflate(8, 8);
            using (GraphicsPath path = WireInspector.RoundedRect(b, 7))
            using (var fill = new SolidBrush(Color.FromArgb(60, Blue)))
            using (var glow = new Pen(Color.FromArgb(70, Blue), 9f))
            using (var pen = new Pen(Blue, 3f))
            {
                g.FillPath(fill, path);
                g.DrawPath(glow, path);
                g.DrawPath(pen, path);
            }
            g.SmoothingMode = old;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (BarRect.Contains(e.Location)) { Toggle(); return; }
            if (!_open) return;

            if (MaxScroll > 0 && Track.Contains(e.Location))
            {
                Rectangle th = Thumb;
                if (th.Contains(e.Location)) { _dragScroll = true; _dragOffset = e.X - th.X; Capture = true; }
                else { _scroll += (e.X < th.X ? -1 : 1) * ListRect.Width; ClampScroll(); Invalidate(); }
                return;
            }

            int i = TileAt(e.Location);
            if (i >= 0) GoTo(_items[i].Obj);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragScroll = false;
            Capture = false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!_open) return;
            _scroll -= e.Delta / 120f * (TileW + Gap) / 2f;
            ClampScroll();
            Invalidate();
        }

        // Clic en un clip: seleccionar ese componente y centrar la vista. La lista NO cambia.
        private void GoTo(IGH_DocumentObject obj)
        {
            GH_Document doc = _canvas?.Document;
            if (doc == null || obj?.Attributes == null || !doc.Objects.Contains(obj)) return;
            doc.DeselectAll();
            obj.Attributes.Selected = true;
            _seen = _marked = obj;
            RectangleF b = obj.Attributes.Bounds;
            _canvas.Viewport.MidPoint = new PointF(b.X + b.Width / 2, b.Y + b.Height / 2);
            _canvas.Refresh();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Dibujo
        // ------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);
            if (_open) PaintContent(g);
            PaintBar(g);
            using (GraphicsPath card = WireInspector.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8))
            using (var pen = new Pen(Border))
                g.DrawPath(pen, card);
        }

        // La barra vertical: flecha arriba y "SEQUENCE" escrito de lado.
        private void PaintBar(Graphics g)
        {
            Rectangle b = BarRect;
            using (var fill = new SolidBrush(_hoverBar ? Hot : Back)) g.FillRectangle(fill, b);
            using (var pen = new Pen(Border))
                if (_open) g.DrawLine(pen, _left ? b.X : b.Right - 1, 0, _left ? b.X : b.Right - 1, Height);

            Color ink = _hoverBar ? Blue : Color.Black;
            bool pointLeft = _left != _open;   // hacia donde se va a mover la ventana
            float cx = b.X + b.Width / 2f, cy = 16f, a = 4f, d = pointLeft ? 1 : -1;
            using (var pen = new Pen(ink, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx + d * a / 2, cy - a), new PointF(cx - d * a / 2, cy), new PointF(cx + d * a / 2, cy + a) });

            using (var f = new Font("Segoe UI Semibold", 9.5f, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(ink))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                GraphicsState saved = g.Save();
                g.TranslateTransform(cx, Height / 2f + 8);
                g.RotateTransform(-90);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.DrawString("SEQUENCE", f, br, 0, 0, fmt);
                g.Restore(saved);
            }
        }

        private void PaintContent(Graphics g)
        {
            Rectangle c = Content, list = ListRect;
            using (var small = new Font("Segoe UI Semibold", 9f, GraphicsUnit.Pixel))
            using (var count = new Font("Segoe UI Semibold", 10.5f, GraphicsUnit.Pixel))
            using (var muted = new SolidBrush(Muted))
            {
                g.DrawString("STEPS", small, muted, c.X + Pad, 10);
                if (_total > 0) g.DrawString(_items.Count + "/" + _total, count, Brushes.Black, c.X + Pad + 38, 8);
            }

            if (_items.Count == 0)
            {
                using (var f = new Font("Segoe UI", 11f, GraphicsUnit.Pixel))
                using (var br = new SolidBrush(Muted))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(_target != null ? "This component isn't\nconnected to anything yet" : "Click a component to see\nthe steps that lead to it", f, br, list, fmt);
                return;
            }

            Region old = g.Clip;
            g.SetClip(list);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            for (int i = 0; i < _items.Count; i++)
            {
                Rectangle t = TileRect(i);
                if (t.IntersectsWith(list)) PaintTile(g, i, t);
            }
            g.Clip = old;

            if (MaxScroll > 0)
                using (GraphicsPath path = WireInspector.RoundedRect(Thumb, 3))
                using (var br = new SolidBrush(_dragScroll ? Blue : Color.FromArgb(190, 198, 214)))
                    g.FillPath(br, path);
        }

        private void PaintTile(Graphics g, int i, Rectangle t)
        {
            SequenceItem item = _items[i];
            var img = new Rectangle(t.X, t.Y, t.Width, t.Height - Caption);

            using (var br = new SolidBrush(Back)) g.FillRectangle(br, img);
            if (_clips.TryGetValue(item.Name, out Clip clip) && clip != null && clip.Frames.Length > 0)
                g.DrawImage(clip.Frames[_frame % clip.Frames.Length], img);

            // El elegido lleva borde azul.
            bool chosen = _marked != null ? item.Obj == _marked : i == _items.Count - 1;
            using (var pen = new Pen(chosen || i == _hoverTile ? Blue : Border, chosen ? 2f : 1f))
                g.DrawRectangle(pen, img.X + 1, img.Y + 1, img.Width - 2, img.Height - 2);

            using (var f = new Font(chosen ? "Segoe UI Semibold" : "Segoe UI", 11f, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(chosen ? Blue : Ink))
            using (var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString((i + 1) + ". " + item.Name, f, br, new RectangleF(t.X, img.Bottom, t.Width, Caption), fmt);
        }
    }
}
