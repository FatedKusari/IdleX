using System;
using HarmonyLib;
using IdleX.Trades;
using Popups;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(ItemWithdrawalPopup), nameof(ItemWithdrawalPopup.OnEnable))]
    internal static class CollectionBoxEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ItemWithdrawalPopup __instance)
        {
            try { CollectionBoxTab.OnOpened(__instance); }
            catch (Exception e) { PatchUtil.Error("CollectionBoxEnable", e); }
        }
    }
}
