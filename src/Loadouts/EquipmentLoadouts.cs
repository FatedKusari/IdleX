using System.Collections.Generic;
using System.Linq;
using System.Text;
using Databases;
using Equipment;
using IdleMMOServer.Scripts.Shared.Data.Items;
using Popups;
using UnityEngine;

namespace IdleX.Loadouts
{

    public static class EquipmentLoadouts
    {
        public static bool TryGetOwnLoadout(out Dictionary<string, int> slotsToItemIds)
        {
            slotsToItemIds = null;

            var equipment = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (equipment == null)
            {
                LoadoutsFeature.Logger.LogWarning("Couldn't find PlayerEquipment - are you in-game?");
                return false;
            }

            var equipped = equipment.GetEquippedItems;
            if (equipped == null)
            {
                LoadoutsFeature.Logger.LogWarning("PlayerEquipment.GetEquippedItems returned null.");
                return false;
            }

            var map = new Dictionary<string, int>();
            foreach (var kv in equipped)
            {
                if (kv.Value == null) continue;
                map[kv.Key.ToString()] = kv.Value.ItemId;
            }

            slotsToItemIds = map;
            return true;
        }


        public static bool TryGetViewedProfileLoadout(out string username, out Dictionary<string, int> slotsToItemIds)
        {
            username = null;
            slotsToItemIds = null;

            var popup = UnityEngine.Object.FindObjectOfType<PlayerProfilePopup>();
            if (popup == null)
            {
                LoadoutsFeature.Logger.LogWarning("No player profile popup is currently open.");
                return false;
            }

            var slots = popup._uiSlots;
            if (slots == null || slots.Length == 0)
            {
                LoadoutsFeature.Logger.LogWarning("Profile popup is open but its equipment slots aren't populated yet - wait a moment and try again.");
                return false;
            }

            var map = new Dictionary<string, int>();
            foreach (var slot in slots)
            {
                if (slot == null) continue;
                var item = slot.Item;
                if (item == null) continue;
                map[slot.Slot.ToString()] = item.ItemId;
            }

            username = popup._username;
            slotsToItemIds = map;
            return true;
        }

        public static bool EquipLoadout(Dictionary<string, int> slotsToItemIds)
        {
            var equipment = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (equipment == null)
            {
                LoadoutsFeature.Logger.LogWarning("Couldn't find PlayerEquipment - are you in-game?");
                return false;
            }

            var ids = new Il2CppSystem.Collections.Generic.List<int>();
            foreach (var itemId in slotsToItemIds.Values)
            {
                if (itemId > 0) ids.Add(itemId);
            }

            if (ids.Count == 0)
            {
                LoadoutsFeature.Logger.LogWarning("Nothing to equip - decoded loadout had no items.");
                return false;
            }

            equipment.EquipArrayOfItemsAndUnequipRest(ids);
            return true;
        }

        private const bool ShowItemIds = false;

        public static string Describe(string owner, Dictionary<string, int> slotsToItemIds, bool includeHeader = false)
        {
            var sb = new StringBuilder();
            if (includeHeader) sb.AppendLine($"Loadout for {owner ?? "unknown"}:");   // the panel has its own heading

            var itemList = ItemDatabase.ItemList;

            foreach (var kv in slotsToItemIds.OrderBy(k => k.Key))
            {
                string name = "Unknown Item";
                if (itemList != null && itemList.ContainsKey(kv.Value))
                    name = NiceNames.Item(itemList[kv.Value].Name);

                var id = ShowItemIds ? $"[{kv.Value}] " : "";
                sb.AppendLine($"  {NiceNames.Slot(kv.Key),-12} -> {id}{name}");
            }

            return sb.ToString().TrimEnd();
        }
    }
}
