using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IdleX.Patches;
using PlayerMarket;
using Popups;

namespace IdleX.Warnings
{

    [HarmonyPatch(typeof(InventoryItemInteractionPopup))]
    internal static class ItemPopupWarningPatch
    {
        private static readonly string[] Methods =
        {
            "SetupMaxAmount", "SetAmount", "SetAmountFieldText", "OnAmountInputFieldModified", "OnSliderValueChanged",
            "OnMaxButtonPressed", "OnIncrementButtonPressed", "OnDecrementButtonPressed", "OnInventoryUpdated",
            "SetupButtons", "SetupButtonTexts", "ShowSpecialInfo", "SetupCustomAction", "UpdateCustomActionText"
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            var found = new List<MethodBase>();
            foreach (var name in Methods)
            {
                try
                {
                    var method = AccessTools.Method(typeof(InventoryItemInteractionPopup), name);
                    if (method != null) found.Add(method);
                }
                catch (Exception) { }
            }
            return found;
        }

        [HarmonyPostfix]
        private static void Postfix(InventoryItemInteractionPopup __instance)
        {
            try { StackWarnings.Track(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ItemPopupWarningPatch), e); }
        }
    }

    [HarmonyPatch(typeof(SendItemToPlayerPopup), nameof(SendItemToPlayerPopup.Setup))]
    internal static class SendPopupWarningPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SendItemToPlayerPopup __instance)
        {
            try { StackWarnings.TrackSend(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(SendPopupWarningPatch), e); }
        }
    }

    [HarmonyPatch(typeof(PlayerMarketOffer), nameof(PlayerMarketOffer.Update))]
    internal static class MarketOfferWarningPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerMarketOffer __instance)
        {
            try { StackWarnings.UpdateOffer(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(MarketOfferWarningPatch), e); }
            try { IdleX.Market.SellAllButOne.Update(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(MarketOfferWarningPatch), e); }
        }
    }
}
