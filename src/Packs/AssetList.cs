using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Databases;
using IdleMMOServer.Scripts.Shared.Wardrobe;
using IdleX.Features;
using IdleX.Patches;
using TMPro;
using UnityEngine;
using Utils;

namespace IdleX.Packs
{
    internal static class AssetList
    {
        public const string FileName = "asset-names.txt";

        public static bool ShowRealNames { get; private set; }

        private static bool _checked;

        public static string FilePath => Path.Combine(PackManager.PacksFolder, FileName);

        public static void EnsureExists()
        {
            if (_checked) return;
            _checked = true;
            try
            {
                if (!File.Exists(FilePath) || !File.ReadAllText(FilePath).Contains("UI SPRITES")) Export();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[AssetList] " + e.Message);
            }
        }

        public static string Export()
        {
            ShowRealNames = true;
            try
            {
                var text = Build();
                Directory.CreateDirectory(PackManager.PacksFolder);
                File.WriteAllText(FilePath, text, new UTF8Encoding(false));
                return FilePath;
            }
            finally
            {
                ShowRealNames = false;
            }
        }

        private static string Build()
        {
            var sb = new StringBuilder();
            sb.AppendLine("IdleX - asset names");
            sb.AppendLine("Generated " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " from the game's own data.");
            sb.AppendLine();
            sb.AppendLine("Everything is optional: anything a pack doesn't have keeps the game's own art. PNG files only.");
            sb.AppendLine("File names are not case sensitive. Paths below are relative to the pack folder (or the top of the .zip).");
            sb.AppendLine();

            AppendItems(sb);
            AppendWardrobe(sb);
            AppendEnemies(sb);
            AppendBackgrounds(sb);
            AppendUiSprites(sb);
            AppendMisc(sb);
            AppendBadges(sb);
            return sb.ToString();
        }


