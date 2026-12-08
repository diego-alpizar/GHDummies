using System;
using System.Collections.Generic;
using Grasshopper;

namespace GHDummies
{
    // Las 4 funciones que se pueden prender y apagar desde los botones de GHDummies.
    public enum Feature
    {
        ClipPreview,   // F1: clip al pasar el cursor sobre un componente
        SmartConnect,  // F2: sugerencias semitransparentes que se conectan solas
        WireXRay,      // F4: Rayos X de los cables + widget Process
        Sequence       // F5: ventana Secuencia (Alvaro)
    }

    // Interruptores compartidos. Los botones de la barra los cambian;
    // cada funcion solo pregunta "estoy prendida?" antes de actuar.
    //
    // COMO CONECTAR UNA FUNCION (2 lineas):
    //   1) Al inicio de su evento (MouseMove, Paint, etc.):
    //        if (!GHDSettings.IsOn(Feature.WireXRay)) return;
    //   2) Para limpiar cuando la apagan (ocultar ventanas, borrar dibujos):
    //        GHDSettings.Changed += (f, on) => { if (f == Feature.WireXRay && !on) Ocultar(); };
    public static class GHDSettings
    {
        // Se dispara cada vez que alguien prende o apaga una funcion.
        public static event Action<Feature, bool> Changed;

        private static readonly Dictionary<Feature, bool> _on = new Dictionary<Feature, bool>();

        // Estado inicial la primera vez que se usa el plugin.
        // La ventana Secuencia empieza apagada para no tapar el canvas.
        private static bool DefaultFor(Feature f) => f != Feature.Sequence;

        private static string Key(Feature f) => "GHDummies." + f;

        public static bool IsOn(Feature f)
        {
            if (!_on.TryGetValue(f, out bool value))
            {
                // Se recuerda entre sesiones de Rhino.
                value = Instances.Settings.GetValue(Key(f), DefaultFor(f));
                _on[f] = value;
            }
            return value;
        }

        public static void Set(Feature f, bool on)
        {
            if (IsOn(f) == on) return;
            _on[f] = on;
            Instances.Settings.SetValue(Key(f), on);
            Changed?.Invoke(f, on);
            Instances.ActiveCanvas?.Refresh();
        }

        public static void Toggle(Feature f) => Set(f, !IsOn(f));

        // Nombres en ingles que se ven en botones y menu.
        public static string DisplayName(Feature f)
        {
            switch (f)
            {
                case Feature.ClipPreview: return "Clip Preview";
                case Feature.SmartConnect: return "Smart Connect";
                case Feature.WireXRay: return "Wire X-Ray";
                default: return "Sequence";
            }
        }

        public static string Description(Feature f)
        {
            switch (f)
            {
                case Feature.ClipPreview: return "Shows a short clip of what a component does when you hover it.";
                case Feature.SmartConnect: return "Suggests the next components and connects them with one click.";
                case Feature.WireXRay: return "Shows what flows through each wire, plus the Process widget.";
                default: return "Shows every component's clip in script order.";
            }
        }
    }
}
