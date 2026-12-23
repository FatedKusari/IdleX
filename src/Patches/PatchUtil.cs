using System;
using System.Collections.Generic;
using IdleX.Packs;
using Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Patches
{
    internal static class PatchUtil
    {
        private static readonly HashSet<string> Reported = new HashSet<string>();

        public static void Error(string patch, Exception e)
        {
            if (Reported.Add(patch)) Plugin.Logger.LogError($"[{patch}] {e}");
        }

        private static readonly HashSet<string> Unmatched = new HashSet<string>();

        public static void SkinCombatIconByName(Image image, string where, bool logUnmatched = true)
        {
            var pack = PackManager.Current;
            if (pack == null || image == null) return;

            var current = image.sprite;
            if (current == null) return;

            var name = current.name;
            if (string.IsNullOrEmpty(name) || name.IndexOf('/') >= 0) return; // '/' = already one of ours

            var sprite = pack.GetCombatSpriteByName(name);
            if (sprite != null)
            {
                image.sprite = sprite;
            }
            else if (logUnmatched && Unmatched.Count < 40 && Unmatched.Add(where + ":" + name))
            {
                Plugin.Logger.LogInfo($"[Icons] {where}: no pack icon for sprite '{name}'");
            }
        }

        private static readonly HashSet<string> Dumped = new HashSet<string>();

        public static void SkinAllIcons(Component root, string where)
        {
            if (root == null) return;

            var pack = PackManager.Current;
            var images = root.GetComponentsInChildren<Image>(true);
            var names = new List<string>();

            for (var i = 0; i < images.Length; i++)
            {
                var image = images[i];
                if (image == null || image.sprite == null) continue;

                var name = image.sprite.name;
                if (!string.IsNullOrEmpty(name) && names.Count < 60 && !names.Contains(name)) names.Add(name);
                if (pack != null) SkinCombatIconByName(image, where, false);
            }

            if (Dumped.Add(where))
                Plugin.Logger.LogInfo($"[Icons] {where}: sprites on this page: {string.Join(", ", names)}");
        }

        public static Sprite ResolveEnemySprite(JobTask task)
        {
            var pack = PackManager.Current;
            if (pack == null || task == null) return null;

            return ResolveCombatSprite(task) ?? pack.GetCombatSpriteByName(task.Name);
        }

        public static Image FindImage(GameObject go)
        {
            if (go == null) return null;
            var image = go.GetComponent<Image>();
            return image != null ? image : go.GetComponentInChildren<Image>(true);
        }

        public static void Apply(GameObject go, Sprite sprite)
        {
            if (sprite == null) return;
            var image = FindImage(go);
            if (image != null) image.sprite = sprite;
        }

        public static Sprite ResolveCombatSprite(JobTask task)
        {
            var pack = PackManager.Current;
            if (pack == null || task == null) return null;

            var name = task.Name;
            var category = task.IdentifiableType;

            if (string.IsNullOrEmpty(category) &&
                (name == "malignant_spider" || name == "skeleton_warrior" || name == "otherworldly_golem"))
                category = "clan_boss";

            if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(name)) return null;
            return pack.GetCombatSprite(category, name);
        }
    }
}
