using System;
using System.Collections.Generic;
using HarmonyLib;
using IdleX.Packs;
using UI;
using UnityEngine;

namespace IdleX.Patches
{

    [HarmonyPatch(typeof(GameBackgroundManager), nameof(GameBackgroundManager.SetBackground))]
    internal static class GameBackgroundSetPatch
    {
        [HarmonyPostfix]
        private static void Postfix() => IdleX.Features.PageBackgrounds.NotifyBackgroundChanged();
    }

    [HarmonyPatch(typeof(GameBackgroundManager), nameof(GameBackgroundManager.Awake))]
    internal static class GameBackgroundManagerPatch
    {
        private static GameBackgroundManager _instance;
        private static readonly Dictionary<BackgroundType, Sprite> Originals = new Dictionary<BackgroundType, Sprite>();

        [HarmonyPostfix]
        private static void Postfix(GameBackgroundManager __instance)
        {
            try
            {
                _instance = __instance;

                Originals.Clear();
                var keys = new List<BackgroundType>();
                foreach (var key in __instance._backgroundSpritesByType.Keys) keys.Add(key);
                foreach (var key in keys) Originals[key] = __instance._backgroundSpritesByType[key];

                Apply(false);
            }
            catch (Exception e) { PatchUtil.Error(nameof(GameBackgroundManagerPatch), e); }
        }

        private static string PackNameFor(BackgroundType type)
        {
            if ((type & BackgroundType.BossFights) != 0) return "boss_fight";
            if ((type & BackgroundType.Raids) != 0) return "raid";
            if ((type & BackgroundType.Minigame) != 0) return "minigame";
            return "default"; // Lobby / Loading / Game
        }

        public static void Apply(bool refreshVisible)
        {
            try
            {
                var manager = _instance;
                if (manager == null) return;

                var pack = PackManager.Current;
                BackgroundType changed = 0;

                foreach (var entry in Originals)
                {
                    var target = entry.Value;
                    var custom = pack?.GetBackgroundSprite(PackNameFor(entry.Key));
                    if (custom != null) target = custom;

                    if (manager._backgroundSpritesByType[entry.Key] == target) continue;
                    manager._backgroundSpritesByType[entry.Key] = target;
                    changed |= entry.Key;
                }

                if (refreshVisible && changed != 0) Refresh(manager, changed);
                IdleX.Features.PageBackgrounds.Invalidate();
            }
            catch (Exception e) { PatchUtil.Error(nameof(GameBackgroundManagerPatch) + ".Apply", e); }
        }

        private static void Refresh(GameBackgroundManager manager, BackgroundType changed)
        {
            var active = manager.ActiveBackground;
            if (active == null) return;

            var previous = active.Type;
            if ((previous & changed) == 0) return;

            manager.SetBackground(previous == BackgroundType.Raids ? BackgroundType.Game : BackgroundType.Raids);
            manager.SetBackground(previous);
        }
    }
}
