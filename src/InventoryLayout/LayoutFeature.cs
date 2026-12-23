using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace IdleX.InventoryLayout
{
    internal static class LayoutFeature
    {
        public static string DataFolder { get; } =
            Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "inventory-layout");

        public static string SavedFolder
        {
            get
            {
                var folder = Path.Combine(DataFolder, "saved");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        public static ConfigEntry<bool> EnabledEntry { get; private set; }
        private static ConfigEntry<float> _stepDelay;
        private static ConfigEntry<bool> _icons;
        private static ConfigEntry<bool> _native;

        public static bool Enabled => EnabledEntry == null || EnabledEntry.Value;
        public const float MinStepSeconds = 0.5f;
        public static float StepDelay => Mathf.Max(MinStepSeconds, _stepDelay != null ? _stepDelay.Value : MinStepSeconds);
        private static ConfigEntry<bool> _oneMessage;
        public static bool OneMessage => _oneMessage == null || _oneMessage.Value;
        public static bool EnableIcons => _icons != null && _icons.Value;
        public static bool NativeUi => _native == null || _native.Value;

        public static void Init()
        {
            Directory.CreateDirectory(DataFolder);

            const string section = "InventoryLayout";
            EnabledEntry = ModConfig.Settings.Bind(section, "Enabled", false,
                "Turn the Inventory Layout tool on or off. Off = the button and panel do nothing.");
            _stepDelay = ModConfig.Settings.Bind(section, "StepDelaySeconds", 0.5f,
                "Pause between slot swaps when applying a layout (be gentle with the server). Values under 0.5 are treated as 0.5: swaps are sent to the server and going faster can get you disconnected.");
            _oneMessage = ModConfig.Settings.Bind(section, "SortInOneMessage", true,
                "Send all the swaps of a sort to the server together. Set to false to send them one at a time (slower, and can disconnect you on large sorts).");
            _icons = ModConfig.Settings.Bind(section, "EnableIcons", false,
                "Only for the older simple window (NativeUi = false): show item icons in its Editor grid. The native window always shows icons.");
            _native = ModConfig.Settings.Bind(section, "NativeUi", true,
                "Build the window from the game's own UI (matches the game's look; item icons are shown). Set to false to use the older simple on-screen window. If the native window fails to build, the old one is used automatically.");

            MigrateFromStandaloneMod();
        }

        private static void MigrateFromStandaloneMod()
        {
            try
            {
                var old = Path.Combine(BepInEx.Paths.ConfigPath, "SentinelInventoryLayout");
                if (!Directory.Exists(old)) return;

                var copied = 0;
                foreach (var file in Directory.GetFiles(old, "*.iclayout.txt"))
                {
                    var target = Path.Combine(SavedFolder, Path.GetFileName(file));
                    if (File.Exists(target)) continue;
                    File.Copy(file, target);
                    copied++;
                }
                if (copied > 0) Plugin.Logger.LogInfo($"[Layout] Copied {copied} saved layout(s) from the standalone Sentinel Inventory Layout mod.");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Layout] Couldn't copy the old saved layouts: " + e.Message);
            }
        }
    }
}
