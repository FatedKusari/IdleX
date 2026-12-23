using System;
using System.Collections.Generic;
using System.Globalization;
using Databases;
using Equipment;
using IdleMMOServer.Scripts.Shared.Data.Items;
using IdleX.Menu;
using IdleX.OfflineLog;
using Player.Inventory;
using Profile;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Features
{
    public enum PriceSource
    {
        GameSellPrice,
        PlayerMarket
    }

    /// <summary>Adds a "Character worth" line under "Offline progress hours" on the profile panel.</summary>
    internal static class AccountValue
    {
        private const string LabelName = "IdleX_AccountValue";
        private const long PriceRefreshMs = 60_000;

        private static TextMeshProUGUI _label;
        private static PlayerInventory _inventory;
        private static PlayerEquipment _equipment;
        private static string _lastText;
        private static int _frame;
        private static long _lastPriceRequest = -1;

        public static void Attach(ProfilePanel panel)
        {
            var source = panel._offlineProgressCapText;
            if (source == null) return;

            var parent = source.transform.parent;
            if (_label == null || _label.transform.parent != parent)
            {
                var existing = parent.Find(LabelName);
                if (existing != null)
                {
                    _label = existing.GetComponent<TextMeshProUGUI>();
                }
                else
                {
                    var clone = Object.Instantiate(source.gameObject, parent, false);
                    clone.name = LabelName;

                    var copiedButton = clone.transform.Find(OfflineProfileButton.ButtonName);
                    if (copiedButton != null) Object.DestroyImmediate(copiedButton.gameObject);

                    var localization = clone.GetComponent<LocalizationText>();
                    if (localization != null) Object.DestroyImmediate(localization);

                    clone.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);

                    if (parent.GetComponent<LayoutGroup>() == null)
                    {
                        var rect = clone.GetComponent<RectTransform>();
                        var sourceRect = source.GetComponent<RectTransform>();
                        rect.anchoredPosition = sourceRect.anchoredPosition - new Vector2(0f, sourceRect.rect.height + 2f);
                    }

                    _label = clone.GetComponent<TextMeshProUGUI>();
                }
                _lastText = null;
            }

            Refresh();
        }

        public static void Tick()
        {
            if (_label == null) return;
            if (++_frame % 60 != 0) return;
            Refresh();
        }

        public static void Refresh()
        {
            try
            {
                var label = _label;
                if (label == null) return;

                var enabled = Plugin.AccountValueEnabled.Value;
                if (label.gameObject.activeSelf != enabled) label.gameObject.SetActive(enabled);
                if (!enabled || !label.gameObject.activeInHierarchy) return;

                var text = Build();
                if (text != _lastText)
                {
                    _lastText = text;
                    label.text = text;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[AccountValue] " + e.Message);
            }
        }

        private static string Build()
        {
            var inventory = GetInventory();
            if (inventory == null) return "Character worth: -";

            var useMarket = Plugin.AccountValueSource.Value == PriceSource.PlayerMarket;
            PlayerMarketApiManager market = null;
            var prices = default(Il2CppSystem.Collections.Generic.Dictionary<int, LatestPricesResultWithAverage>);

            if (useMarket)
            {
                market = PlayerMarketApiManager.Instance;
                if (market != null)
                {
                    RequestPrices(market);
                    prices = market._cachedLatestPrices;
                    if (prices == null || prices.Count == 0) return "Character worth: loading market prices...";
                }
            }

            var usePrices = market != null && prices != null;

            long inventoryValue = 0;
            var items = inventory.GetInventoryItems();
            var seen = new HashSet<int>();
            for (var i = 0; items != null && i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || !seen.Add(item.ItemId)) continue;

                long amount = inventory.GetInventoryOnlyAmount(item);
                if (amount <= 0) continue;

                inventoryValue += UnitPrice(item, market, prices, usePrices) * amount;
            }

            long equippedValue = 0;
            var equippedCount = 0;
            var equipment = GetEquipment();
            if (equipment != null)
            {
                var worn = equipment.GetEquippedItems;
                if (worn != null)
                {
                    foreach (var kv in worn)
                    {
                        var item = kv.Value;
                        if (item == null) continue;

                        long amount = 1;
                        if (kv.Key == EquipmentSlot.Ammunition) amount = Math.Max(1, equipment.GetAmmunitionAmount());

                        equippedValue += UnitPrice(item, market, prices, usePrices) * amount;
                        equippedCount++;
                    }
                }
            }

            long gold = ReadGold(inventory);

            var total = inventoryValue + equippedValue + gold;

            if (_loggedBreakdown != total)
            {
                _loggedBreakdown = total;
                Plugin.Logger.LogInfo($"[CharacterWorth] inventory={inventoryValue:N0} equipped={equippedValue:N0} ({equippedCount} items) gold={gold:N0} total={total:N0} ({(usePrices ? "market" : "game")} prices)");
            }

            return $"Character worth: {Format(total)} ({(usePrices ? "market" : "game")})";
        }

        private static long _loggedBreakdown = -1;

        private static long UnitPrice(Item item, PlayerMarketApiManager market,
            Il2CppSystem.Collections.Generic.Dictionary<int, LatestPricesResultWithAverage> prices, bool usePrices)
        {
            long unit = 0;
            if (usePrices) unit = market.GetMarketPriceToDisplay(item.ItemId, prices);
            if (unit <= 0) unit = ItemDatabase.GetItemSellValue(item, 1);
            return unit;
        }

        private static long ReadGold(PlayerInventory inventory)
        {
            try
            {
                var text = inventory.Gold.ToString();
                if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out var value) ||
                    decimal.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out value))
                    return (long)Math.Floor(value);
                Plugin.Logger.LogWarning("[CharacterWorth] Couldn't read gold from '" + text + "'");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[CharacterWorth] Couldn't read gold: " + e.Message);
            }
            return 0;
        }

        private static PlayerEquipment GetEquipment()
        {
            if (_equipment == null) _equipment = Object.FindObjectOfType<PlayerEquipment>();
            return _equipment;
        }

        private static PlayerInventory GetInventory()
        {
            if (_inventory != null) return _inventory;

            var all = Resources.FindObjectsOfTypeAll<PlayerInventory>();
            if (all == null) return null;
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].gameObject.scene.IsValid()) continue; // skip prefabs/assets
                _inventory = all[i];
                break;
            }
            return _inventory;
        }

        private static void RequestPrices(PlayerMarketApiManager market)
        {
            var now = Environment.TickCount64;
            if (_lastPriceRequest >= 0 && now - _lastPriceRequest < PriceRefreshMs) return;
            _lastPriceRequest = now;

            try { market.GetLatestPricesCached(); }
            catch (Exception e) { Plugin.Logger.LogWarning("[AccountValue] Couldn't request market prices: " + e.Message); }
        }

        private static string Format(long value)
        {
            var c = CultureInfo.InvariantCulture;
            if (value >= 1_000_000_000) return (value / 1e9).ToString("0.##", c) + "B";
            if (value >= 1_000_000) return (value / 1e6).ToString("0.##", c) + "M";
            if (value >= 10_000) return (value / 1e3).ToString("0.#", c) + "K";
            return value.ToString("N0", c);
        }
    }
}
