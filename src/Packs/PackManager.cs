using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace IdleX.Packs
{
    internal static class PackManager
    {
        // Same file name the original Idle Plus used, plus a couple of friendlier aliases.
        private static readonly string[] MetaFileNames = { "texturepack.txt", "resourcepack.txt", "pack.txt" };

        public static readonly List<ResourcePack> Packs = new List<ResourcePack>();
        public static ResourcePack Current { get; private set; }
        public static string PacksFolder { get; private set; }
        public static event Action Changed;

        private static string _legacyFolder;

        public static void Init()
        {
            var pluginPath = BepInEx.Paths.PluginPath;
            PacksFolder = Path.Combine(pluginPath, "IdleX", "resourcepacks");
            Directory.CreateDirectory(PacksFolder);

            var legacy = Path.Combine(pluginPath, "IdlePlus", "texturepacks");
            if (Directory.Exists(legacy)) _legacyFolder = legacy;

            WriteReadme();

            Rescan();

            var saved = Plugin.SelectedPack.Value;
            if (!string.IsNullOrEmpty(saved))
            {
                var pack = Packs.Find(p => p.Meta.Name == saved);
                if (pack == null) Plugin.Logger.LogWarning($"Saved resource pack '{saved}' was not found.");
                else Select(pack, false);
            }
        }

        private static void WriteReadme()
        {
            var nl = Environment.NewLine;
            var text =
                "IdleX - resource packs" + nl +
                "================================" + nl + nl +
                "Put each pack in this folder, either as a folder or as a .zip file." + nl + nl +
                "Every pack needs a texturepack.txt in its top folder, containing:" + nl + nl +
                "    name=<packname>" + nl +
                "    author=<author>" + nl +
                "    pack-version=1" + nl + nl +
                "Optional lines:" + nl +
                "    description=<a short description>" + nl +
                "    filter=bilinear        (smooth scaling; the default is crisp pixels)" + nl + nl +
                "Pick the pack in the game: Settings > IdleX > Resource Packs." + nl + nl +
                "Which files a pack can contain - every item, enemy, background, badge and UI sprite name, and where each file goes -" + nl +
                "is listed in " + AssetList.FileName + " (created when you open the IdleX settings; press \"Asset list\" there to refresh it)." + nl +
                "Tip: turn on \"Show internal item names\" in the same settings to see the file name for any item in the game." + nl + nl +
                "Everything else the game draws (skill icons, the gold coin, chest tabs, slot icons, buttons ...) is replaced by the picture's own name:" + nl +
                "ui/<sprite_name>.png. The names are in the UI SPRITES section of " + AssetList.FileName + "." + nl;

            try
            {
                var path = Path.Combine(PacksFolder, "README.txt");
                if (!File.Exists(path) || File.ReadAllText(path) != text) File.WriteAllText(path, text);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Couldn't write the packs README: " + e.Message);
            }
        }

        public static void Rescan()
        {
            var previousPath = Current?.Path;
            Current?.Deactivate();
            Packs.Clear();

            ScanFolder(PacksFolder);
            if (_legacyFolder != null) ScanFolder(_legacyFolder);

            Packs.Sort((a, b) => string.Compare(a.Meta.Name, b.Meta.Name, StringComparison.OrdinalIgnoreCase));

            Current = previousPath == null ? null : Packs.Find(p => p.Path == previousPath);
            Current?.Activate();
        }

        public static void Select(ResourcePack pack, bool save = true)
        {
            if (ReferenceEquals(Current, pack)) return;

            Current?.Deactivate();
            Current = pack;
            Current?.Activate();

            if (save) Plugin.SelectedPack.Value = pack == null ? "" : pack.Meta.Name;
            Plugin.Logger.LogInfo(pack == null ? "Resource pack: none" : $"Resource pack: {pack.Meta.Name} by {pack.Meta.Author}");

            Changed?.Invoke();
        }

        private static void ScanFolder(string root)
        {
            foreach (var dir in Directory.GetDirectories(root))
            {
                var d = dir;
                var pack = TryLoad(d, () => new FolderSource(d));
                if (pack != null) Add(pack);
            }

            foreach (var file in Directory.GetFiles(root, "*.zip"))
            {
                string prefix;
                try
                {
                    using (var zip = ZipFile.OpenRead(file)) prefix = FindZipPrefix(zip);
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"Couldn't open {Path.GetFileName(file)}: {e.Message}");
                    continue;
                }
                if (prefix == null) continue;

                var f = file;
                var p = prefix;
                var pack = TryLoad(f, () => new ZipSource(f, p));
                if (pack != null) Add(pack);
            }
        }

        private static void Add(ResourcePack pack)
        {
            var baseName = pack.Meta.Name;
            var name = baseName;
            for (var i = 2; Packs.Exists(p => p.Meta.Name == name); i++) name = $"{baseName} ({i})";
            pack.Meta.Name = name;
            Packs.Add(pack);
        }

        private static ResourcePack TryLoad(string path, Func<IPackSource> open)
        {
            try
            {
                using (var source = open())
                {
                    foreach (var metaFile in MetaFileNames)
                    {
                        var bytes = source.Read(metaFile);
                        if (bytes == null) continue;

                        var meta = PackMeta.Parse(Encoding.UTF8.GetString(bytes), out var error);
                        if (meta == null)
                        {
                            Plugin.Logger.LogWarning($"Skipping pack '{Path.GetFileName(path)}': {error}");
                            return null;
                        }
                        return new ResourcePack(path, meta, open);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"Failed to read pack '{Path.GetFileName(path)}': {e.Message}");
            }
            return null;
        }

        private static string FindZipPrefix(ZipArchive zip)
        {
            string nested = null;
            foreach (var entry in zip.Entries)
            {
                var name = ZipSource.Normalize(entry.FullName);
                foreach (var metaFile in MetaFileNames)
                {
                    if (name == metaFile) return "";
                    var slash = name.IndexOf('/');
                    if (slash > 0 && name.Substring(slash + 1) == metaFile && nested == null)
                        nested = name.Substring(0, slash + 1);
                }
            }
            return nested;
        }
    }
}
