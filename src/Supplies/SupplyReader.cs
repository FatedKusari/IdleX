using System;
using System.Collections.Generic;
using System.Linq;
using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using Player;
using IdleX.Loadouts;
using Player.Inventory;
using IdleMMOServer.Scripts.Shared.Upgrades;
using Upgrades;
using IdleMMOServer.Scripts.Shared.Content.Storage;

namespace IdleX.Supplies
{
    public sealed class FoodRow
    {
        public string Name;
        public Item Item;
        public UnityEngine.Sprite Icon;
        public long InInventory;
        public long InStorage;
        public int HealPerItem;
        public long Amount => InInventory + InStorage;
        public long TotalHeal => Amount * HealPerItem;
    }

    public sealed class PotionStockRow
    {
        public string Name;
        public Item Item;
        public UnityEngine.Sprite Icon;
        public long InInventory;
        public long InStorage;
        public PotionType Type;
        public int SecondsPerPotion;
        public long Amount => InInventory + InStorage;
        public long TotalSeconds => Amount * SecondsPerPotion;
    }

    public sealed class PotionRow
    {
        public string Name;
        public PotionType Type;
        public UnityEngine.Sprite Icon;
        public int SecondsLeft;
        public bool Permanent => SecondsLeft < 0;
        public int StrengthPercent;
    }

    public sealed class SupplySnapshot
    {
        public readonly List<FoodRow> Food = new List<FoodRow>();
        public readonly List<PotionRow> Potions = new List<PotionRow>();
        public readonly List<PotionStockRow> PotionStock = new List<PotionStockRow>();
        public long TotalPotions, TotalPotionsInInventory, TotalPotionsInStorage;
        public long TotalFood, TotalInInventory, TotalInStorage;
        public long TotalHeal;
        public string Error;
    }

    /// <summary>Reads food in the player's inventory and the potions currently running.</summary>
    public static class SupplyReader
    {
        public static bool LogNextRead;

        public static SupplySnapshot Read()
        {
            var snap = new SupplySnapshot();
            try
            {
                var inv = UnityEngine.Object.FindObjectOfType<PlayerInventory>();
                var potions = UnityEngine.Object.FindObjectOfType<PlayerPotions>();
                if (inv == null || potions == null)
                {
                    snap.Error = "Not in game yet - log in to a character first.";
                    return snap;
                }

                ReadFood(inv, snap);
                ReadPotions(potions, snap);
                ReadPotionStock(inv, snap);
            }
            catch (Exception ex)
            {
                snap.Error = "Couldn't read supplies: " + ex.Message;
                Plugin.Logger.LogWarning($"[Supplies] {ex}");
            }
            return snap;
        }

        private static bool IsFood(Item item)
        {
            if (item == null) return false;
            if (item.Category == ItemCategory.Food) return true;
            try { return ItemDatabase.GetItemCategory(item) == ItemCategory.Food; }
            catch { return false; }
        }

        private static void ReadFood(PlayerInventory inv, SupplySnapshot snap)
        {
            var db = ItemDatabase.ItemList;
            if (db == null) return;

            var storages = PlayerData.Instance != null ? PlayerData.Instance.Storages : null;

            var foodItems = 0;
            foreach (var kv in db)
            {
                var item = kv.Value;
                if (!IsFood(item)) continue;
                if (item.HealthAppliedOnConsume <= 0) continue;
                foodItems++;

                long bag = 0, chest = 0;
                try { bag = inv.GetInventoryOnlyAmount(item); } catch { }
                try { if (storages != null) chest = storages.GetItemAmount(StorageType.FoodStorage, item.ItemId); } catch { }

                if (bag <= 0 && chest <= 0) continue;

                snap.Food.Add(new FoodRow
                {
                    Name = NiceNames.Item(item.Name),
                    Item = item,
                    Icon = Icons.Get(item),
                    InInventory = Math.Max(0, bag),
                    InStorage = Math.Max(0, chest),
                    HealPerItem = item.HealthAppliedOnConsume
                });
            }

            snap.Food.Sort((a, b) =>
            {
                var c = b.HealPerItem.CompareTo(a.HealPerItem);   // best food first
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            });
            snap.TotalInInventory = snap.Food.Sum(f => f.InInventory);
            snap.TotalInStorage = snap.Food.Sum(f => f.InStorage);
            snap.TotalFood = snap.TotalInInventory + snap.TotalInStorage;
            snap.TotalHeal = snap.Food.Sum(f => f.TotalHeal);

            if (LogNextRead)
            {
                LogNextRead = false;
                var slots = inv.InventoryItems;
                var slotsWithItems = 0;
                var sample = new System.Text.StringBuilder();
                if (slots != null)
                    for (var i = 0; i < slots.Length; i++)
                    {
                        var it = slots[i] != null ? slots[i].Item : null;
                        if (it == null) continue;
                        slotsWithItems++;
                        if (sample.Length < 160) sample.Append($"{it.Name}={it.Category}; ");
                    }
                Plugin.Logger.LogInfo($"[Supplies] items in db: {db.Count}, food items found: {foodItems}, " +
                                      $"food rows: {snap.Food.Count} (bag {snap.TotalInInventory}, chest {snap.TotalInStorage}), " +
                                      $"storage manager: {(storages != null)}, inventory slots with items: {slotsWithItems}. Sample: {sample}");
            }
        }

