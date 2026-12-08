using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Grasshopper;
using Grasshopper.Kernel;
using Rhino;

namespace GHDummies.Suggest
{
    // Una sugerencia leida de data/suggestions.json.
    public class SuggestionEntry
    {
        public string Name;      // nombre exacto del componente en Grasshopper (ej. "Loft")
        public string Category;  // pestana (ej. "Surface"), para no confundir nombres repetidos
        public string Port;      // a que input (si es sugerencia de output) u output (si es de input) se conecta

        // El "molde" del componente en Grasshopper (sirve para crearlo y para su icono).
        // Null si Grasshopper no tiene un componente con ese nombre.
        public IGH_ObjectProxy Proxy;
    }

    // Lee data/suggestions.json (junto al .gha) y responde:
    // "¿que sugiero para el output del param Point?"
    public static class SuggestionData
    {
        // clave "Point:out" o "Point:in" -> lista de sugerencias
        private static Dictionary<string, List<SuggestionEntry>> _table;

        public static string JsonPath
        {
            get
            {
                string ghaFolder = Path.GetDirectoryName(typeof(SuggestionData).Assembly.Location);
                return Path.Combine(ghaFolder, "data", "suggestions.json");
            }
        }

        // ownerName = nombre del objeto del canvas (ej. "Point"); output = true si es su output.
        public static List<SuggestionEntry> For(string ownerName, bool output)
        {
            return For(ownerName, null, output);
        }

        // Igual, pero primero busca una clave POR SALIDA/ENTRADA, ej. "Hexagonal:P" (NickName) o
        // "Hexagonal:Points" (nombre). Si no hay, usa la clave general "Hexagonal".
        public static List<SuggestionEntry> For(string ownerName, IGH_Param port, bool output)
        {
            if (_table == null) Load();
            string side = output ? ":out" : ":in";

            var keys = new List<string>();
            if (port != null)
            {
                if (!string.IsNullOrEmpty(port.NickName)) keys.Add(ownerName + ":" + port.NickName + side);
                if (!string.IsNullOrEmpty(port.Name)) keys.Add(ownerName + ":" + port.Name + side);
            }
            keys.Add(ownerName + side);

            foreach (string key in keys)
                if (_table.TryGetValue(key, out var list))
                    return list.Where(s => s.Proxy != null).ToList();
            return new List<SuggestionEntry>();
        }

        private static void Load()
        {
            _table = new Dictionary<string, List<SuggestionEntry>>(StringComparer.OrdinalIgnoreCase);

            string path = JsonPath;
            if (!File.Exists(path))
            {
                RhinoApp.WriteLine("GHDummies: no encontre " + path + " (sin sugerencias).");
                return;
            }

            try
            {
                var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path), options))
                {
                    foreach (JsonProperty owner in doc.RootElement.EnumerateObject())
                    {
                        if (owner.Name.StartsWith("_")) continue; // "_ayuda" y otros comentarios
                        if (owner.Value.ValueKind != JsonValueKind.Object) continue;

                        ReadList(owner, "out", "input");
                        ReadList(owner, "in", "output");
                    }
                }
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine("GHDummies: error leyendo suggestions.json: " + ex.Message);
            }
        }

        private static void ReadList(JsonProperty owner, string side, string portField)
        {
            if (!owner.Value.TryGetProperty(side, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return;

            var list = new List<SuggestionEntry>();
            foreach (JsonElement item in arr.EnumerateArray())
            {
                var entry = new SuggestionEntry
                {
                    Name = GetString(item, "name"),
                    Category = GetString(item, "category"),
                    Port = GetString(item, portField)
                };
                if (string.IsNullOrEmpty(entry.Name)) continue;

                entry.Proxy = FindProxy(entry.Name, entry.Category);
                if (entry.Proxy == null)
                    RhinoApp.WriteLine("GHDummies: no existe el componente '" + entry.Name + "' (revisa suggestions.json).");

                list.Add(entry);
            }
            _table[owner.Name + ":" + side] = list;
        }

        private static string GetString(JsonElement item, string field)
        {
            return item.TryGetProperty(field, out JsonElement v) && v.ValueKind == JsonValueKind.String
                ? v.GetString() : null;
        }

        // Busca en todos los componentes instalados el que tenga ese nombre.
        // Preferimos: misma pestana > no obsoleto > visible en la barra.
        private static IGH_ObjectProxy FindProxy(string name, string category)
        {
            var matches = Instances.ComponentServer.ObjectProxies
                .Where(p => p.Desc != null && string.Equals(p.Desc.Name, name, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matches.Count == 0) return null;

            return matches
                .OrderByDescending(p => !string.IsNullOrEmpty(category) &&
                                        string.Equals(p.Desc.Category, category, StringComparison.OrdinalIgnoreCase))
                .ThenBy(p => p.Obsolete)
                .ThenBy(p => p.Exposure == GH_Exposure.hidden)
                .First();
        }
    }
}
