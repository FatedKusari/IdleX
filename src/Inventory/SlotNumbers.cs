using System;
using System.Collections.Generic;
using IdleX.InventoryLayout;
using IdleX.Menu;
using Player.Inventory;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX.Inventory
{
    /// <summary>Inventory Slot Numbers.</summary>
    internal static class SlotNumbers
    {
        private sealed class Label
        {
            public GameObject Go;
            public TextMeshProUGUI Text;
            public int Number;
        }

        private const float TickSeconds = 0.25f;
        private const int CreatePerTick = 40;

        private static readonly Dictionary<int, Label> Labels = new Dictionary<int, Label>();
        private static float _next;
        private static bool _shown;

        public static bool Enabled => Plugin.ShowSlotNumbers != null && Plugin.ShowSlotNumbers.Value;

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + TickSeconds;

            try
            {
                if (!Enabled)
                {
                    if (_shown) HideAll();
                    return;
                }

                var inventory = LayoutOps.Inv();
                var slots = inventory != null ? inventory.InventoryItems : null;
                if (slots == null || slots.Length == 0) return;

                InventoryItem first = null;
                for (var i = 0; i < slots.Length && first == null; i++) first = slots[i];
                if (first == null || !first.gameObject.activeInHierarchy) return;

                _shown = true;
                var created = 0;
                for (var i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    if (slot == null) continue;

                    var id = slot.GetInstanceID();
                    Labels.TryGetValue(id, out var label);
                    if (label == null || label.Go == null)
                    {
                        if (created >= CreatePerTick) continue;
                        label = Create(slot);
                        Labels[id] = label;
                        created++;
                    }

                    var number = slot.Slot + 1;
                    if (label.Number != number)
                    {
                        label.Number = number;
                        label.Text.text = number.ToString();
                        Resize(label, number);
                    }

                    var show = slot.SlotType != InventorySlotType.HiddenSlot && slot.gameObject.activeInHierarchy;
                    if (label.Go.activeSelf != show) label.Go.SetActive(show);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[SlotNumbers] " + e.Message);
                _next = Time.unscaledTime + 5f;
            }
        }

        private static void HideAll()
        {
            _shown = false;
            foreach (var label in Labels.Values)
                if (label != null && label.Go != null && label.Go.activeSelf) label.Go.SetActive(false);
        }

        private static Label Create(InventoryItem slot)
        {
            var go = NativeUi.New("IdleX_SlotNumber", slot.transform);
            NativeUi.GetOrAdd<UnityEngine.UI.LayoutElement>(go).ignoreLayout = true;

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(3f, -3f);
            NativeUi.Rounded(go, new Color(0.03f, 0.1f, 0.14f, 0.82f), 5f);

            var text = NativeUi.Text(go.transform, "", 12f, NativeUi.TextMain, TextAlignmentOptions.Center);
            text.enableWordWrapping = false;
            text.fontStyle = FontStyles.Bold;
            NativeUi.Stretch(text.rectTransform);

            go.transform.SetAsLastSibling();
            var label = new Label { Go = go, Text = text, Number = -1 };
            return label;
        }

        private static void Resize(Label label, int number)
        {
            var digits = number.ToString().Length;
            label.Go.GetComponent<RectTransform>().sizeDelta = new Vector2(9f * digits + 10f, 18f);
        }
    }
}
