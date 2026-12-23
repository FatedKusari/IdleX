using System;
using HarmonyLib;
using IdleX.Menu;
using IdleX.Supplies;
using Player.Inventory;

namespace IdleX.Patches
{

    [HarmonyPatch(typeof(PlayerInventory), nameof(PlayerInventory.Start))]
    internal static class InventoryButtonStartPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerInventory __instance) => Run(__instance, "Start");

        internal static void Run(PlayerInventory inventory, string source)
        {
            try
            {
                InventoryButton.Ensure(inventory);
                PackMenuBehaviour.Defer(5, () => InventoryButton.Ensure(inventory));
                PackMenuBehaviour.Defer(60, () => InventoryButton.Ensure(inventory));
            }
            catch (Exception e) { PatchUtil.Error("InventoryButton." + source, e); }
        }
    }

    [HarmonyPatch(typeof(PlayerInventory), nameof(PlayerInventory.Setup))]
    internal static class InventoryButtonSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerInventory __instance) => InventoryButtonStartPatch.Run(__instance, "Setup");
    }
}