        private static void AppendItems(StringBuilder sb)
        {
            Section(sb, "ITEMS", "items/<internal_name>.png   (icons in the inventory, chat, shops, loot ...)");

            var rows = new List<string[]>();
            try
            {
                foreach (var item in ItemDatabase.ItemList.Values)
                {
                    if (item == null) continue;
                    string display;
                    try { display = item.GetLocalizedName(true, false); }
                    catch { display = ""; }
                    rows.Add(new[] { item.Name ?? "", display ?? "", item.ItemId.ToString() });
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("(couldn't read the item list: " + e.Message + ")");
                return;
            }

            rows.Sort((a, b) => string.Compare(a[0], b[0], StringComparison.OrdinalIgnoreCase));
            sb.AppendLine($"{rows.Count} items.  Format: internal_name  |  display name  |  id");
            sb.AppendLine();
            foreach (var row in rows) sb.AppendLine($"{row[0]}  |  {row[1]}  |  {row[2]}");
            sb.AppendLine();
        }


        private static void AppendWardrobe(StringBuilder sb)
        {
            Section(sb, "WARDROBE COSMETICS",
                "wardrobe/<internal_name>.png   (the wardrobe screen, the hat worn on the equipment slot, other players' profiles)");
            sb.AppendLine("Without a wardrobe/ file the pack's items/<internal_name>.png is used. The cosmetic's tooltip icon is the item's");
            sb.AppendLine("own icon: items/<internal_name>.png (also listed under ITEMS above).");
            sb.AppendLine();

            var rows = new List<string>();
            try
            {
                foreach (var cosmetic in WardrobeCatalog.ById.Values)
                {
                    if (cosmetic == null) continue;
                    var name = WardrobeSpritePatch.NameOf(cosmetic.Id);
                    if (string.IsNullOrEmpty(name)) continue;
                    rows.Add($"{name}  |  slot {cosmetic.Slot}  |  cosmetic id {cosmetic.Id}");
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("(couldn't read the wardrobe list: " + e.Message + ")");
                sb.AppendLine();
                return;
            }

            rows.Sort(StringComparer.OrdinalIgnoreCase);
            sb.AppendLine($"{rows.Count} cosmetics.  Format: internal_name  |  slot  |  id");
            sb.AppendLine();
            foreach (var row in rows) sb.AppendLine(row);
            sb.AppendLine();
        }


        private static void AppendEnemies(StringBuilder sb)
        {
            Section(sb, "ENEMIES AND SPIRITS",
                "tasks/combat/<folder>/<name>.png   (combat lists, in battle, task queue, quests, profile, invocation, raids)");
            sb.AppendLine("The <folder> is the group the game puts the enemy in (listed below). Raid enemies use the same files:");
            sb.AppendLine("they are found by name, in their own folder or any other folder under tasks/combat/ (e.g. tasks/combat/raids/zombie.png).");
            sb.AppendLine();

            var groups = new SortedDictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var tasks = TaskDatabase.Tasks;
                foreach (var type in tasks.Keys)
                {
                    foreach (var task in tasks[type].Values)
                    {
                        if (task == null) continue;
                        var folder = task.IdentifiableType;
                        if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(task.Name)) continue;

                        if (!groups.TryGetValue(folder, out var list)) groups[folder] = list = new List<string>();
                        list.Add($"{task.Name}.png   (level {task.LevelRequirement}, {task.TaskCategory})");
                    }
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("(couldn't read the task list: " + e.Message + ")");
            }

            if (!groups.ContainsKey("clan_boss"))
            {
                groups["clan_boss"] = new List<string>
                {
                    "malignant_spider.png", "skeleton_warrior.png", "otherworldly_golem.png"
                };
            }

            foreach (var group in groups)
            {
                group.Value.Sort(StringComparer.OrdinalIgnoreCase);
                sb.AppendLine($"[tasks/combat/{group.Key}/]  ({group.Value.Count})");
                foreach (var line in group.Value) sb.AppendLine("  " + line);
                sb.AppendLine();
            }
        }


        private static void AppendBackgrounds(StringBuilder sb)
        {
            Section(sb, "BACKGROUNDS", "misc/background/<name>.png");

            sb.AppendLine("Normal screens:");
            sb.AppendLine("  default.png      the normal background (also the fallback for any page without its own image)");
            sb.AppendLine("  minigame.png     minigames");
            sb.AppendLine("  raid.png         inside a raid");
            sb.AppendLine("  boss_fight.png   boss fights");
            sb.AppendLine();
            sb.AppendLine("A different background per page (used while that page is open on the game screens):");
            foreach (var page in PageBackgrounds.KnownPages) sb.AppendLine("  " + page + ".png");
            sb.AppendLine();
            sb.AppendLine("Group fallbacks, used when a page has no image of its own:");
            sb.AppendLine("  skilling.png     all skill pages");
            sb.AppendLine("  combat.png       combat and exterminating");
            sb.AppendLine("  market.png       local and player market");
            sb.AppendLine();
            sb.AppendLine("Order: the page's own image, then its group image, then default.png, then the game's own background.");
            sb.AppendLine();
        }


        private static void AppendUiSprites(StringBuilder sb)
        {
            Section(sb, "UI SPRITES (skill icons, gold, chests, slot icons, buttons, frames ...)",
                "ui/<sprite_name>.png   (a sub-folder inside ui/ is fine, only the file name counts)");
            sb.AppendLine("Any picture the game draws from a sprite of that name is replaced, everywhere it is used.");
            sb.AppendLine("Items and enemies have their own sections above and are left out here. Pictures that stretch (frames, buttons)");
            sb.AppendLine("are stretched as a whole. These are the sprites the game has loaded right now: open more screens in the game");
            sb.AppendLine("(skills, market, clan, shops ...) and press \"Asset list\" again to add the ones that are still missing.");
            sb.AppendLine();

            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var item in ItemDatabase.ItemList.Values)
                    if (item != null && !string.IsNullOrEmpty(item.Name)) skip.Add(item.Name);
            }
            catch { }
            try
            {
                var tasks = TaskDatabase.Tasks;
                foreach (var type in tasks.Keys)
                    foreach (var task in tasks[type].Values)
                        if (task != null && !string.IsNullOrEmpty(task.Name)) skip.Add(task.Name);
            }
            catch { }

            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var sprites = Resources.FindObjectsOfTypeAll<Sprite>();
                foreach (var sprite in sprites)
                {
                    if (sprite == null) continue;
                    var name = sprite.name;
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.EndsWith("(Clone)", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 7);
                    name = name.Trim();
                    if (name.Length == 0 || name.IndexOf('/') >= 0 || skip.Contains(name)) continue;   // '/' = one of our own
                    names.Add(name);
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("(couldn't read the sprites: " + e.Message + ")");
            }

            sb.AppendLine($"{names.Count} sprites.");
            sb.AppendLine();
            foreach (var name in names) sb.AppendLine("  " + name + ".png");
            sb.AppendLine();
        }


        private static void AppendMisc(StringBuilder sb)
        {
            Section(sb, "MISC ICONS", "misc/<name>.png   (clan member list and chat badges)");
            sb.AppendLine("  ironman_icon.png");
            sb.AppendLine("  group_ironman_icon.png");
            sb.AppendLine("  premium_icon.png");
            sb.AppendLine("  gilded_icon.png");
            sb.AppendLine();
        }

        private static void AppendBadges(StringBuilder sb)
        {
            Section(sb, "CHAT BADGES BY NAME", "misc/badges/<sprite_name>.png   (optional: replace any single chat badge)");
            try
            {
                var asset = InlineSpriteBadges.Asset;
                var characters = asset != null ? asset.spriteCharacterTable : null;
                if (characters == null || characters.Count == 0)
                {
                    sb.AppendLine("(not available yet - open the game's chat once, then press \"Asset list\" again)");
                }
                else
                {
                    for (var i = 0; i < characters.Count; i++)
                        if (characters[i] != null) sb.AppendLine("  " + characters[i].name + ".png");
                }
            }
            catch (Exception e)
            {
                sb.AppendLine("(couldn't read the badge sprites: " + e.Message + ")");
            }
            sb.AppendLine();
        }

        private static void Section(StringBuilder sb, string title, string path)
        {
            sb.AppendLine(new string('=', 78));
            sb.AppendLine(title);
            sb.AppendLine("Goes at: " + path);
            sb.AppendLine(new string('=', 78));
        }
    }
}
