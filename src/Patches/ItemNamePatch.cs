using System;
using Databases;
using HarmonyLib;
using IdleX.Packs;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(Item), nameof(Item.GetLocalizedName))]
    internal static class ItemLocalizedNamePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Item __instance, ref string __result) => ItemNames.Apply(__instance, ref __result);
    }

    [HarmonyPatch(typeof(Item), nameof(Item.GetLocalizedNameWithoutEnchantments))]
    internal static class ItemLocalizedNameNoEnchantsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Item __instance, ref string __result) => ItemNames.Apply(__instance, ref __result);
    }

    internal static class ItemNames
    {
        public static void Apply(Item item, ref string result)
        {
            try
            {
                if (!Plugin.InternalItemNames.Value || AssetList.ShowRealNames || item == null) return;

                var name = item.Name;
                if (!string.IsNullOrEmpty(name)) result = name;
            }
            catch (Exception e)
            {
                PatchUtil.Error(nameof(ItemNames), e);
            }
        }
    }
}
