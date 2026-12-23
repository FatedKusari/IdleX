using System.IO;
using BepInEx.Configuration;

namespace IdleX.Supplies
{

    internal static class SuppliesFeature
    {
        public static string DataFolder { get; } =
            Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "supplies");

        public static ConfigEntry<bool> EnabledEntry { get; private set; }
        public static ConfigEntry<bool> NativeUiEntry { get; private set; }

        public static bool Enabled => EnabledEntry == null || EnabledEntry.Value;

        public static void Init()
        {
            Directory.CreateDirectory(DataFolder);

            EnabledEntry = ModConfig.Settings.Bind("Supplies", "Enabled", false,
                "Turn the supplies panel (healing food, potions in stock + active potions) on or off. Off = the inventory button and panel do nothing.");
            NativeUiEntry = ModConfig.Settings.Bind("Supplies", "NativeUi", true,
                "Build the panel from the game's own UI (matches the game's look). Set to false to use the older simple on-screen window. If the native panel fails to build, the old window is used automatically.");
        }
    }
}
