using System;
using System.Collections.Generic;
using Databases;
using HarmonyLib;
using IdleMMOServer.Scripts.Shared.Wardrobe;
using IdleX.Packs;
using UnityEngine;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(CosmeticAssets), nameof(CosmeticAssets.GetWardrobeSprite))]
    internal static class WardrobeSpritePatch
    {
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();

        [HarmonyPrefix]
        private static bool Prefix(int cosmeticId, ref Sprite __result)
        {
            try
            {
                var pack = PackManager.Current;
                if (pack == null) return true;

                var name = NameOf(cosmeticId);
                if (string.IsNullOrEmpty(name)) return true;

                var sprite = pack.GetWardrobeSprite(name);
                if (sprite == null) return true;

                __result = sprite;
                return false;
            }
            catch (Exception e)
            {
                PatchUtil.Error(nameof(WardrobeSpritePatch), e);
                return true;
            }
        }

        internal static string NameOf(int cosmeticId)
        {
            if (Names.TryGetValue(cosmeticId, out var cached)) return cached;

            string name = null;
            try
            {
                if (WardrobeCatalog.TryGet(cosmeticId, out var cosmetic) && cosmetic != null)
                {
                    foreach (var id in new[] { cosmetic.ItemId, cosmetic.PrizeItemId })
                    {
                        if (id <= 0) continue;
                        if (ItemDatabase.ItemList.TryGetValue(id, out var item) && item != null && !string.IsNullOrEmpty(item.Name))
                        {
                            name = item.Name;
                            break;
                        }
                    }
                }
            }
            catch (Exception) { }

            if (name != null) Names[cosmeticId] = name;
            return name;
        }
    }
}
