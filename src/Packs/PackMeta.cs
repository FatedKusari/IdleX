using System;

namespace IdleX.Packs
{
    internal sealed class PackMeta
    {
        /// <summary>Same pack format as the original Idle Plus, so existing packs keep working.</summary>
        public const int SupportedPackVersion = 1;

        public string Name;
        public string Author = "Unknown";
        public string Description = "";
        public int PackVersion = -1;
        public bool Smooth;

        public static PackMeta Parse(string text, out string error)
        {
            error = null;
            var meta = new PackMeta();

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF').Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                var eq = line.IndexOf('=');
                if (eq <= 0) continue;

                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var value = line.Substring(eq + 1).Trim();

                switch (key)
                {
                    case "name": meta.Name = value; break;
                    case "author": meta.Author = value; break;
                    case "description": meta.Description = value; break;
                    case "pack-version":
                        if (int.TryParse(value, out var v)) meta.PackVersion = v;
                        break;
                    case "filter":
                        meta.Smooth = value.Equals("bilinear", StringComparison.OrdinalIgnoreCase)
                                      || value.Equals("smooth", StringComparison.OrdinalIgnoreCase);
                        break;
                }
            }

            if (string.IsNullOrEmpty(meta.Name)) { error = "missing 'name='"; return null; }
            if (meta.PackVersion == -1) { error = "missing 'pack-version='"; return null; }
            if (meta.PackVersion != SupportedPackVersion)
            {
                error = $"pack-version {meta.PackVersion} not supported (expected {SupportedPackVersion})";
                return null;
            }
            return meta;
        }
    }
}
