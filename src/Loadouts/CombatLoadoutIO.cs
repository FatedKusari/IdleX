using System;
using System.Collections.Generic;
using IdleMMOServer.Scripts.Shared.Content.Combat;
using Player;
using Scripts.Client;
using UnityEngine;

namespace IdleX.Loadouts
{
    public sealed class CombatImportOptions
    {
        public bool AllowPartial;
        public bool AssignEnemies;
    }

    public static class CombatLoadoutIO
    {
        public static PlayerCombatLoadouts Own()
        {
            try { return PlayerData.Instance != null ? PlayerData.Instance.CombatLoadouts : null; }
            catch { return null; }
        }

        public static List<CombatEntry> ExportOwn(bool includeAssignments, out string error)
        {
            error = null;
            var c = Own();
            if (c == null || c.Loadouts == null) { error = "Combat loadouts aren't loaded yet - open the Combat loadouts screen once, then retry."; return null; }

            var tasksByLoadout = new Dictionary<int, List<int>>();
            if (includeAssignments && c.EnemyTaskLoadouts != null)
            {
                foreach (var kv in c.EnemyTaskLoadouts)
                {
                    if (!tasksByLoadout.TryGetValue(kv.Value, out var list))
                        tasksByLoadout[kv.Value] = list = new List<int>();
                    list.Add(kv.Key);
                }
            }

            var raw = new List<KeyValuePair<int, CombatLoadout>>();
            foreach (var kv in c.Loadouts) raw.Add(new KeyValuePair<int, CombatLoadout>(kv.Key, kv.Value));
            raw.Sort((a, b) => a.Key.CompareTo(b.Key));

            var result = new List<CombatEntry>();
            foreach (var kv in raw)
            {
                var l = kv.Value;
                if (l == null) continue;

                var ids = new List<int>();
                var items = l.Items;
                if (items != null) for (var i = 0; i < items.Count; i++) ids.Add(items[i]);

                tasksByLoadout.TryGetValue(kv.Key, out var tasks);
                result.Add(new CombatEntry
                {
                    name = l.Name ?? "",
                    items = Gear.ToItems(ids),
                    enemyTaskIds = tasks ?? new List<int>()
                });
            }
            return result;
        }
    }

    public static class CombatImporter
    {
        private enum Phase { Idle, Equipping, Creating }

        private const float EquipSettleSeconds = 0.8f;
        private const float StepTimeoutSeconds = 8f;

        private static Phase _phase = Phase.Idle;
        private static Queue<CombatEntry> _queue;
        private static CombatEntry _current;
        private static List<int> _currentIds;
        private static string _currentName;
        private static HashSet<int> _before;
        private static float _settleUntil, _deadline;
        private static int[] _original = Array.Empty<int>();
        private static CombatImportOptions _opt;
        private static Action<string> _log;
        private static int _created, _skipped, _total;

        public static bool Busy => _phase != Phase.Idle;
        public static string Progress => Busy ? $"{_created + _skipped}/{_total} done ({_created} created, {_skipped} skipped)" : "";

        public static bool Start(IEnumerable<CombatEntry> entries, CombatImportOptions opt, Action<string> log)
        {
            if (Busy) return false;
            _log = log ?? (_ => { });
            _opt = opt ?? new CombatImportOptions();

            if (CombatLoadoutIO.Own() == null) { _log("Combat loadouts aren't loaded yet."); return false; }

            _queue = new Queue<CombatEntry>(entries);
            _total = _queue.Count;
            _created = _skipped = 0;
            if (_total == 0) { _log("Nothing selected."); return false; }

            _original = Gear.OwnEquippedIds();
            _log($"Starting import of {_total} combat loadout(s). Your gear will change temporarily - don't touch the game's equipment until it finishes.");
            Advance();
            return true;
        }

        public static void Cancel()
        {
            if (!Busy) return;
            _log("Import cancelled.");
            _queue?.Clear();
            Finish();
        }

