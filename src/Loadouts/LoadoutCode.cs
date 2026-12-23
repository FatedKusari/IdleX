using System;
using System.Collections.Generic;
using System.Text;

namespace IdleX.Loadouts
{
    public static class LoadoutCode
    {
        private const string Magic = "ICEQUIP1";
        private const string Prefix = "ICLOADOUT:";

        public static string Encode(string owner, IReadOnlyDictionary<string, int> slotsToItemIds)
        {
            var sb = new StringBuilder();
            sb.Append(Magic).Append('\n');
            sb.Append(string.IsNullOrWhiteSpace(owner) ? "unknown" : owner).Append('\n');

            foreach (var kv in slotsToItemIds)
            {
                if (kv.Value <= 0) continue; // skip empty slots
                sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\n');
            }

            var raw = Encoding.UTF8.GetBytes(sb.ToString());
            return Prefix + Convert.ToBase64String(raw);
        }

        public static bool TryDecode(string code, out string owner, out Dictionary<string, int> slotsToItemIds)
        {
            owner = null;
            slotsToItemIds = null;

            if (string.IsNullOrWhiteSpace(code))
                return false;

            code = code.Trim();
            if (!code.StartsWith(Prefix))
                return false;

            string raw;
            try
            {
                var bytes = Convert.FromBase64String(code.Substring(Prefix.Length));
                raw = Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return false;
            }

            var lines = raw.Split('\n');
            if (lines.Length < 2 || lines[0] != Magic)
                return false;

            owner = lines[1];
            var map = new Dictionary<string, int>();

            for (int i = 2; i < lines.Length; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                var parts = line.Split('=');
                if (parts.Length != 2) continue;
                if (!int.TryParse(parts[1], out var itemId)) continue;

                map[parts[0]] = itemId;
            }

            slotsToItemIds = map;
            return true;
        }
    }
}
