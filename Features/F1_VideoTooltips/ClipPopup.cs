using System;
using System.Drawing;
using System.Windows.Forms;

namespace GHDummies.Preview
{
    // Ventanita sin bordes que reproduce un clip en loop junto al cursor.
    // No roba el foco: Grasshopper sigue recibiendo el teclado y el mouse.
    public class ClipPopup : Form
    {
        private const int CaptionHeight = 22;  // franja de abajo con el nombre
        private const int Fps = 12;

        private readonly Timer _timer;
        private Clip _clip;
        private int _frame;
        private string _title = "";

        public ClipPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(ClipLibrary.Width, ClipLibrary.Height + CaptionHeight);
            BackColor = Color.White;
            DoubleBuffered = true; // evita parpadeo

            // El Timer avanza un cuadro cada 1/12 de segundo.
            _timer = new Timer { Interval = 1000 / Fps };
            _timer.Tick += (s, e) =>
            {
                if (_clip == null || _clip.Frames.Length == 0) return;
                _frame = (_frame + 1) % _clip.Frames.Length;
                Invalidate(); // pedir que se redibuje
            };
        }

        // Mostrar la ventana sin activarla (sin quitarle el foco a Grasshopper).
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_EX_TOOLWINDOW = 0x00000080; // no aparece en Alt+Tab
                const int WS_EX_NOACTIVATE = 0x08000000; // nunca toma el foco
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        // Si alguien hace clic en la ventanita, tampoco la activamos.
        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x0021;
            const int MA_NOACTIVATE = 3;
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        // Empezar a reproducir un clip junto al componente.
        // componentScreen = rectangulo del componente en pixeles de pantalla.
        public void Play(Clip clip, string title, Rectangle componentScreen, Point cursorScreen)
        {
            _clip = clip;
            _title = title ?? "";
            _frame = 0;

            PlaceBeside(componentScreen, cursorScreen);
            if (!Visible) Show();
            _timer.Start();
            Invalidate();
        }

        public void SetTitle(string title)
        {
            _title = title ?? "";
            Invalidate();
        }

        public void Stop()
        {
            _timer.Stop();
            if (Visible) Hide();
        }

        // Espacio libre arriba del componente (ahi Grasshopper dibuja a veces el nombre).
        private const int GapAbove = 30;
        private const int GapSide = 14;

        // Colocar la ventanita donde NO tape el tooltip de texto de Grasshopper.
        // El tooltip de Grasshopper sale DEBAJO del cursor, asi que:
        //   1) preferimos ARRIBA del componente, centrada;
        //   2) si no cabe arriba, al LADO contrario de donde saldra el tooltip.
        public void PlaceBeside(Rectangle comp, Point cursorScreen)
        {
            Rectangle screen = Screen.FromPoint(cursorScreen).WorkingArea;
            int x, y;

            // 1) Arriba del componente, centrada horizontalmente sobre el.
            x = comp.Left + comp.Width / 2 - Width / 2;
            y = comp.Top - GapAbove - Height;

            if (y < screen.Top)
            {
                // 2) No cabe arriba. El tooltip de Grasshopper se va a la derecha del cursor
                //    cuando el cursor esta en la mitad izquierda de la pantalla, y viceversa.
                bool tooltipGoesRight = cursorScreen.X < screen.Left + screen.Width / 2;
                x = tooltipGoesRight ? comp.Left - GapSide - Width : comp.Right + GapSide;
                y = comp.Top;
            }

            // No salirse de la pantalla.
            if (x + Width > screen.Right) x = screen.Right - Width;
            if (x < screen.Left) x = screen.Left;
            if (y + Height > screen.Bottom) y = screen.Bottom - Height;
            if (y < screen.Top) y = screen.Top;

            Location = new Point(x, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;

            // 1) El cuadro actual del clip.
            if (_clip != null && _clip.Frames.Length > 0)
            {
                Bitmap frame = _clip.Frames[_frame % _clip.Frames.Length];
                g.DrawImage(frame, 0, 0, ClipLibrary.Width, ClipLibrary.Height);
            }

            // 2) Franja oscura de abajo con el nombre.
            var caption = new Rectangle(0, ClipLibrary.Height, ClipLibrary.Width, CaptionHeight);
            using (var back = new SolidBrush(Color.FromArgb(35, 35, 40)))
                g.FillRectangle(back, caption);
            using (var font = new Font("Segoe UI", 9f))
            {
                var fmt = new StringFormat
                {
                    LineAlignment = StringAlignment.Center,
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                var textRect = new RectangleF(8, caption.Y, caption.Width - 16, caption.Height);
                g.DrawString(_title, font, Brushes.White, textRect, fmt);
            }

            // 3) Borde gris fino.
            using (var border = new Pen(Color.FromArgb(120, 120, 125)))
                g.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }
}
