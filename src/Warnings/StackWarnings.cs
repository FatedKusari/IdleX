using System;
using System.Collections.Generic;
using Databases;
using IdleMMOServer.Scripts.Shared.Content.Storage;
using IdleX.InventoryLayout;
using Player;
using PlayerMarket;
using Popups;
using UnityEngine;

namespace IdleX.Warnings
{
    internal static class StackWarnings
    {
        public static bool Enabled => Plugin.StackWarningsEnabled == null || Plugin.StackWarningsEnabled.Value;

        private static InventoryItemInteractionPopup _lastPopup;
        private static readonly Dictionary<int, HintLabel> PopupHints = new Dictionary<int, HintLabel>();
        private static readonly HintLabel OfferHint = new HintLabel();
        private static float _nextOfferCheck;
        private static bool _failed;

        public static void Track(InventoryItemInteractionPopup popup)
        {
            _lastPopup = popup;
            UpdatePopup(popup);
        }

        public static void Poll()
        {
            if (_lastPopup != null) UpdatePopup(_lastPopup);
            UpdateSend();
        }

        private static void UpdatePopup(InventoryItemInteractionPopup popup)
        {
            if (popup == null) return;
            try
            {
                var id = popup.GetInstanceID();
                if (!PopupHints.TryGetValue(id, out var label)) PopupHints[id] = label = new HintLabel();

                var message = Enabled && popup.gameObject.activeInHierarchy ? PopupMessage(popup) : null;
                var info = popup._itemInfo;
                if (message == null || info == null) { label.Hide(); return; }

                label.ShowInList(info.transform, true, message);
            }
            catch (Exception e) { Fail("item popup", e); }
        }

        private static string PopupMessage(InventoryItemInteractionPopup popup)
        {
            if (popup._item == null) return null;

            var available = popup._maxAmount;
            if (available <= 0) return null;

            var picked = PickedAmount(popup);
            var lastOne = available == 1;
            var allPicked = lastOne || picked >= available;
            if (!allPicked) return null;

            if (IsSacrificePicker(popup))
                return lastOne ? "Sure you want to sacrifice the last one?" : "Sure you want to get rid of all of them?";

            if (!CanGetRidOfIt(popup)) return null;
            return lastOne
                ? "This is your last item, careful when selling, sending to a player or sacrificing."
                : "You have picked all of them, careful when selling, sending to a player or sacrificing.";
        }

        private static int PickedAmount(InventoryItemInteractionPopup popup)
        {
            try { return popup.ParseAmountField(); }
            catch (Exception) { return 0; }
        }

