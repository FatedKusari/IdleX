using System;
using System.Collections.Generic;
using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using Player.Inventory;

namespace IdleX.InventoryLayout
{
    public sealed class GhostSlot
    {
        public int Slot, ItemId;
        public bool Placeholder;
        public string Name;
        public string Reason;
    }

    /// <summary>One swap. FromId/ToId (0 = empty); checked again right before sending.</summary>
    public struct LayoutStep
    {
        public int From, To, FromId, ToId;
    }

    public sealed class LayoutPlan
    {
        public readonly List<LayoutStep> Steps = new List<LayoutStep>();
        public readonly List<GhostSlot> Ghosts = new List<GhostSlot>();
        public int AlreadyCorrect;
        public int Overflow;
        public int Extent;
        public string Error;

        public int Count(string reason)
        {
            var n = 0;
            foreach (var g in Ghosts) if (g.Reason == reason) n++;
            return n;
        }
    }

    public static class LayoutOps
    {
        public const string ReasonNotOwned = "not owned";
        public const string ReasonNoPlaceholder = "no placeholder for it";
        public const string ReasonLocked = "slot not unlocked";

        private static Dictionary<int, string> _names;
        private static Dictionary<int, Item> _items;

        public static string ItemName(int id)
        {
            if (_names == null)
            {
                _names = new Dictionary<int, string>();
                _items = new Dictionary<int, Item>();
                try
                {
                    var db = ItemDatabase.ItemList;
                    if (db != null)
                        foreach (var kv in db)
                            if (kv.Value != null) { _names[kv.Value.ItemId] = NiceNames.Item(kv.Value.Name); _items[kv.Value.ItemId] = kv.Value; }
                }
                catch (Exception ex) { Plugin.Logger.LogWarning($"[Layout] name lookup failed: {ex.Message}"); }
            }
            return _names.TryGetValue(id, out var n) ? n : "Item " + id;
        }

        public static Item GetItem(int id)
        {
            ItemName(id);
            return _items != null && _items.TryGetValue(id, out var it) ? it : null;
        }

        public static int UsableCount()
        {
            var inv = Inv();
            return inv == null || inv.InventoryItems == null ? 0 : Usable(inv);
        }

        private static PlayerInventory _inv;
        private static float _invSearchedAt = -10f;


        public static PlayerInventory Inv()
        {
            if (_inv != null) return _inv;
            if (UnityEngine.Time.unscaledTime - _invSearchedAt < 1f) return null;
            _invSearchedAt = UnityEngine.Time.unscaledTime;
            _inv = UnityEngine.Object.FindObjectOfType<PlayerInventory>();
            return _inv;
        }

        private static int Usable(PlayerInventory inv)
        {
            var len = inv.InventoryItems != null ? inv.InventoryItems.Length : 0;
            try { var u = PlayerInventory.GetUnlockedInventorySpace(); if (u > 0 && u < len) return u; } catch { }
            return len;
        }

        public static bool Read(out List<LayoutSlot> slots, out string error)
        {
            slots = new List<LayoutSlot>(); error = null;
            var inv = Inv();
            if (inv == null || inv.InventoryItems == null) { error = "Not in game yet - log in to a character first."; return false; }
            var n = Usable(inv);
            for (var i = 0; i < n; i++)
            {
                var s = inv.InventoryItems[i];
                var it = s != null ? s.Item : null;
                if (it == null) continue;
                slots.Add(new LayoutSlot { Slot = i, ItemId = it.ItemId, Placeholder = s.ItemAmount <= 0 });
            }
            return true;
        }

        public static string Diagnose()
        {
            var inv = Inv();
            if (inv == null || inv.InventoryItems == null) return "inventory not available";
            var len = inv.InventoryItems.Length;
            var usable = Usable(inv);
            int none = 0, pos = 0, zero = 0, neg = 0, hasPh = 0, tEmpty = 0, tLocked = 0, tItem = 0, tHidden = 0;
            for (var i = 0; i < usable; i++)
            {
                var sl = inv.InventoryItems[i];
                var it = sl != null ? sl.Item : null;
                if (sl != null)
                {
                    switch (sl.SlotType)
                    {
                        case InventorySlotType.EmptySlot: tEmpty++; break;
                        case InventorySlotType.LockedSlot: tLocked++; break;
                        case InventorySlotType.ItemSlot: tItem++; break;
                        default: tHidden++; break;
                    }
                }
                if (it == null) { none++; continue; }
                if (sl.ItemAmount > 0) pos++; else if (sl.ItemAmount == 0) zero++; else neg++;
                try { if (inv.HasPlaceHolderForItem(it)) hasPh++; } catch { }
            }
            return $"array {len}, usable {usable}: empty {none}, amount>0 {pos}, amount=0 {zero}, amount<0 {neg}, game says placeholder for {hasPh}; types: empty {tEmpty}, locked {tLocked}, item {tItem}, hidden {tHidden}";
        }

        public static int[] LiveIds(PlayerInventory inv, int n)
        {
            var ids = new int[n];
            for (var i = 0; i < n; i++)
            {
                var s = inv.InventoryItems[i];
                ids[i] = s != null && s.Item != null ? s.Item.ItemId : 0;
            }
            return ids;
        }


