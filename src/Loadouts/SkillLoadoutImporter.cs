using System;
using System.Collections.Generic;
using Popups;
using UnityEngine;

namespace IdleX.Loadouts
{
    public sealed class SkillImportJob
    {
        public int Slot;
        public string Name = "";
        public List<int> Ids = new List<int>();
    }

    public static class SkillLoadoutImporter
    {
        private enum Phase { Idle, Selecting, Equipping, Naming, Saving }

        private const float SelectSettleSeconds = 1.2f;
        private const float EquipSettleSeconds = 0.8f;
        private const float NameSettleSeconds = 0.5f;
        private const float StepTimeoutSeconds = 8f;

        private static Phase _phase = Phase.Idle;
        private static Queue<SkillImportJob> _queue;
        private static SkillImportJob _job;
        private static float _next, _deadline;
        private static int[] _original = Array.Empty<int>();
        private static int _originalSlot;
        private static Action<string> _log;
        private static int _saved, _failed, _total;

        public static bool Busy => _phase != Phase.Idle;
        public static string Progress => Busy ? $"{_saved + _failed}/{_total} done ({_saved} saved, {_failed} failed)" : "";

        public static bool Start(IEnumerable<SkillImportJob> jobs, Action<string> log)
        {
            if (Busy) return false;
            _log = log ?? (_ => { });

            var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
            if (popup == null) { _log("Open the Loadouts page first (it's needed to write skill slots)."); return false; }
            if (popup.UnsavedChangesExistInCurrentLoadout()) { _log("The open loadout has unsaved changes - save or discard them first."); return false; }

            _queue = new Queue<SkillImportJob>(jobs);
            _total = _queue.Count;
            _saved = _failed = 0;
            if (_total == 0) { _log("No skill loadouts to import."); return false; }

            _original = Gear.OwnEquippedIds();
            _originalSlot = popup._activeLoadoutIndex;
            _log($"Starting import of {_total} skill loadout(s). Your gear will change temporarily - keep the Loadouts page open and don't touch your equipment.");
            Advance();
            return true;
        }

        public static void Cancel()
        {
            if (!Busy) return;
            _log("Skill import cancelled.");
            DiscardPending();
            _queue?.Clear();
            Finish();
        }

        public static void Tick()
        {
            if (!Busy) return;
            try
            {
                var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
                if (popup == null)
                {
                    _log("The Loadouts page was closed - stopped.");
                    _failed += 1 + (_queue?.Count ?? 0);
                    _queue?.Clear();
                    Finish(skipPageRestore: true);
                    return;
                }

                var now = Time.unscaledTime;
                if (now < _next) return;

                switch (_phase)
                {
                    case Phase.Selecting:
                        if (!Gear.TryEquip(_job.Ids, unequipRest: true)) { Fail("couldn't equip its items", popup); return; }
                        _phase = Phase.Equipping;
                        _next = now + EquipSettleSeconds;
                        _deadline = now + StepTimeoutSeconds;
                        break;

                    case Phase.Equipping:
                        if (Gear.AllEquipped(_job.Ids))
                        {
                            popup.OnReplaceLoadoutWithCurrentlyEquippedItemsButtonPressed();
                            ApplyName(popup, _job.Name);
                            _phase = Phase.Naming;
                            _next = now + NameSettleSeconds;
                        }
                        else if (now > _deadline) Fail("gear didn't equip in time", popup);
                        break;

                    case Phase.Naming:
                        if (!popup.UnsavedChangesExistInCurrentLoadout())
                        {
                            _log($"'{_job.Name}': no change registered on slot {_job.Slot + 1} (already identical, or the page didn't accept the replace) - left as is.");
                            _failed++;
                            Advance();
                            break;
                        }
                        popup.OnSaveLoadoutButtonPressed();
                        _phase = Phase.Saving;
                        _next = now + 0.6f;
                        _deadline = now + StepTimeoutSeconds;
                        break;

                    case Phase.Saving:
                        if (!popup.UnsavedChangesExistInCurrentLoadout())
                        {
                            _saved++;
                            _log($"Saved '{_job.Name}' to slot {_job.Slot + 1} ({_job.Ids.Count} items).");
                            Advance();
                        }
                        else if (now > _deadline) Fail("server didn't confirm the save", popup);
                        break;
                }
            }
            catch (Exception ex)
            {
                LoadoutsFeature.Logger.LogError($"[Loadouts] Skill import error: {ex}");
                _log("Skill import error - stopped. See the BepInEx log.");
                _queue?.Clear();
                Finish();
            }
        }

        private static void Advance()
        {
            var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
            if (popup == null || _queue == null || _queue.Count == 0) { Finish(); return; }

            _job = _queue.Dequeue();
            popup.OnDropdownItemClicked(_job.Slot);
            _phase = Phase.Selecting;
            _next = Time.unscaledTime + SelectSettleSeconds;
        }

        private static void Fail(string reason, LoadoutsPopup popup)
        {
            _log($"'{_job.Name}' -> slot {_job.Slot + 1}: {reason} - skipped.");
            _failed++;
            try { if (popup.UnsavedChangesExistInCurrentLoadout()) popup.OnDiscardButtonPressed(); } catch { }
            Advance();
        }

        private static void DiscardPending()
        {
            try
            {
                var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
                if (popup != null && popup.UnsavedChangesExistInCurrentLoadout()) popup.OnDiscardButtonPressed();
            }
            catch { }
        }

        private static void ApplyName(LoadoutsPopup popup, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            var field = popup._activeLoadoutInputField;
            if (field == null) return;

            if (field.characterLimit > 0 && name.Length > field.characterLimit) name = name.Substring(0, field.characterLimit);
            field.text = name;
            popup.OnNameInputFieldModified();
        }

        private static void Finish(bool skipPageRestore = false)
        {
            _phase = Phase.Idle;
            try
            {
                if (!skipPageRestore)
                {
                    var popup = UnityEngine.Object.FindObjectOfType<LoadoutsPopup>();
                    if (popup != null) popup.OnDropdownItemClicked(_originalSlot);
                }
                if (_original.Length > 0) Gear.TryEquip(_original, unequipRest: true);
            }
            catch (Exception ex) { LoadoutsFeature.Logger.LogError($"[Loadouts] Restoring state failed: {ex}"); }
            _log($"Skill import finished: {_saved} saved, {_failed} skipped/failed. Your original gear was re-equipped.");
        }
    }
}
