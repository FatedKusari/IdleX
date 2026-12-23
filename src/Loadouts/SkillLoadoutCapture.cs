using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Equipment;
using HarmonyLib;
using Network;
using Player;
using Popups;
using UnityEngine;

namespace IdleX.Loadouts
{

    [HarmonyPatch(typeof(PlayerEquipment), "OnLoadoutMessageReceived")]
    public static class SkillLoadoutPatch
    {
        [HarmonyPostfix]
        public static void Postfix(SendLoadoutMessage message)
        {
            if (!LoadoutsFeature.Enabled) return;
            SkillLoadoutCapture.Record(message);
        }
    }

    public static class SkillLoadoutCapture
    {
        public static readonly SortedDictionary<int, SkillEntry> Slots = new SortedDictionary<int, SkillEntry>();
        public static List<string> SlotNames = new List<string>();
        public static bool PatchActive;

        private static string _account = "";
        public static string CurrentAccount => _account;
        public static int AccountVersion { get; private set; }

        private static string CachePath => Path.Combine(BundleStore.RootDir, $"skill_cache_{SafeFileName(_account)}.json");

        private static string SafeFileName(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var chars = name.Trim().ToCharArray();
            for (var i = 0; i < chars.Length; i++) if (Array.IndexOf(bad, chars[i]) >= 0) chars[i] = '_';
            var safe = new string(chars);
            return safe.Length > 40 ? safe.Substring(0, 40) : safe;
        }

        public static void EnsureAccount()
        {
            string name = null;
            try { name = PlayerData.Instance?.Username; } catch { }
            if (string.IsNullOrWhiteSpace(name) || name == _account) return;

            _account = name;
            _sweeping = false;
            Slots.Clear();
            SlotNames = new List<string>();
            LoadAccountCache();
            AccountVersion++;
            LoadoutsFeature.Logger.LogInfo($"[Loadouts] Account is now '{_account}' ({Slots.Count} cached skill slot(s)).");
        }

        private static bool _sweeping;
        private static int _sweepNext, _sweepTotal, _sweepOriginal;
        private static float _sweepNextAt;
        public static bool Sweeping => _sweeping;
        public static string SweepProgress => _sweeping ? $"{_sweepNext}/{_sweepTotal}" : "";

        public static void LoadCache() => EnsureAccount();

