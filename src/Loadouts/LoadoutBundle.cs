using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace IdleX.Loadouts
{
    public sealed class BundleItem
    {
        public int id { get; set; }
        public string name { get; set; } = "";
    }

    public sealed class CombatEntry
    {
        public string name { get; set; } = "";
        public List<BundleItem> items { get; set; } = new List<BundleItem>();
        public List<int> enemyTaskIds { get; set; } = new List<int>();   // enemies this loadout was assigned to
    }

    public sealed class SkillEntry
    {
        public int slot { get; set; }
        public string name { get; set; } = "";
        public List<BundleItem> items { get; set; } = new List<BundleItem>();
        public string capturedUtc { get; set; } = "";
    }

    public sealed class LoadoutBundle
    {
        public string format { get; set; } = BundleStore.FormatName;
        public int version { get; set; } = BundleStore.CurrentVersion;
        public string exportedUtc { get; set; } = "";
        public string note { get; set; } = "";
        public List<CombatEntry> combat { get; set; } = new List<CombatEntry>();
        public List<SkillEntry> skill { get; set; } = new List<SkillEntry>();
    }

    public static class BundleStore
    {
        public const string FormatName = "IC-LoadoutBundle";
        public const int CurrentVersion = 2;
        public const string ShareCodePrefix = "ICBUNDLE:";

        // Limits so a hand-edited / hostile file can't do anything silly.
        private const int MaxLoadouts = 100;
        private const int MaxItemsPerLoadout = 40;
        private const int MaxNameLength = 40;
        private const int MaxTaskIds = 200;
        private const int MaxBytes = 2_000_000;

        private static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions { WriteIndented = true };
        private static readonly JsonSerializerOptions Compact = new JsonSerializerOptions { WriteIndented = false };

        private static string _root;

        public static string RootDir => _root ??= LoadoutsFeature.DataFolder;
        public static string ExportDir => Path.Combine(RootDir, "Exports");
        public static string ImportDir => Path.Combine(RootDir, "Imports");

        public static string LegacyDir => Path.Combine(BepInEx.Paths.ConfigPath, "LoadoutTools");

        public static string Save(LoadoutBundle bundle, string fileName)
        {
            Directory.CreateDirectory(ExportDir);
            var path = Path.Combine(ExportDir, SafeFileName(fileName) + ".icloadouts.json");
            File.WriteAllText(path, JsonSerializer.Serialize(bundle, Pretty));
            return path;
        }

        public static List<string> ListImportFiles()
        {
            Directory.CreateDirectory(ImportDir);
            return Directory.GetFiles(ImportDir, "*.json")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .ToList();
        }

        public static LoadoutBundle LoadFile(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists) throw new FileNotFoundException("File not found.", path);
            if (info.Length > MaxBytes) throw new InvalidDataException("File is too large to be a loadout bundle.");
            return Parse(File.ReadAllText(path));
        }

        public static LoadoutBundle Parse(string json)
        {
            LoadoutBundle bundle;
            try { bundle = JsonSerializer.Deserialize<LoadoutBundle>(json); }
            catch (JsonException ex) { throw new InvalidDataException("Not valid JSON: " + ex.Message); }

            if (bundle == null || bundle.format != FormatName)
                throw new InvalidDataException("This isn't an IC loadout bundle.");
            if (bundle.version > CurrentVersion)
                throw new InvalidDataException($"Bundle is version {bundle.version}; this build only understands up to {CurrentVersion}. Update the mod.");

            return Sanitize(bundle);
        }

        public static string ToShareCode(LoadoutBundle bundle, bool stripNames = false)
        {
            if (stripNames) bundle = WithoutItemNames(bundle);
            var raw = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(bundle, Compact));
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                gz.Write(raw, 0, raw.Length);
            return ShareCodePrefix + Convert.ToBase64String(ms.ToArray());
        }

        public static bool TryFromShareCode(string code, out LoadoutBundle bundle, out string error)
        {
            bundle = null; error = null;
            try
            {
                code = new string((code ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
                if (!code.StartsWith(ShareCodePrefix)) { error = "Clipboard doesn't contain an ICBUNDLE: share code."; return false; }

                var bytes = Convert.FromBase64String(code.Substring(ShareCodePrefix.Length));
                using var input = new MemoryStream(bytes);
                using var gz = new GZipStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                var buffer = new byte[8192];
                long total = 0; int n;
                while ((n = gz.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += n;
                    if (total > MaxBytes) { error = "Share code is too large."; return false; }
                    output.Write(buffer, 0, n);
                }
                bundle = Parse(Encoding.UTF8.GetString(output.ToArray()));
                return true;
            }
            catch (Exception ex)
            {
                error = "Couldn't read share code: " + ex.Message;
                return false;
            }
        }

        private static LoadoutBundle WithoutItemNames(LoadoutBundle b)
        {
            var copy = new LoadoutBundle { exportedUtc = b.exportedUtc, note = b.note };
            foreach (var e in b.combat)
                copy.combat.Add(new CombatEntry { name = e.name, enemyTaskIds = e.enemyTaskIds, items = e.items.Select(i => new BundleItem { id = i.id }).ToList() });
            foreach (var e in b.skill)
                copy.skill.Add(new SkillEntry { slot = e.slot, name = e.name, capturedUtc = "", items = e.items.Select(i => new BundleItem { id = i.id }).ToList() });
            return copy;
        }

        private static LoadoutBundle Sanitize(LoadoutBundle b)
        {
            b.note = Clean(b.note, 200);
            b.exportedUtc = Clean(b.exportedUtc, 40);
            b.combat = (b.combat ?? new List<CombatEntry>()).Where(e => e != null).Take(MaxLoadouts).ToList();
            b.skill = (b.skill ?? new List<SkillEntry>()).Where(e => e != null).Take(MaxLoadouts).ToList();

            foreach (var e in b.combat)
            {
                e.name = Clean(e.name, MaxNameLength);
                e.items = CleanItems(e.items);
                e.enemyTaskIds = (e.enemyTaskIds ?? new List<int>()).Where(i => i > 0).Distinct().Take(MaxTaskIds).ToList();
            }
            foreach (var e in b.skill)
            {
                e.name = Clean(e.name, MaxNameLength);
                e.items = CleanItems(e.items);
                e.capturedUtc = Clean(e.capturedUtc, 40);
            }
            return b;
        }

        private static List<BundleItem> CleanItems(List<BundleItem> items)
        {
            return (items ?? new List<BundleItem>())
                .Where(i => i != null && i.id > 0)
                .GroupBy(i => i.id).Select(g => g.First())
                .Take(MaxItemsPerLoadout)
                .Select(i => new BundleItem { id = i.id, name = Clean(i.name, 60) })
                .ToList();
        }

        private static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = s.Where(c => !char.IsControl(c)).ToArray();
            var cleaned = new string(chars).Trim();
            return cleaned.Length > max ? cleaned.Substring(0, max) : cleaned;
        }

        private static string SafeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var safe = new string((name ?? "").Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return string.IsNullOrEmpty(safe) ? "Loadouts" : safe;
        }
    }
}
