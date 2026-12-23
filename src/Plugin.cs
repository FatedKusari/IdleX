using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using IdleX.Features;
using IdleX.InventoryLayout;
using IdleX.Trades;
using IdleX.OfflineLog;
using IdleX.Warnings;
using IdleX.Loadouts;
using IdleX.Packs;
using IdleX.Supplies;
using IdleX.Patches;
using IdleX.Menu;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "dev.idlex";
        public const string Name = "IdleX";
        public const string Version = "1.2.1";

        internal static ModLogger Logger;
        internal static ConfigEntry<string> SelectedPack;
        internal static ConfigEntry<bool> InternalItemNames;
        internal static ConfigEntry<bool> AccountValueEnabled;
        internal static ConfigEntry<bool> ProfileSearchEnabled;
        internal static ConfigEntry<PriceSource> AccountValueSource;
        internal static ConfigEntry<bool> LoadoutsEnabled;
        internal static ConfigEntry<bool> ChatEmojiEnabled;
        internal static ConfigEntry<bool> KeepInventoryLayout;
        internal static ConfigEntry<bool> RenameMarkerEnabled;
        internal static ConfigEntry<IdleX.Inventory.SwapSyncMode> SwapSync;
        internal static ConfigEntry<bool> ShowSlotNumbers;
        internal static ConfigEntry<bool> TradesEnabled;
        internal static ConfigEntry<bool> StackWarningsEnabled;
        internal static ConfigEntry<bool> SellAllButOneEnabled;
        internal static ConfigEntry<bool> OfflineLogEnabled;
        internal static ConfigEntry<bool> MultiSelectCounterEnabled;
        internal static ConfigEntry<int> MultiSelectSendLimit;
        internal static ConfigEntry<bool> LoadoutsNativeUi;
        internal static ConfigEntry<int> NewItemsAfterSlot;
        internal static ConfigEntry<string> ChatEmojiFont;

        public override void Load()
        {
            ModConfig.Init();
            Logger = new ModLogger(Log);
            Logger.LogInfo($"Loading {Name} v{Version}...");

            SelectedPack = ModConfig.Settings.Bind("ResourcePacks", "SelectedPack", "",
                "Name of the resource pack to use (as shown in the pack menu). Empty = no pack.");
            InternalItemNames = ModConfig.Settings.Bind("ResourcePacks", "ShowInternalItemNames", false,
                "Show internal item names (the file name to use for items/<name>.png) instead of display names. Handy when making packs.");

            AccountValueEnabled = ModConfig.Settings.Bind("AccountValue", "Enabled", false,
                "Show your inventory's total value under 'Offline progress hours' on the profile.");
            ProfileSearchEnabled = ModConfig.Settings.Bind("ProfileSearch", "Enabled", false,
                "Show a Profile button and a player search box next to 'User info' on the profile page.");
            AccountValueSource = ModConfig.Settings.Bind("AccountValue", "PriceSource", PriceSource.GameSellPrice,
                "GameSellPrice = what the game pays when you sell. PlayerMarket = the player market price the game shows " +
                "(items with no market price use the game price).");

            LoadoutsEnabled = ModConfig.Settings.Bind("Loadouts", "Enabled", false,
                "Turn the loadouts panel (view, copy, share and equip loadouts) on or off. Off = its buttons and panel do nothing.");

            KeepInventoryLayout = ModConfig.Settings.Bind("Inventory", "KeepLayout", false,
                "New items (ones you don't hold yet) go to the first free slot after the slot chosen for the character (see Settings > Inventory layout), so they don't land inside a layout you arranged.");
            SwapSync = ModConfig.Settings.Bind("Inventory", "SwapSync", IdleX.Inventory.SwapSyncMode.GameDrop,
                "How the mod's slot swaps (applying a layout, new-item placement) are saved. ServerMessage = tell the server like a drag-and-drop, so the order survives a relog. GameDrop = use the game's own drop handler instead. LocalOnly = screen only (order is lost on relog).");
            LoadoutsNativeUi = ModConfig.Settings.Bind("Loadouts", "NativeUi", true,
                "Build the Loadouts window from the game's own UI (matches the game's look). Set to false to use the older simple on-screen window. If the native window fails to build, the old one is used automatically.");
            MultiSelectCounterEnabled = ModConfig.Settings.Bind("Inventory", "MultiSelectSendCounter", false,
                "In the inventory's Multi-select view, show a small counter (for example 6/20) on the Send to player button: how many different items are selected out of the most you can send to another player at once.");
            MultiSelectSendLimit = ModConfig.Settings.Bind("Inventory", "MultiSelectSendLimit", 20,
                new ConfigDescription("The most different items the game lets you send to another player in one go (used by the counter).",
                    new AcceptableValueRange<int>(1, 200)));
            TradesEnabled = ModConfig.Settings.Bind("Trades", "Enabled", false,
                "Keep a log of the items you send to and receive from other players (what, who, and when), saved per character, and show it in the Collection box's Trade history tab.");
            StackWarningsEnabled = ModConfig.Settings.Bind("Warnings", "LastItemHints", false,
                "Show a warning line when you are about to get rid of your last item or everything you have of it: under the item info box when you pick an item from your inventory (sell / send / sacrifice), under Quantity on the market's create sell offer screen, and on the Ritual Power sacrifice item popup.");
            SellAllButOneEnabled = ModConfig.Settings.Bind("Market", "SellAllButOneButton", false,
                "Add a \"Sell all but 1\" button under the -10 / -100 buttons on the player market's create sell offer screen. One click sets the quantity to everything you have minus one.");
            OfflineLogEnabled = ModConfig.Settings.Bind("OfflineLog", "Enabled", false,
                "Keep a history of what the offline progress popup reports each time you log in (skills, combat and pet XP and levels, loot, and what was used up), saved per character, and show it in the Offline History window.");
            ShowSlotNumbers = ModConfig.Settings.Bind("Inventory", "ShowSlotNumbers", false,
                "Show a small slot number in the corner of every inventory slot (slot 1 = the first slot), to make it easy to find the number you want.");
            NewItemsAfterSlot = ModConfig.Settings.Bind("Inventory", "NewItemsAfterSlot", 0,
                new ConfigDescription("Default slot for characters that have no choice of their own yet (each character's choice is saved in the [InventorySlots] section of this file). 1 = first slot; 0 = off.",
                    new AcceptableValueRange<int>(0, 999)));
            RenameMarkerEnabled = ModConfig.Settings.Bind("Chat", "RenameMarker", false,
                "Mark renamed players in chat with a * and show their previous names on hover.");
            ChatEmojiEnabled = ModConfig.Settings.Bind("Chat", "ShowEmoji", false,
                "Draw emoji in chat messages (the game's fonts have none, so they are invisible otherwise). Uses an emoji font from your operating system.");
            ChatEmojiFont = ModConfig.Settings.Bind("Chat", "EmojiFont", "",
                "Optional font file name (e.g. seguiemj.ttf) or full path to try first. Windows emoji fonts (seguiemj.ttf, seguisym.ttf) are always tried.");

            PackManager.Init();

            ClassInjector.RegisterTypeInIl2Cpp<PackMenuBehaviour>();
            var go = new GameObject("IdleX");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<PackMenuBehaviour>();

            var harmony = new Harmony(Guid);
            int ok = 0, failed = 0;
            foreach (var type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                    ok++;
                    if (type == typeof(SkillLoadoutPatch)) SkillLoadoutCapture.PatchActive = true;
                }
                catch (Exception e)
                {
                    failed++;
                    if (type.Name.StartsWith("SettingsPopup")) SettingsTabInstaller.Failed = true;
                    Logger.LogError($"Patch '{type.Name}' failed to apply: {e.Message}");
                }
            }
            Logger.LogInfo($"Applied {ok} patch class(es), {failed} failed.");

            LoadoutsFeature.Init();
            AddComponent<LoadoutWindow>();

            SuppliesFeature.Init();
            AddComponent<SuppliesWindow>();

            LayoutFeature.Init();
            AddComponent<LayoutWindow>();

            AddComponent<TradesWindow>();

            AddComponent<OfflineWindow>();

            AddComponent<WarningHost>();
            AddComponent<IdleX.Features.RenameMarkerHost>();


            PackManager.Changed += () =>
            {
                GameBackgroundManagerPatch.Apply(true);
                InlineBadgeSprites.Apply(true);
                IdleX.Supplies.Icons.Clear();
                IdleX.InventoryLayout.Icons.Clear();
            };

            Logger.LogInfo($"{Name} loaded. {PackManager.Packs.Count} pack(s) found in {PackManager.PacksFolder}");
        }
    }
}
