using System;
using System.Collections.Generic;
using IdleMMOServer.Scripts.Shared.Content.Storage;
using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using Player;
using Player.Inventory;
using Popups;
using UnityEngine;

namespace IdleX.Supplies
{
    internal static class ItemMenu
    {
        private static readonly HashSet<IntPtr> Baseline = new HashSet<IntPtr>();

        public static bool Open(Item item, bool alternate, Vector3 position)
        {
            if (item == null) return false;

            try
            {
                var inventory = UnityEngine.Object.FindObjectOfType<PlayerInventory>();
                if (inventory == null || PopupManager.Instance == null) return false;

                var storageType = item.Category == ItemCategory.Potions ? StorageType.PotionStorage : StorageType.FoodStorage;
                long bag = 0, chest = 0;
                try { bag = inventory.GetInventoryOnlyAmount(item); } catch (Exception) { }
                try
                {
                    var storages = PlayerData.Instance != null ? PlayerData.Instance.Storages : null;
                    if (storages != null) chest = storages.GetItemAmount(storageType, item.ItemId);
                }
                catch (Exception) { }

                var useChest = alternate ? chest > 0 : bag <= 0 && chest > 0;
                if (!useChest && bag <= 0) return false;

                RememberOpenPopups();

                if (useChest)
                {
                    PlayerStoragePopup.OpenStoredItemInteraction(storageType, item, position);
                    return true;
                }
				// hopeful fix of no chest stopping game popup on supplies click
                var popup = PopupManager.Instance.SetupHardPopup(HardPopup.InventoryItemInteractionPopup);
                var menu = popup != null ? popup.TryCast<InventoryItemInteractionPopup>() : null;
                if (menu == null) return false;
                menu.InitializeAsync(InteractionType.Inventory, item, new Vector2(position.x, position.y), new Il2CppSystem.Nullable<int>());
                return true;
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't open the item menu: " + e.Message);
                return false;
            }
        }

        public static bool IsOpen()
        {
            var manager = PopupManager.Instance;
            if (manager == null) return false;

            try { if (manager.PopupIsActive(HardPopup.InventoryItemInteractionPopup)) return true; }
            catch (Exception) { }

            try
            {
                var active = manager.ActiveHardPopups;
                if (active != null)
                    foreach (var popup in active)
                    {
                        if (popup == null || popup.IsFloatingIcon || !popup.IsActive) continue;
                        if (!Baseline.Contains(popup.Pointer)) return true;
                    }
            }
            catch (Exception) { }

            return false;
        }

        private static void RememberOpenPopups()
        {
            Baseline.Clear();
            try
            {
                var active = PopupManager.Instance.ActiveHardPopups;
                if (active == null) return;
                foreach (var popup in active)
                    if (popup != null) Baseline.Add(popup.Pointer);
            }
            catch (Exception) { }
        }
    }
}
