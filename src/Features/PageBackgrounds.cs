using System;
using System.Collections.Generic;
using System.Text;
using IdleX.Packs;
using UI;
using UnityEngine;

namespace IdleX.Features
{
    /// <summary>Custom Game Backgrounds.</summary>
    internal static class PageBackgrounds
    {
        private const string PageCanvasPath = "GameCanvas/UISafeArea/PageCanvas";
        private const string TaskPagesName = "TaskPages";
        private const float SettleSeconds = 2.5f;

        private static readonly HashSet<string> Skilling = new HashSet<string>
        {
            "crafting", "plundering", "woodcutting", "fishing", "mining", "smelting", "smithing", "cooking",
            "enchanting", "foraging", "farming", "brewing", "carpentry", "agility", "invocation", "item_creation"
        };
        private static readonly HashSet<string> CombatPages = new HashSet<string> { "combat", "exterminating" };
        private static readonly HashSet<string> MarketPages = new HashSet<string> { "local_market", "player_market" };

        public static readonly string[] KnownPages =
        {
            "home", "inventory", "clan", "raids", "local_market", "player_market",
            "combat", "exterminating", "invocation",
            "woodcutting", "fishing", "mining", "smelting", "smithing", "cooking", "enchanting", "foraging",
            "farming", "brewing", "carpentry", "agility", "crafting", "plundering", "item_creation"
        };

        private static Transform _pageCanvas;
        private static string _lastKey;
        private static Sprite _applied;
        private static bool _force;
        private static int _frame;
        private static float _lastGameChange = -100f;
        private static readonly HashSet<string> Seen = new HashSet<string>();

        public static void Invalidate() => _force = true;
        public static void NotifyBackgroundChanged()
        {
            _lastGameChange = Time.unscaledTime;
            _force = true;
        }

        public static void Tick()
        {
            if (++_frame % 6 != 0) return;

            try
            {
                var manager = GameBackgroundManager.Instance;
                if (manager == null || manager._image == null) return;

                var pack = PackManager.Current;
                if (pack == null && _applied == null) return;

                var active = manager.ActiveBackground;
                var activeType = active != null ? active.Type : BackgroundType.Game;

                var key = activeType == BackgroundType.Game ? DetectPageKey() : null;
                var keyChanged = key != _lastKey;
                if (keyChanged) LogPage(key, pack);

                var settled = Time.unscaledTime - _lastGameChange > SettleSeconds;
                if (!keyChanged && !_force && !settled) return;

                var desired = pack == null ? null : Resolve(pack, key);
                _force = false;
                _lastKey = key;

                if (desired != null)
                {
                    if (manager._image.sprite != desired) manager._image.sprite = desired;
                    _applied = desired;
                }
                else if (_applied != null)
                {
                    var normal = NormalSpriteFor(manager, activeType);
                    if (normal != null) manager._image.sprite = normal;
                    _applied = null;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Backgrounds] " + e.Message);
            }
        }


        private static Sprite NormalSpriteFor(GameBackgroundManager manager, BackgroundType type)
        {
            var dictionary = manager._backgroundSpritesByType;
            if (dictionary == null) return null;

            foreach (var key in dictionary.Keys)
            {
                if ((key & type) != 0) return dictionary[key];
            }
            return null;
        }

        private static Sprite Resolve(ResourcePack pack, string key)
        {
            if (key == null) return null;

            var sprite = pack.GetBackgroundSprite(key);
            if (sprite == null && key == "guild") sprite = pack.GetBackgroundSprite("clan");
            if (sprite == null && key == "clan") sprite = pack.GetBackgroundSprite("guild");

            if (sprite == null)
            {
                string group = null;
                if (Skilling.Contains(key)) group = "skilling";
                else if (CombatPages.Contains(key)) group = "combat";
                else if (MarketPages.Contains(key)) group = "market";
                if (group != null) sprite = pack.GetBackgroundSprite(group);
            }
            return sprite;
        }

        private static string DetectPageKey()
        {
            if (_pageCanvas == null)
            {
                var found = GameObject.Find(PageCanvasPath);
                if (found == null) return null;
                _pageCanvas = found.transform;
            }

            for (var i = 0; i < _pageCanvas.childCount; i++)
            {
                var page = _pageCanvas.GetChild(i);
                if (!page.gameObject.activeSelf) continue;

                if (page.name != TaskPagesName) return KeyOf(page.name);

                for (var j = 0; j < page.childCount; j++)
                {
                    var skill = page.GetChild(j);
                    if (skill.gameObject.activeSelf) return KeyOf(skill.name);
                }
            }
            return null;
        }

        private static string KeyOf(string objectName)
        {
            var name = objectName;
            var dash = name.IndexOf(" - ", StringComparison.Ordinal);
            if (dash >= 0) name = name.Substring(dash + 3);
            if (name.EndsWith("Page", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 4);

            var sb = new StringBuilder();
            foreach (var c in name.Trim())
            {
                if (char.IsUpper(c) && sb.Length > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        private static void LogPage(string key, ResourcePack pack)
        {
            if (key == null || !Seen.Add(key) || Seen.Count > 60) return;
            var has = pack != null && Resolve(pack, key) != null;
            Plugin.Logger.LogInfo($"[Backgrounds] page '{key}' (pack image: {(has ? "yes" : "no")})");
        }
    }
}