        private static bool IsSacrificePicker(InventoryItemInteractionPopup popup)
        {
            var button = popup._customActionButtonGO;
            if (button == null || !button.activeInHierarchy) return false;
            var label = popup._customActionButtonText != null ? popup._customActionButtonText.text : null;
            return label != null && label.IndexOf("sacrific", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool CanGetRidOfIt(InventoryItemInteractionPopup popup) =>
            Active(popup._sellButtonGO) || Active(popup._sellButtonsGO) || Active(popup._sacrificeButtonGO) || Active(popup._sendToPlayerButtonGO);

        private static bool Active(GameObject go) => go != null && go.activeInHierarchy;

        private static SendItemToPlayerPopup _send;
        private static readonly HintLabel SendHint = new HintLabel();

        public static void TrackSend(SendItemToPlayerPopup popup) => _send = popup;

        private static void UpdateSend()
        {
            if (_send == null) return;
            try
            {
                var message = Enabled && _send.gameObject.activeInHierarchy ? SendMessage(_send) : null;
                if (message == null) { SendHint.Hide(); return; }

                var slider = _send._itemAmountSlider;
                var useSlider = slider != null && slider.gameObject.activeInHierarchy;
                var anchor = useSlider ? slider.GetComponent<RectTransform>()
                    : _send._targetUsernameInputField != null ? _send._targetUsernameInputField.GetComponent<RectTransform>() : null;
                if (anchor == null) { SendHint.Hide(); return; }

                SendHint.ShowAbove(anchor, _send.transform, message, useSlider ? 12f : 6f);
            }
            catch (Exception e) { Fail("send popup", e); }
        }

        private static string SendMessage(SendItemToPlayerPopup popup)
        {
            var items = popup._itemsToSend;
            var inventory = LayoutOps.Inv();
            if (items == null || inventory == null || ItemDatabase.ItemList == null) return null;
            var single = items.Count == 1;

            foreach (var kv in items)
            {
                if (!ItemDatabase.ItemList.TryGetValue(kv.Key, out var item) || item == null) continue;
                var inBag = inventory.GetInventoryOnlyAmount(item);
                var inChest = ChestAmount(item);
                if (inBag <= 0 && inChest <= 0) continue;

                var picked = single ? popup.ParseAmountField() : kv.Value;
                var allOfBag = inBag > 0 && picked >= inBag;
                var allOfChest = inChest > 0 && picked >= inChest;
                if (!allOfBag && !allOfChest) continue;

                if (!single) return "Careful, this sends everything you have of at least one item.";
                var owned = allOfBag ? inBag : inChest;
                return owned == 1 ? "This is your last item, sure you want to send it?" : "Sure you want to send all of them?";
            }
            return null;
        }

        private static readonly StorageType[] Chests =
        {
            StorageType.FoodStorage, StorageType.AmmunitionStorage, StorageType.SeedStorage, StorageType.OreStorage,
            StorageType.PotionStorage, StorageType.KeyStorage
        };

        private static long ChestAmount(Item item)
        {
            long total = 0;
            try
            {
                var storages = PlayerData.Instance != null ? PlayerData.Instance.Storages : null;
                if (storages == null) return 0;
                foreach (var type in Chests)
                {
                    try { total += Math.Max(0, storages.GetItemAmount(type, item.ItemId)); } catch (Exception) { }
                }
            }
            catch (Exception) { }
            return total;
        }

        private static TMPro.TextMeshProUGUI FindHeading(Component form, string wanted)
        {
            foreach (var text in form.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                if (text != null && text.name != "IdleX_StackHint" && text.transform.parent != null && text.transform.parent.name != "IdleX_StackHint"
                    && string.Equals((text.text ?? "").Trim(), wanted, StringComparison.OrdinalIgnoreCase))
                    return text;
            return null;
        }

        public static void UpdateOffer(PlayerMarketOffer offer)
        {
            if (Time.unscaledTime < _nextOfferCheck) return;
            _nextOfferCheck = Time.unscaledTime + 0.15f;

            try
            {
                string message = null;
                if (Enabled && offer != null && !offer.IsBuyOffer && offer._selectedItem != null)
                {
                    var owned = OwnedForOffer(offer);
                    if (owned > 0 && offer.GetCurrentQuantity() >= owned) message = "Sure you want to sell them all?";
                }

                var box = offer != null && offer._quantityInputField != null ? offer._quantityInputField.GetComponent<RectTransform>() : null;
                if (message == null || box == null) { OfferHint.Hide(); return; }

                var heading = FindHeading(offer, "Quantity");
                if (heading == null || !OfferHint.ShowBeside(heading, box, offer.transform, message))
                    OfferHint.ShowAbove(box, offer.transform, message);
            }
            catch (Exception e) { Fail("market offer", e); }
        }

        internal static int OwnedForOffer(PlayerMarketOffer offer)
        {
            try
            {
                var shown = offer._quantityOwnedAmountText != null ? offer._quantityOwnedAmountText.text : null;
                if (shown != null && int.TryParse(shown.Replace(",", "").Trim(), out var parsed)) return parsed;
            }
            catch (Exception) { }

            var inventory = LayoutOps.Inv();
            var inBag = inventory != null ? inventory.GetInventoryOnlyAmount(offer._selectedItem) : 0;
            return inBag + offer._reservedFromEdit;
        }

        private static void Fail(string where, Exception e)
        {
            if (_failed) return;
            _failed = true;
            Plugin.Logger.LogWarning("[Warnings] The " + where + " warning failed: " + e.Message);
        }
    }
}
