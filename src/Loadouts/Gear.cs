using System;
using System.Collections.Generic;
using Databases;
using Equipment;
using Player.Inventory;

namespace IdleX.Loadouts
{
    public sealed class GearReport
    {
        public readonly List<int> Usable = new List<int>();
        public readonly List<int> Missing = new List<int>();
        public readonly List<int> Invalid = new List<int>();
        public bool Complete => Missing.Count == 0 && Invalid.Count == 0;
    }

    public static class Gear
    {
        public static string NameOf(int id)
        {
            try
            {
                var list = ItemDatabase.ItemList;
                if (list != null && list.ContainsKey(id)) return list[id].Name;
            }
            catch { }
            return "item " + id;
        }

        public static List<BundleItem> ToItems(IEnumerable<int> ids)
        {
            var result = new List<BundleItem>();
            var seen = new HashSet<int>();
            foreach (var id in ids)
                if (id > 0 && seen.Add(id)) result.Add(new BundleItem { id = id, name = NameOf(id) });
            return result;
        }

        public static int[] OwnEquippedIds()
        {
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (eq == null) return Array.Empty<int>();
            var arr = eq.GetEquippedItemsAsIntArray();
            var list = new List<int>();
            if (arr != null)
                for (var i = 0; i < arr.Length; i++)
                    if (arr[i] > 0) list.Add(arr[i]);
            return list.ToArray();
        }

        public static GearReport Check(IEnumerable<int> ids)
        {
            var report = new GearReport();
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            var inv = UnityEngine.Object.FindObjectOfType<PlayerInventory>();
            var db = ItemDatabase.ItemList;
            if (eq == null || inv == null || db == null) throw new InvalidOperationException("Not in-game yet (equipment/inventory/item database not ready).");

            foreach (var id in ids)
            {
                if (id <= 0 || !db.ContainsKey(id)) { report.Invalid.Add(id); continue; }

                var equipped = eq.ItemIsEquipped(id, true);
                if (!equipped && !inv.ContainsItem(id, false)) { report.Missing.Add(id); continue; }

                var item = db[id];
                if (item == null || (!equipped && !eq.CanEquipItem(item, true, false))) { report.Invalid.Add(id); continue; }

                report.Usable.Add(id);
            }
            return report;
        }


        public static bool AllEquipped(IEnumerable<int> ids)
        {
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (eq == null) return false;
            foreach (var id in ids)
                if (id > 0 && !eq.ItemIsEquipped(id, true)) return false;
            return true;
        }

        public static bool ExactlyEquipped(IEnumerable<int> ids)
        {
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (eq == null) return false;

            var wanted = new HashSet<int>();
            foreach (var id in ids) if (id > 0) wanted.Add(id);

            var actual = new HashSet<int>();
            var equipped = eq.GetEquippedItemsAsIntArray();
            if (equipped != null)
                for (var i = 0; i < equipped.Length; i++)
                    if (equipped[i] > 0) actual.Add(equipped[i]);

            return actual.SetEquals(wanted);
        }

        public static string EquipmentMismatch(IEnumerable<int> ids)
        {
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (eq == null) return "equipment manager unavailable";

            var wanted = new HashSet<int>();
            foreach (var id in ids) if (id > 0) wanted.Add(id);

            var actual = new HashSet<int>();
            var equipped = eq.GetEquippedItemsAsIntArray();
            if (equipped != null)
                for (var i = 0; i < equipped.Length; i++)
                    if (equipped[i] > 0) actual.Add(equipped[i]);

            var missing = new List<string>();
            var extra = new List<string>();
            foreach (var id in wanted) if (!actual.Contains(id)) missing.Add(NameOf(id));
            foreach (var id in actual) if (!wanted.Contains(id)) extra.Add(NameOf(id));
            return "missing [" + string.Join(", ", missing) + "]; unexpected [" + string.Join(", ", extra) + "]";
        }


        public static bool TryEquip(IEnumerable<int> ids, bool unequipRest)
        {
            var eq = UnityEngine.Object.FindObjectOfType<PlayerEquipment>();
            if (eq == null) return false;

            var list = new Il2CppSystem.Collections.Generic.List<int>();
            foreach (var id in ids) if (id > 0) list.Add(id);
            if (list.Count == 0) return false;

            if (unequipRest) eq.EquipArrayOfItemsAndUnequipRest(list);
            else eq.EquipArrayOfItems(list);
            return true;
        }
    }
}
