using System;
using System.Collections.Generic;
using HarmonyLib;
using IdleX.Menu;
using Player.Inventory;
using Databases;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX.Inventory
{
    /// <summary>Place new item after x slot</summary>
    internal static class NewItemPlacement
    {
        public const int MaxSlotSetting = 999;

        private static readonly List<Item> Pending = new List<Item>();
        private static bool _scheduled;
        private static int _logged;

        public static bool Enabled => Plugin.KeepInventoryLayout != null && Plugin.KeepInventoryLayout.Value;
        public static int AfterSlot => Mathf.Clamp(CharacterSlots.Get(CharacterSlots.CurrentCharacter()), 0, MaxSlotSetting);

        public static void Queue(Item item)
        {
            if (item == null) return;
            Pending.Add(item);
            if (_scheduled) return;
            _scheduled = true;
            PackMenuBehaviour.Defer(2, Process);
        }

        private static void Process()
        {
            _scheduled = false;
            var items = new List<Item>(Pending);
            Pending.Clear();

            try
            {
                if (!Enabled) return;
                var inv = Object.FindObjectOfType<PlayerInventory>();
                if (inv == null) return;

                var after = AfterSlot;
                if (after <= 0) return;

                foreach (var item in items)
                {
                    var holder = inv.FindItemSlot(item);
                    if (holder == null) continue;

                    var from = holder.Slot;
                    if (from >= after) continue;

                    var target = FindFreeSlotAtOrAfter(inv, after);
                    if (target < 0)
                    {
                        Log($"no free slot after slot {after}; '{item.Name}' stays in slot {from + 1}");
                        continue;
                    }

                    InventorySwap.Do(inv, from, target);
                    Log($"moved '{item.Name}' from slot {from + 1} to slot {target + 1}");
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Inventory] Couldn't place new items: " + e.Message);
            }
        }

        private static int FindFreeSlotAtOrAfter(PlayerInventory inv, int start)
        {
            var slots = inv.InventoryItems;
            if (slots == null) return -1;
            for (var i = start; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot == null) continue;
                if (slot.SlotType != InventorySlotType.EmptySlot || slot.Item != null) continue;
                return slot.Slot;
            }
            return -1;
        }

        private static void Log(string text)
        {
            if (_logged++ < 25) Plugin.Logger.LogInfo("[Inventory] " + text);
        }
    }

    [HarmonyPatch(typeof(PlayerInventory), nameof(PlayerInventory.AddItem))]
    internal static class InventoryAddItemPatch
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerInventory __instance, Item item, out bool __state)
        {
            __state = false;
            try
            {
                if (!NewItemPlacement.Enabled || item == null) return;
                __state = __instance.FindItemSlot(item) == null;
            }
            catch (Exception) { /* leave the game's behaviour alone */ }
        }

        [HarmonyPostfix]
        private static void Postfix(Item item, bool __state)
        {
            try { if (__state) NewItemPlacement.Queue(item); }
            catch (Exception) { }
        }
    }
}
