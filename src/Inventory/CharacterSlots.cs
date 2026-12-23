using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using Player;
using UnityEngine;

namespace IdleX.Inventory
{
    /// <summary>Item after slot x</summary>
    internal static class CharacterSlots
    {
        private const string Section = "InventorySlots";

        private static readonly Dictionary<string, ConfigEntry<int>> Entries =
            new Dictionary<string, ConfigEntry<int>>(StringComparer.OrdinalIgnoreCase);

        private static float _nextReload;

        public static string CurrentCharacter()
        {
            try
            {
                var name = PlayerData.Instance?.Username;
                return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            }
            catch (Exception) { return null; }
        }

        public static int Get(string character)
        {
            if (character == null) return DefaultSlot();
            ReloadIfDue();
            return Mathf.Clamp(EntryFor(character).Value, 0, NewItemPlacement.MaxSlotSetting);
        }

        public static void Set(string character, int slot)
        {
            if (character == null)
            {
                if (Plugin.NewItemsAfterSlot != null) Plugin.NewItemsAfterSlot.Value = slot;
                return;
            }

            Reload();
            EntryFor(character).Value = Mathf.Clamp(slot, 0, NewItemPlacement.MaxSlotSetting);
        }

        private static int DefaultSlot() => Plugin.NewItemsAfterSlot != null ? Plugin.NewItemsAfterSlot.Value : 0;

        private static string _lastName, _lastKey;

        private static ConfigEntry<int> EntryFor(string character)
        {
            if (!ReferenceEquals(character, _lastName) && character != _lastName) { _lastName = character; _lastKey = Clean(character); }
            var key = _lastKey;
            if (Entries.TryGetValue(key, out var entry)) return entry;

            entry = ModConfig.Settings.Bind(Section, key, DefaultSlot(),
                new ConfigDescription("New items go after this slot for this character (1 = first slot, 0 = off).",
                    new AcceptableValueRange<int>(0, NewItemPlacement.MaxSlotSetting)));
            Entries[key] = entry;
            return entry;
        }

        private static string Clean(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name)
                sb.Append("=\n\t\"'[]\\".IndexOf(ch) >= 0 ? '_' : ch);
            return sb.ToString();
        }

        private static void ReloadIfDue()
        {
            if (Time.unscaledTime < _nextReload) return;
            _nextReload = Time.unscaledTime + 5f;
            Reload();
        }

        private static void Reload()
        {
            try { ModConfig.Settings.Reload(); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Inventory] Couldn't re-read the config: " + e.Message); }
        }
    }
}
