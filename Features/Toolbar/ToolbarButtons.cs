using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.GUI.Canvas;

namespace GHDummies.Toolbar
{
    // Pone los botones de GHDummies en Grasshopper:
    //  1) 4 botones toggle en la barra de herramientas del canvas (la de abrir, guardar, zoom...),
    //     con el logo del buho delante.
    //  2) Un menu "GHDummies" en la barra de menus, con las mismas 4 opciones marcables.
    // Los botones SOLO cambian los interruptores de GHDSettings. Cada funcion se conecta aparte.
    public static class ToolbarButtons
    {
        private static bool _installed;
        private static readonly Dictionary<Feature, ToolStripButton> _buttons = new Dictionary<Feature, ToolStripButton>();
        private static readonly Dictionary<Feature, ToolStripMenuItem> _items = new Dictionary<Feature, ToolStripMenuItem>();
        private static readonly Dictionary<XRayMode, ToolStripMenuItem> _modeButtonItems = new Dictionary<XRayMode, ToolStripMenuItem>();
        private static readonly Dictionary<XRayMode, ToolStripMenuItem> _modeMenuItems = new Dictionary<XRayMode, ToolStripMenuItem>();
        private static readonly XRayMode[] Modes = { XRayMode.PlayAll, XRayMode.PlayOne };
        private static readonly Feature[] All = { Feature.ClipPreview, Feature.SmartConnect, Feature.WireXRay, Feature.Sequence };

        public static void Attach(GH_Canvas canvas)
        {
            if (_installed || canvas == null) return;

            // La ventana de Grasshopper puede no existir todavia: se reintenta unos segundos.
            var timer = new Timer { Interval = 300 };
            int tries = 0;
            timer.Tick += (s, e) =>
            {
                tries++;
                Form editor = canvas.FindForm();
                // Esperar a que la ventana de Grasshopper ya este VISIBLE: antes de eso
                // sus barras existen pero estan ocultas y no se pueden encontrar bien.
                if (editor != null && editor.IsHandleCreated && editor.Visible)
                {
                    timer.Stop(); timer.Dispose();
                    try { Install(editor); }
                    catch (Exception ex) { Rhino.RhinoApp.WriteLine("GHDummies: error al poner los botones: " + ex.Message); }
                }
                else if (tries > 200) // ~60 s
                {
                    timer.Stop(); timer.Dispose();
                    Rhino.RhinoApp.WriteLine("GHDummies: no se encontro la ventana de Grasshopper para poner los botones.");
                }
            };
            timer.Start();
        }

        private static void Install(Form editor)
        {
            if (_installed) return;
            _installed = true;

            GHDSettings.Changed += (f, on) => Sync(f);
            GHDSettings.XRayModeChanged += m => SyncMode();

            AddToolbarButtons(editor);
            AddMenu(editor);
            foreach (Feature f in All) Sync(f);
            SyncMode();
        }

        // ---------- 1) Botones en la barra del canvas ----------
        private static void AddToolbarButtons(Form editor)
        {
            ToolStrip bar = FindCanvasToolbar(editor);
            if (bar == null)
            {
                Rhino.RhinoApp.WriteLine("GHDummies: no se encontro la barra del canvas; los botones quedan solo en el menu GHDummies.");
                return;
            }
            Rhino.RhinoApp.WriteLine("GHDummies: botones agregados a la barra del canvas (" + bar.Name + ", " + bar.Items.Count + " elementos).");

            bar.Items.Add(new ToolStripSeparator());
            bar.Items.Add(new ToolStripLabel
            {
                Image = ToolbarIcons.Logo(),
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                ToolTipText = "GHDummies"
            });

            foreach (Feature f in All)
            {
                Feature feature = f;
                var b = new ToolStripButton
                {
                    Image = ToolbarIcons.For(f),
                    DisplayStyle = ToolStripItemDisplayStyle.Image,
                    CheckOnClick = false,
                    ToolTipText = GHDSettings.DisplayName(f) + "\n" + GHDSettings.Description(f) + "\nClick to turn on/off."
                };
                b.Click += (s, e) => GHDSettings.Toggle(feature);
                bar.Items.Add(b);
                _buttons[f] = b;

                // Wire X-Ray lleva una flechita a la derecha con "Play All" / "Play One".
                if (f == Feature.WireXRay) bar.Items.Add(MakeXRayArrow());
            }
        }