        public static LayoutPlan BuildPlan(List<LayoutSlot> target, bool clearGaps = true)
        {
            var plan = new LayoutPlan();
            var inv = Inv();
            if (inv == null || inv.InventoryItems == null) { plan.Error = "Not in game yet."; return plan; }
            var n = Usable(inv);
            var sim = LiveIds(inv, n);

            var ordered = new List<LayoutSlot>(target);
            ordered.Sort((x, y) => x.Slot.CompareTo(y.Slot));

            var where = new Dictionary<int, int>();
            for (var i = 0; i < n; i++) if (sim[i] != 0 && !where.ContainsKey(sim[i])) where[sim[i]] = i;

            var extent = 0;
            foreach (var t in ordered) if (t.Slot >= 0 && t.Slot < n && t.Slot + 1 > extent) extent = t.Slot + 1;
            plan.Extent = extent;

            var wanted = new List<LayoutSlot>();
            var claimed = new HashSet<int>();
            foreach (var t in ordered)
            {
                if (t.Slot < 0 || t.Slot >= n)
                { Ghost(plan, t, ReasonLocked); continue; }
                if (claimed.Contains(t.ItemId))
                { Ghost(plan, t, "listed twice"); continue; }
                if (!where.ContainsKey(t.ItemId))
                { Ghost(plan, t, t.Placeholder ? ReasonNoPlaceholder : ReasonNotOwned); continue; }
                claimed.Add(t.ItemId);
                wanted.Add(t);
            }

            foreach (var t in wanted)
            {
                if (sim[t.Slot] == t.ItemId) { plan.AlreadyCorrect++; continue; }
                var from = -1;
                for (var j = 0; j < n; j++) if (sim[j] == t.ItemId) { from = j; break; }
                if (from < 0) continue;
                plan.Steps.Add(new LayoutStep { From = from, To = t.Slot, FromId = sim[from], ToId = sim[t.Slot] });
                var tmp = sim[t.Slot]; sim[t.Slot] = sim[from]; sim[from] = tmp;
            }


            var isWanted = new HashSet<int>();
            foreach (var t in wanted) isWanted.Add(t.Slot);
            for (var r = 0; clearGaps && r < extent; r++)
            {
                if (isWanted.Contains(r) || sim[r] == 0) continue;
                var d = -1;
                for (var k = extent; k < n; k++) if (sim[k] == 0) { d = k; break; }
                if (d < 0) { plan.Overflow++; continue; }          // no free slot after the layout
                plan.Steps.Add(new LayoutStep { From = r, To = d, FromId = sim[r], ToId = 0 });
                sim[d] = sim[r]; sim[r] = 0;
            }
            return plan;
        }

        private static void Ghost(LayoutPlan plan, LayoutSlot t, string reason)
        {
            plan.Ghosts.Add(new GhostSlot { Slot = t.Slot, ItemId = t.ItemId, Placeholder = t.Placeholder, Name = ItemName(t.ItemId), Reason = reason });
        }


        public static bool DoAll(IReadOnlyList<LayoutStep> steps, out string note)
        {
            note = null;
            var inv = Inv();
            if (inv == null || inv.InventoryItems == null) { note = "inventory not available"; return false; }
            var n = Usable(inv);
            var sim = (int[])LiveIds(inv, n).Clone();
            var from = new int[steps.Count];
            var to = new int[steps.Count];

            for (var i = 0; i < steps.Count; i++)
            {
                var st = steps[i];
                if (st.From >= n || st.To >= n) { note = "slot locked"; return false; }
                if (sim[st.From] != st.FromId || sim[st.To] != st.ToId) { note = $"slot {st.From + 1}/{st.To + 1} changed"; return false; }
                (sim[st.From], sim[st.To]) = (sim[st.To], sim[st.From]);
                from[i] = st.From;
                to[i] = st.To;
            }

            var message = new Network.InventorySwapItemsMessage();
            message.FromSlot = from;
            message.ToSlot = to;
            Client.NetworkClient.SendData(message);

            for (var i = 0; i < from.Length; i++) inv.HandleItemSlotSwap(from[i], to[i]);
            return true;
        }

        public enum StepResult { Sent, Waiting, Mismatch }


        public static StepResult DoStep(LayoutStep st, bool lastTry, out string note)
        {
            note = null;
            var inv = Inv();
            if (inv == null || inv.InventoryItems == null) { note = "inventory not available"; return StepResult.Mismatch; }
            var n = Usable(inv);
            if (st.From >= n || st.To >= n) { note = "slot locked"; return StepResult.Mismatch; }
            var live = LiveIds(inv, n);
            if (live[st.From] == st.FromId && live[st.To] == st.ToId)
            {
                IdleX.Inventory.InventorySwap.Do(inv, st.From, st.To);
                return StepResult.Sent;
            }
            note = $"slot {st.From + 1}/{st.To + 1} changed ({live[st.From]}/{live[st.To]}, expected {st.FromId}/{st.ToId})";
            return lastTry ? StepResult.Mismatch : StepResult.Waiting;
        }
    }
}
