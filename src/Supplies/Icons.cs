using System.Collections.Generic;
using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using UnityEngine;

namespace IdleX.Supplies
{
    internal static class Icons
    {
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();
        private static Dictionary<PotionType, Item> _potionItems;

        public static void Clear() => Cache.Clear();

        public static Sprite Get(Item item)
        {
            if (item == null) return null;
            if (Cache.TryGetValue(item.ItemId, out var cached) && cached != null) return cached;

            Sprite sprite = null;
            if (Cache.Count < 3) Plugin.Logger.LogInfo($"[Supplies][icons] LoadSpriteFromResources {item.Name}");
            try { sprite = item.LoadSpriteFromResources(); }
            catch (System.Exception ex) { Plugin.Logger.LogWarning($"[Supplies] No icon for {item.Name}: {ex.Message}"); }

            Cache[item.ItemId] = sprite;
            if (Cache.Count <= 3) Plugin.Logger.LogInfo($"[Supplies][icons] loaded sprite for {item.Name}: {(sprite != null ? "ok" : "null")}");
            return sprite;
        }

        public static Sprite ForPotion(PotionType type)
        {
            if (_potionItems == null)
            {
                _potionItems = new Dictionary<PotionType, Item>();
                try
                {
                    foreach (var kv in ItemDatabase.ItemList)
                    {
                        var it = kv.Value;
                        if (it == null || it.Category != ItemCategory.Potions || it.PotionType == PotionType.None) continue;
                        if (!_potionItems.ContainsKey(it.PotionType)) _potionItems[it.PotionType] = it;
                    }
                }
                catch (System.Exception ex) { Plugin.Logger.LogWarning($"[Supplies] Couldn't index potion icons: {ex.Message}"); }
            }
            return _potionItems.TryGetValue(type, out var item) ? Get(item) : null;
        }

        private static int _traceLeft = 3;

        private static void Trace(string step)
        {
            if (_traceLeft > 0) Plugin.Logger.LogInfo($"[Supplies][icons] {step}");
        }

        public static void Draw(Rect rect, Sprite sprite)
        {
            if (sprite == null) return;
            Trace("get sprite.texture");
            var tex = sprite.texture;
            if (tex == null) return;
            Trace("texture ok");

            var r = sprite.textureRect;
            if (r.width <= 0f || r.height <= 0f) return;

            var scale = Mathf.Min(rect.width / r.width, rect.height / r.height);
            var w = r.width * scale;
            var h = r.height * scale;
            var dst = new Rect(rect.x + (rect.width - w) / 2f, rect.y + (rect.height - h) / 2f, w, h);

            var atlas = new Rect(-r.x * scale, -(tex.height - r.yMax) * scale, tex.width * scale, tex.height * scale);

            Trace($"BeginGroup {dst}");
            GUI.BeginGroup(dst);
            Trace($"DrawTexture {atlas}");
            GUI.DrawTexture(atlas, tex);
            Trace("EndGroup");
            GUI.EndGroup();
            Trace("draw done");
            if (_traceLeft > 0) _traceLeft--;
        }

        public static string Short(long n)
        {
            if (n >= 1_000_000_000) return (n / 1_000_000_000d).ToString("0.#") + "B";
            if (n >= 1_000_000) return (n / 1_000_000d).ToString("0.#") + "M";
            if (n >= 10_000) return (n / 1_000d).ToString("0.#") + "K";
            return n.ToString("N0");
        }
    }
}
