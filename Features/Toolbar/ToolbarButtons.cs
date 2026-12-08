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
                if (editor != null && editor.IsHandleCreated)
                {
                    timer.Stop(); timer.Dispose();
                    Install(editor);
                }
                else if (tries > 60) { timer.Stop(); timer.Dispose(); }
            };
            timer.Start();
        }

        private static void Install(Form editor)
        {
            if (_installed) return;
            _installed = true;

            GHDSettings.Changed += (f, on) => Sync(f);

            AddToolbarButtons(editor);
            AddMenu(editor);
            foreach (Feature f in All) Sync(f);
        }

        // ---------- 1) Botones en la barra del canvas ----------
        private static void AddToolbarButtons(Form editor)
        {
            ToolStrip bar = FindCanvasToolbar(editor);
            if (bar == null) return; // si no se encuentra, queda al menos el menu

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
            }
        }

        // La barra del canvas es el ToolStrip de la ventana que no es el menu principal
        // ni la cinta de pestanas. Se elige el que ya tiene mas botones.
        private static ToolStrip FindCanvasToolbar(Control root)
        {
            return AllControls(root)
                .OfType<ToolStrip>()
                .Where(t => !(t is MenuStrip) && !(t is StatusStrip) && t.Visible)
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
            if (menu == null) return;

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
            }
            root.DropDownItems.Add(new ToolStripSeparator());
            var allOn = new ToolStripMenuItem("Turn all on");
            allOn.Click += (s, e) => { foreach (Feature f in All) GHDSettings.Set(f, true); };
            var allOff = new ToolStripMenuItem("Turn all off");
            allOff.Click += (s, e) => { foreach (Feature f in All) GHDSettings.Set(f, false); };
            root.DropDownItems.Add(allOn);
            root.DropDownItems.Add(allOff);

            menu.Items.Add(root);
        }

        // Boton hundido + palomita en el menu = funcion prendida.
        private static void Sync(Feature f)
        {
            bool on = GHDSettings.IsOn(f);
            if (_buttons.TryGetValue(f, out var b)) b.Checked = on;
            if (_items.TryGetValue(f, out var i)) i.Checked = on;
        }
    }
}
