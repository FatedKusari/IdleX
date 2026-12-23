using System;
using Databases;
using HarmonyLib;
using IdleX.Packs;
using UnityEngine;

namespace IdleX.Patches
{
    /// <summary>Lets a pack override the icon of any item: items/&lt;item_name&gt;.png</summary>
    [HarmonyPatch(typeof(Item), nameof(Item.LoadSpriteFromResources))]
    internal static class ItemSpritePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Item __instance, ref Sprite __result)
        {
            try
            {
                var pack = PackManager.Current;
                if (pack == null) return true;

                var sprite = pack.GetItemSprite(__instance.Name);
                if (sprite == null) return true;

                __result = sprite;
                return false;
            }
            catch (Exception e)
            {
                PatchUtil.Error(nameof(ItemSpritePatch), e);
                return true;
            }
        }
    }
}
