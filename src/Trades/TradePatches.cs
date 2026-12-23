using System;
using System.Collections.Generic;
using Client;
using HarmonyLib;
using IdleX.Patches;
using Popups;

namespace IdleX.Trades
{
    [HarmonyPatch(typeof(NetworkClient), nameof(NetworkClient.DeserializeMessage))]
    internal static class TradeIncomingPatch
    {
        [HarmonyPrefix]
        private static void Prefix(string data)
        {
            try { TradeTracker.OnIncoming(data); }
            catch (Exception e) { PatchUtil.Error(nameof(TradeIncomingPatch), e); }
        }
    }

    [HarmonyPatch(typeof(SendItemToPlayerPopup), nameof(SendItemToPlayerPopup.OnSendButtonPressed))]
    internal static class TradeSendPressedPatch
    {
        [HarmonyPrefix]
        private static void Prefix(SendItemToPlayerPopup __instance)
        {
            try
            {
                if (!TradeTracker.Enabled) return;

                var field = __instance._targetUsernameInputField;
                var target = (field != null ? field.text : null) ?? "";
                target = target.Trim();

                var items = new Dictionary<int, int>();
                var source = __instance._itemsToSend;
                if (source != null)
                    foreach (var kv in source) items[kv.Key] = kv.Value;

                if (items.Count == 1)
                {
                    var amount = __instance.ParseAmountField();
                    if (amount > 0) foreach (var key in new List<int>(items.Keys)) items[key] = amount;
                }

                TradeTracker.OnSendPressed(target, items);
            }
            catch (Exception e) { PatchUtil.Error(nameof(TradeSendPressedPatch), e); }
        }
    }
}