        private static ToolStripDropDownButton MakeXRayArrow()
        {
            var arrow = new ToolStripDropDownButton
            {
                DisplayStyle = ToolStripItemDisplayStyle.None, // solo la flecha
                ShowDropDownArrow = true,
                ToolTipText = "Wire X-Ray mode: Play All / Play One",
                Margin = new Padding(-2, 1, 0, 2)
            };
            foreach (XRayMode m in Modes)
            {
                XRayMode mode = m;
                var item = new ToolStripMenuItem(GHDSettings.ModeName(m)) { ToolTipText = GHDSettings.ModeDescription(m) };
                item.Click += (s, e) => PickMode(mode);
                arrow.DropDownItems.Add(item);
                _modeButtonItems[m] = item;
            }
            return arrow;
        }

        // Elegir un modo tambien prende Wire X-Ray (si estaba apagado).
        private static void PickMode(XRayMode m)
        {
            GHDSettings.XRay = m;
            GHDSettings.Set(Feature.WireXRay, true);
        }

        // La barra del canvas es el ToolStrip de la ventana que no es el menu principal
        // ni la cinta de pestanas. Se elige el que ya tiene mas botones.
        private static ToolStrip FindCanvasToolbar(Control root)
        {
            return AllControls(root)
                .OfType<ToolStrip>()
                .Where(t => !(t is MenuStrip) && !(t is StatusStrip) && !(t is ToolStripDropDown))
                .OrderByDescending(t => t.Items.Count)
                .FirstOrDefault();
        }

        private static IEnumerable<Control> AllControls(Control root)
        {
            foreach (Control c in root.Controls)
            {
                yield return c;
                foreach (Control child in AllControls(c)) yield return child;
            }
        }

        // ---------- 2) Menu "GHDummies" ----------
        private static void AddMenu(Form editor)
        {
            MenuStrip menu = editor.MainMenuStrip ?? AllControls(editor).OfType<MenuStrip>().FirstOrDefault();
            if (menu == null)
            {
                Rhino.RhinoApp.WriteLine("GHDummies: no se encontro la barra de menus.");
                return;
            }

            var root = new ToolStripMenuItem("GHDummies") { Image = ToolbarIcons.Logo() };
            foreach (Feature f in All)
            {
                Feature feature = f;
                var item = new ToolStripMenuItem(GHDSettings.DisplayName(f))
                {
                    Image = ToolbarIcons.For(f),
                    ToolTipText = GHDSettings.Description(f)
                };
                item.Click += (s, e) => GHDSettings.Toggle(feature);
                root.DropDownItems.Add(item);
                _items[f] = item;

                if (f == Feature.WireXRay)
                {
                    foreach (XRayMode m in Modes)
                    {
                        XRayMode mode = m;
                        var sub = new ToolStripMenuItem("      " + GHDSettings.ModeName(m)) { ToolTipText = GHDSettings.ModeDescription(m) };
                        sub.Click += (s, e) => PickMode(mode);
                        root.DropDownItems.Add(sub);
                        _modeMenuItems[m] = sub;
                    }
                }
            }
            root.DropDownItems.Add(new ToolStripSeparator());
            var allOn = new ToolStripMenuItem("Turn all on");
            allOn.Click += (s, e) => { foreach (Feature f in All) GHDSettings.Set(f, true); };
            var allOff = new ToolStripMenuItem("Turn all off");
            allOff.Click += (s, e) => { foreach (Feature f in All) GHDSettings.Set(f, false); };
            root.DropDownItems.Add(allOn);
            root.DropDownItems.Add(allOff);

            menu.Items.Add(root);
            Rhino.RhinoApp.WriteLine("GHDummies: menu GHDummies agregado.");
        }

        // Boton hundido + palomita en el menu = funcion prendida.
        private static void Sync(Feature f)
        {
            bool on = GHDSettings.IsOn(f);
            if (_buttons.TryGetValue(f, out var b)) b.Checked = on;
            if (_items.TryGetValue(f, out var i)) i.Checked = on;
        }

        // Palomita en el modo elegido (Play All o Play One).
        private static void SyncMode()
        {
            foreach (XRayMode m in Modes)
            {
                bool sel = GHDSettings.XRay == m;
                if (_modeButtonItems.TryGetValue(m, out var a)) a.Checked = sel;
                if (_modeMenuItems.TryGetValue(m, out var b)) b.Checked = sel;
            }
        }
    }
}
