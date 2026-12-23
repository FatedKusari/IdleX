using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IdleX.InventoryLayout
{
    public sealed class SavedLayout
    {
        public string Name;
        public string FilePath;
        public string Code;
        public int Count;
        public int Capacity;
    }

    /// <summary>Saved Layouts</summary>
    public static class LayoutStore
    {
        private const string Ext = ".iclayout.txt";

        public static string Dir => LayoutFeature.SavedFolder;

        public static string SafeName(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "").Trim())
                sb.Append(Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), ch) >= 0 || ch == '\t' ? '_' : ch);
            var r = sb.ToString().Trim();
            return r.Length == 0 ? "Layout" : r;
        }

        public static List<SavedLayout> LoadAll()
        {
            var list = new List<SavedLayout>();
            try
            {
                foreach (var file in Directory.GetFiles(Dir, "*" + Ext))
                {
                    try
                    {
                        var name = System.IO.Path.GetFileName(file);
                        name = name.Substring(0, name.Length - Ext.Length);
                        string code = null;
                        foreach (var raw in File.ReadAllLines(file))
                        {
                            var line = raw.Trim();
                            if (line.Length == 0) continue;
                            if (line.StartsWith("# ")) { name = line.Substring(2).Trim(); continue; }
                            code = line; break;
                        }
                        if (code == null || !LayoutCode.TryDecode(code, out _, out var slots, out var cap)) continue;
                        list.Add(new SavedLayout { Name = name, FilePath = file, Code = code, Count = slots.Count, Capacity = cap });
                    }
                    catch (Exception ex) { Plugin.Logger.LogWarning($"[Layout] could not read {file}: {ex.Message}"); }
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"[Layout] could not list saved layouts: {ex.Message}"); }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public static string Save(string name, IEnumerable<LayoutSlot> slots, out bool overwrote, int capacity = 0)
        {
            name = SafeName(name);
            var path = System.IO.Path.Combine(Dir, name + Ext);
            overwrote = File.Exists(path);
            var code = LayoutCode.Encode(name, slots, capacity);
            File.WriteAllText(path, "# " + name + "\n" + code + "\n");
            return name;
        }

        public static void Delete(SavedLayout l)
        {
            try { if (File.Exists(l.FilePath)) File.Delete(l.FilePath); }
            catch (Exception ex) { Plugin.Logger.LogWarning($"[Layout] could not delete {l.FilePath}: {ex.Message}"); }
        }
    }
}