        private static void LoadAccountCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return;
                var list = JsonSerializer.Deserialize<List<SkillEntry>>(File.ReadAllText(CachePath));
                if (list == null) return;
                foreach (var e in list) if (e != null) Slots[e.slot] = e;
            }
            catch (Exception ex) { LoadoutsFeature.Logger.LogWarning($"[Loadouts] Couldn't read skill loadout cache: {ex.Message}"); }
        }

        private static void SaveCache()
        {
            if (string.IsNullOrEmpty(_account)) return;   // never write a cache we can't attribute to an account
            try
            {
                Directory.CreateDirectory(BundleStore.RootDir);
                File.WriteAllText(CachePath, JsonSerializer.Serialize(new List<SkillEntry>(Slots.Values)));
            }
            catch (Exception ex) { LoadoutsFeature.Logger.LogWarning($"[Loadouts] Couldn't save skill loadout cache: {ex.Message}"); }
        }

        public static void Record(SendLoadoutMessage message)
        {
            try
            {
                if (message == null) return;
                EnsureAccount();

                var names = message.LoadoutNames;
                if (names != null)
                {
                    var copy = new List<string>();
                    for (var i = 0; i < names.Count; i++) copy.Add(names[i] ?? "");
                    SlotNames = copy;
                }

                var ids = message.ItemIds;
                if (ids == null) return;
                var list = new List<int>();
                for (var i = 0; i < ids.Count; i++) list.Add(ids[i]);

                int slot = message.Index;
                Slots[slot] = new SkillEntry
                {
                    slot = slot,
                    name = slot < SlotNames.Count ? SlotNames[slot] : $"Loadout {slot + 1}",
                    items = Gear.ToItems(list),
                    capturedUtc = DateTime.UtcNow.ToString("O")
                };
                SaveCache();
            }
            catch (Exception ex) { LoadoutsFeature.Logger.LogError($"[Loadouts] Recording skill loadout failed: {ex}"); }
        }

        public static int UnlockedSlotCount()
        {
            try
            {
                EnsureAccount();
                var l = PlayerData.Instance?.Loadouts;
                if (l != null)
                {
                    var names = l.LoadoutNames;
                    if (names != null && names.Count > 0)
                    {
                        var copy = new List<string>();
                        for (var i = 0; i < names.Count; i++) copy.Add(names[i] ?? "");
                        SlotNames = copy;   // always the live names of the logged-in account
                    }
                    return l.GetUnlockedLoadouts();
                }
            }
            catch { }
            return SlotNames.Count;
        }

        public static bool StartSweep(out string message)
        {
            message = null;
            var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
            if (popup == null) { message = "Open the Loadouts page first (the one with the Melee dropdown), then press Auto-capture."; return false; }
            if (popup.UnsavedChangesExistInCurrentLoadout()) { message = "The open loadout has unsaved changes - save or discard them first."; return false; }

            var names = popup._loadoutNames;
            _sweepTotal = names != null && names.Count > 0 ? names.Count : UnlockedSlotCount();
            if (_sweepTotal <= 0) { message = "Couldn't work out how many loadout slots you have."; return false; }

            _sweepOriginal = popup._activeLoadoutIndex;
            _sweepNext = 0;
            _sweepNextAt = 0;
            _sweeping = true;
            return true;
        }

        public static void StopSweep() { _sweeping = false; }

        public static int ReadFromOpenPage(out string message)
        {
            message = null;
            var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
            if (popup == null) { message = "Open the Loadouts page first."; return 0; }
            try
            {
                var names = popup._loadoutNames;
                if (names != null && names.Count > 0)
                {
                    var copy = new List<string>();
                    for (var i = 0; i < names.Count; i++) copy.Add(names[i] ?? "");
                    SlotNames = copy;
                }

                var added = 0;
                if (popup._loadouts != null)
                {
                    foreach (var kv in popup._loadouts)
                    {
                        var ids = new List<int>();
                        if (kv.Value != null) foreach (var item in kv.Value) if (item != null) ids.Add(item.ItemId);
                        if (ids.Count == 0) continue;   // not loaded yet (or genuinely empty) - nothing worth exporting

                        Slots[kv.Key] = new SkillEntry
                        {
                            slot = kv.Key,
                            name = kv.Key < SlotNames.Count ? SlotNames[kv.Key] : $"Loadout {kv.Key + 1}",
                            items = Gear.ToItems(ids),
                            capturedUtc = DateTime.UtcNow.ToString("O")
                        };
                        added++;
                    }
                }
                if (added > 0) SaveCache();
                return added;
            }
            catch (Exception ex)
            {
                message = "Couldn't read the page cache: " + ex.Message;
                LoadoutsFeature.Logger.LogError($"[Loadouts] ReadFromOpenPage failed: {ex}");
                return 0;
            }
        }

        public static void Tick()
        {
            if (!_sweeping || Time.unscaledTime < _sweepNextAt) return;
            try
            {
                var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
                if (popup == null) { _sweeping = false; return; }   // page was closed

                if (_sweepNext < _sweepTotal) popup.OnDropdownItemClicked(_sweepNext);
                else if (_sweepNext == _sweepTotal) popup.OnDropdownItemClicked(_sweepOriginal);   // put the page back where it was
                else { _sweeping = false; ReadFromOpenPage(out _); return; }

                _sweepNext++;
                _sweepNextAt = Time.unscaledTime + 1.2f;
            }
            catch (Exception ex)
            {
                _sweeping = false;
                LoadoutsFeature.Logger.LogError($"[Loadouts] Loadout sweep failed: {ex}");
            }
        }
    }
}
