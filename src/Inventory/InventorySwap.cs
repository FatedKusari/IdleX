using System;
using Client;
using Network;
using Player.Inventory;

namespace IdleX.Inventory
{
    /// <summary>How a slot swap is kept.</summary>
    public enum SwapSyncMode
    {
        ServerMessage,
        GameDrop,
        LocalOnly
    }

    [HarmonyLib.HarmonyPatch(typeof(NetworkClient), nameof(NetworkClient.DeserializeMessage))]
    internal static class SwapReplyLogPatch
    {
        [HarmonyLib.HarmonyPrefix]
        private static void Prefix(string data)
        {
            try
            {
                if (data == null || InventorySwap.ReplyLogged >= 12) return;
                if (UnityEngine.Time.unscaledTime - InventorySwap.LastSendAt > 3f) return;
                if (data.IndexOf("nventory", StringComparison.Ordinal) < 0 && data.IndexOf("Swap", StringComparison.Ordinal) < 0) return;
                InventorySwap.ReplyLogged++;
                Plugin.Logger.LogInfo("[Inventory] server reply after swap: " + (data.Length > 300 ? data.Substring(0, 300) + "..." : data));
            }
            catch (Exception) { }
        }
    }

    internal static class InventorySwap
    {
        private static int _logged;
        internal static float LastSendAt = -100f;
        internal static int ReplyLogged;

        public static void Do(PlayerInventory inv, int from, int to)
        {
            var mode = Plugin.SwapSync != null ? Plugin.SwapSync.Value : SwapSyncMode.GameDrop;
            switch (mode)
            {
                case SwapSyncMode.LocalOnly:
                    inv.HandleItemSlotSwap(from, to);
                    break;

                case SwapSyncMode.GameDrop:
                {
                    var holder = inv.InventoryItems != null && from >= 0 && from < inv.InventoryItems.Length ? inv.InventoryItems[from] : null;
                    if (holder == null) { inv.HandleItemSlotSwap(from, to); Log("GameDrop: no slot object at " + (from + 1) + ", swapped on screen only"); break; }
                    holder.ProcessItemSlotSwap(from, to);
                    break;
                }

                default:
                    inv.HandleItemSlotSwap(from, to);
                    Send(from, to);
                    break;
            }
        }

        private static void Send(int from, int to)
        {
            try
            {
                var msg = new InventoryItemSwapMessage();
                msg.FromSlot = from;
                msg.ToSlot = to;
                if (_logged < 3) Log($"sending swap {from + 1} <-> {to + 1} (message type {msg.MsgType})");
                LastSendAt = UnityEngine.Time.unscaledTime;
                NetworkClient.SendData(msg);
            }
            catch (Exception ex)
            {
                Log("could not send swap to the server: " + ex.Message);
            }
        }

        private static void Log(string text)
        {
            if (_logged++ < 25) Plugin.Logger.LogInfo("[Inventory] " + text);
        }
    }
}