        private static void ReadPotionStock(PlayerInventory inv, SupplySnapshot snap)
        {
            var db = ItemDatabase.ItemList;
            if (db == null) return;

            var storages = PlayerData.Instance != null ? PlayerData.Instance.Storages : null;

            foreach (var kv in db)
            {
                var item = kv.Value;
                if (item == null || item.Category != ItemCategory.Potions || item.PotionType == PotionType.None) continue;

                long bag = 0, chest = 0;
                try { bag = inv.GetInventoryOnlyAmount(item); } catch { }
                try { if (storages != null) chest = storages.GetItemAmount(StorageType.PotionStorage, item.ItemId); } catch { }

                if (bag <= 0 && chest <= 0) continue;

                snap.PotionStock.Add(new PotionStockRow
                {
                    Name = NiceNames.Item(item.Name),
                    Item = item,
                    Icon = Icons.Get(item),
                    InInventory = Math.Max(0, bag),
                    InStorage = Math.Max(0, chest),
                    Type = item.PotionType,
                    SecondsPerPotion = PotionSecondsEach(item.PotionType)
                });
            }

            snap.PotionStock.Sort((a, b) =>
            {
                var c = b.Amount.CompareTo(a.Amount);
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            });
            snap.TotalPotionsInInventory = snap.PotionStock.Sum(p => p.InInventory);
            snap.TotalPotionsInStorage = snap.PotionStock.Sum(p => p.InStorage);
            snap.TotalPotions = snap.TotalPotionsInInventory + snap.TotalPotionsInStorage;
        }

        public static int PotionSecondsEach(PotionType type)
        {
            switch (type)
            {
                case PotionType.Forgery: return 3 * 60;
                case PotionType.DragonfirePotion: return 60;
                case PotionType.Swiftness:
                case PotionType.Negotiation:
                case PotionType.Resurrection:
                case PotionType.TurkeyPower:
                case PotionType.GreatSight:
                case PotionType.Trickery:
                case PotionType.DarkMagic:
                case PotionType.Survivability:
                case PotionType.PurePower:
                case PotionType.AncientKnowledge:
                case PotionType.Ascension:
                case PotionType.ArcanePotion:
                    return 10 * 60;
                default: return 0;
            }
        }

        public static string LongDuration(long totalSeconds)
        {
            if (totalSeconds <= 0) return "0s";
            var d = totalSeconds / 86400;
            var h = totalSeconds % 86400 / 3600;
            var m = totalSeconds % 3600 / 60;
            var s = totalSeconds % 60;
            if (d > 0) return $"{d:N0}d {h}h {m}m";
            if (h > 0) return $"{h}h {m}m";
            if (m > 0) return s > 0 ? $"{m}m {s}s" : $"{m}m";
            return $"{s}s";
        }

        public static string ShortDuration(long totalSeconds)
        {
            if (totalSeconds <= 0) return "0s";
            var d = totalSeconds / 86400;
            var h = totalSeconds % 86400 / 3600;
            var m = totalSeconds % 3600 / 60;
            if (d > 0) return $"{d:N0}d {h}h";
            if (h > 0) return $"{h}h {m}m";
            if (m > 0) return $"{m}m";
            return $"{totalSeconds}s";
        }

        private static void ReadPotions(PlayerPotions potions, SupplySnapshot snap)
        {
            var permanentNegotiation = false;
            try
            {
                var up = UpgradeManager.Instance;
                permanentNegotiation = up != null
                    && up.IsUnlocked(UpgradeType.upgrade_last_negotiation)
                    && !up.IsUpgradeBenefitDisabled(UpgradeType.upgrade_last_negotiation);
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"[Supplies] Couldn't read permanent negotiation: {ex.Message}"); }

            if (permanentNegotiation)
                snap.Potions.Add(new PotionRow { Name = PotionName(PotionType.Negotiation), Type = PotionType.Negotiation, Icon = Icons.ForPotion(PotionType.Negotiation), SecondsLeft = -1 });

            var seconds = potions.PotionSeconds;
            if (seconds == null) return;

            foreach (var kv in seconds)
            {
                if (kv.Key == PotionType.None || kv.Value <= 0) continue;
                if (kv.Key == PotionType.Negotiation && permanentNegotiation) continue;

                var strength = 0;
                try
                {
                    var byType = PotionDataDatabase.PotionsByType;
                    if (byType != null && byType.ContainsKey(kv.Key))
                        strength = byType[kv.Key].EffectStrengthPercentage;
                }
                catch { /* strength is optional */ }

                snap.Potions.Add(new PotionRow
                {
                    Name = PotionName(kv.Key),
                    Type = kv.Key,
                    Icon = Icons.ForPotion(kv.Key),
                    SecondsLeft = kv.Value,
                    StrengthPercent = strength
                });
            }

            snap.Potions.Sort((a, b) =>
            {
                if (a.Permanent != b.Permanent) return a.Permanent ? -1 : 1;
                return b.SecondsLeft.CompareTo(a.SecondsLeft);
            });
        }

        private static string PotionName(PotionType type)
        {
            var name = NiceNames.Slot(type.ToString());
            return name.EndsWith("Potion") ? name : name + " Potion";
        }

        public static string Duration(int totalSeconds)
        {
            if (totalSeconds < 0) return "Permanent";
            var h = totalSeconds / 3600;
            var m = totalSeconds % 3600 / 60;
            var s = totalSeconds % 60;
            return h > 0 ? $"{h}h {m:00}m {s:00}s" : m > 0 ? $"{m}m {s:00}s" : $"{s}s";
        }
    }
}