        public static void Tick()
        {
            if (!Busy) return;
            try
            {
                var now = Time.unscaledTime;
                var c = CombatLoadoutIO.Own();
                if (c == null) { _log("Lost combat loadout state - stopping."); Finish(); return; }

                if (_phase == Phase.Equipping)
                {
                    if (now >= _settleUntil && Gear.AllEquipped(_currentIds))
                    {
                        _before = new HashSet<int>();
                        foreach (var kv in c.Loadouts) _before.Add(kv.Key);
                        c.CreateLoadout(_currentName);
                        _phase = Phase.Creating;
                        _deadline = now + StepTimeoutSeconds;
                    }
                    else if (now > _deadline)
                    {
                        _log($"'{_current.name}': gear didn't equip in time - skipped.");
                        _skipped++;
                        Advance();
                    }
                }
                else if (_phase == Phase.Creating)
                {
                    var newId = -1;
                    foreach (var kv in c.Loadouts)
                        if (!_before.Contains(kv.Key)) { newId = kv.Key; break; }

                    if (newId >= 0)
                    {
                        _created++;
                        _log($"Created '{_currentName}' ({_currentIds.Count} items).");
                        if (_opt.AssignEnemies)
                            foreach (var taskId in _current.enemyTaskIds) c.AssignLoadoutToEnemyTask(taskId, newId);
                        Advance();
                    }
                    else if (now > _deadline)
                    {
                        _log($"'{_currentName}': server didn't confirm creation - skipped.");
                        _skipped++;
                        Advance();
                    }
                }
            }
            catch (Exception ex)
            {
                LoadoutsFeature.Logger.LogError($"[Loadouts] Combat import error: {ex}");
                _log("Import error - stopped. See the BepInEx log.");
                Finish();
            }
        }

        private static void Advance()
        {
            var c = CombatLoadoutIO.Own();
            while (_queue != null && _queue.Count > 0)
            {
                if (c.Loadouts.Count >= CombatLoadoutConstants.MAX_LOADOUTS)
                {
                    _log($"Combat loadout limit ({CombatLoadoutConstants.MAX_LOADOUTS}) reached - stopping.");
                    _skipped += _queue.Count;
                    _queue.Clear();
                    break;
                }

                var entry = _queue.Dequeue();
                var report = Gear.Check(ConvertIds(entry));
                if (report.Usable.Count == 0 || (!report.Complete && !_opt.AllowPartial))
                {
                    _log($"'{entry.name}': skipped - missing {report.Missing.Count}, unusable {report.Invalid.Count}.");
                    _skipped++;
                    continue;
                }

                _current = entry;
                _currentIds = report.Usable;
                _currentName = UniqueName(c, entry.name);

                if (!Gear.TryEquip(_currentIds, unequipRest: true))
                {
                    _log($"'{entry.name}': couldn't equip - skipped.");
                    _skipped++;
                    continue;
                }
                _phase = Phase.Equipping;
                _settleUntil = Time.unscaledTime + EquipSettleSeconds;
                _deadline = Time.unscaledTime + StepTimeoutSeconds;
                return;
            }
            Finish();
        }

        private static void Finish()
        {
            _phase = Phase.Idle;
            try { if (_original.Length > 0) Gear.TryEquip(_original, unequipRest: true); }
            catch (Exception ex) { LoadoutsFeature.Logger.LogError($"[Loadouts] Restoring gear failed: {ex}"); }
            _log($"Import finished: {_created} created, {_skipped} skipped. Your original gear was re-equipped.");
        }

        private static List<int> ConvertIds(CombatEntry e)
        {
            var ids = new List<int>();
            foreach (var i in e.items) ids.Add(i.id);
            return ids;
        }

        private static string UniqueName(PlayerCombatLoadouts c, string wanted)
        {
            var max = CombatLoadoutConstants.MAX_LOADOUT_NAME_LENGTH;
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in c.Loadouts) if (kv.Value?.Name != null) existing.Add(kv.Value.Name);

            var baseName = string.IsNullOrWhiteSpace(wanted) ? "Imported" : wanted.Trim();
            if (baseName.Length > max) baseName = baseName.Substring(0, max);
            if (!existing.Contains(baseName)) return baseName;

            for (var i = 2; i < 100; i++)
            {
                var suffix = $" ({i})";
                var stem = baseName.Length + suffix.Length > max ? baseName.Substring(0, Math.Max(1, max - suffix.Length)) : baseName;
                var candidate = stem + suffix;
                if (!existing.Contains(candidate)) return candidate;
            }
            return baseName;
        }
    }
}
