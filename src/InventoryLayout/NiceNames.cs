using System.Text;

namespace IdleX.InventoryLayout
{
    /// <summary>Makes internal names better</summary>
    public static class NiceNames
    {
        private static readonly string[] SmallWords = { "of", "the", "and", "a", "an", "in", "on", "to" };

        public static string Item(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Unknown Item";

            var words = raw.Replace('_', ' ').Replace('-', ' ')
                           .Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            for (var i = 0; i < words.Length; i++)
            {
                var w = words[i];
                var lower = w.ToLowerInvariant();

                if (i > 0 && System.Array.IndexOf(SmallWords, lower) >= 0)
                    w = lower;
                else if (w.Length > 0 && (w == lower || w == w.ToUpperInvariant()))
                    w = char.ToUpperInvariant(w[0]) + lower.Substring(1);

                if (i > 0) sb.Append(' ');
                sb.Append(w);
            }
            return sb.ToString();
        }

        public static string Slot(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            var sb = new StringBuilder();
            for (var i = 0; i < raw.Length; i++)
            {
                if (i > 0 && char.IsUpper(raw[i]) && !char.IsUpper(raw[i - 1])) sb.Append(' ');
                sb.Append(raw[i] == '_' ? ' ' : raw[i]);
            }
            return sb.ToString();
        }
    }
}
