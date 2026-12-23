using System;
using System.Collections.Generic;
using System.Text;

namespace IdleX.InventoryLayout
{
    public struct LayoutSlot
    {
        public int Slot;
        public int ItemId;
        public bool Placeholder;
    }

    public static class LayoutCode
    {
        private const string Magic = "ICINV1";
        private const string Prefix = "ICLAYOUT:";

        public static string Encode(string owner, IEnumerable<LayoutSlot> slots, int capacity = 0)
        {
            var sb = new StringBuilder();
            sb.Append(Magic).Append('\n').Append(string.IsNullOrWhiteSpace(owner) ? "unknown" : owner).Append('\n');
            if (capacity > 0) sb.Append("#cap=").Append(capacity).Append('\n');   // how many slots the sender's inventory had
            foreach (var s in slots)
            {
                if (s.ItemId <= 0) continue;
                sb.Append(s.Slot).Append('=').Append(s.ItemId).Append(':').Append(s.Placeholder ? 'P' : 'S').Append('\n');
            }
            return Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        public static bool TryDecode(string code, out string owner, out List<LayoutSlot> slots)
            => TryDecode(code, out owner, out slots, out _);

        public static bool TryDecode(string code, out string owner, out List<LayoutSlot> slots, out int capacity)
        {
            owner = null; slots = null; capacity = 0;
            if (string.IsNullOrWhiteSpace(code)) return false;
            code = code.Trim();
            if (!code.StartsWith(Prefix)) return false;

            string raw;
            try { raw = Encoding.UTF8.GetString(Convert.FromBase64String(code.Substring(Prefix.Length))); }
            catch { return false; }

            var lines = raw.Split('\n');
            if (lines.Length < 2 || lines[0] != Magic) return false;
            owner = lines[1];
            var list = new List<LayoutSlot>();
            for (var i = 2; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#cap=")) { int.TryParse(line.Substring(5), out capacity); continue; }
                var eq = line.Split('=');
                if (eq.Length != 2) continue;
                var rhs = eq[1].Split(':');
                if (rhs.Length != 2) continue;
                if (!int.TryParse(eq[0], out var slot) || !int.TryParse(rhs[0], out var id)) continue;
                list.Add(new LayoutSlot { Slot = slot, ItemId = id, Placeholder = rhs[1] == "P" });
            }
            slots = list;
            return true;
        }
    }
}
