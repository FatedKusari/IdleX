using System;
using IdleX.Menu;
using IdleX.Warnings;
using PlayerMarket;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Market
{
    /// <summary>Sell all but 1 button</summary>
    internal static class SellAllButOne
    {
        private const string ButtonName = "IdleX_SellAllButOne";
        private const string Label = "Sell all but 1";

        public static bool Enabled => Plugin.SellAllButOneEnabled == null || Plugin.SellAllButOneEnabled.Value;

        private static UiButton _button;
        private static PlayerMarketOffer _owner;
        private static float _next;
        private static bool _failed;

        public static void Update(PlayerMarketOffer offer)
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;

            try
            {
                var show = Enabled && offer != null && !offer.IsBuyOffer && offer._selectedItem != null
                           && StackWarnings.OwnedForOffer(offer) >= 2;
                if (!show) { Hide(); return; }

                var minus10 = FindButton(offer, "-10");
                var minus100 = FindButton(offer, "-100");
                if (minus10 == null || minus100 == null) { Hide(); return; }

                var parent = minus10.transform.parent;
                if (parent == null) { Hide(); return; }

                if (_button == null || _button.Go == null || _button.Go.transform.parent != parent)
                {
                    if (_button != null && _button.Go != null) UnityEngine.Object.Destroy(_button.Go);
                    _button = Build(parent, minus10);
                }

                _owner = offer;
                Place(parent, minus10, minus100);
                if (!_button.Go.activeSelf) _button.Go.SetActive(true);
                _button.Go.transform.SetAsLastSibling();
            }
            catch (Exception e) { Fail(e); }
        }

        private static void Hide()
        {
            if (_button != null && _button.Go != null && _button.Go.activeSelf) _button.Go.SetActive(false);
        }

        private static UiButton Build(Transform parent, Button reference)
        {
            var made = NativeUi.Button(parent, Label, Click, 40f);
            made.Go.name = ButtonName;

            NativeUi.GetOrAdd<LayoutElement>(made.Go).ignoreLayout = true;
            var rect = made.Go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var refImage = reference.GetComponent<Image>();
            if (refImage != null) made.Image.color = refImage.color;
            var refText = reference.GetComponentInChildren<TextMeshProUGUI>();
            if (refText != null)
            {
                if (refText.font != null) made.Label.font = refText.font;
                made.Label.fontSize = refText.fontSize;
                made.Label.color = refText.color;
            }

            made.Label.overflowMode = TextOverflowModes.Overflow;
            made.Label.enableAutoSizing = true;
            made.Label.fontSizeMax = made.Label.fontSize;
            made.Label.fontSizeMin = 8f;
            return made;
        }

        private static void Place(Transform parent, Button minus10, Button minus100)
        {
            var parentRect = parent.GetComponent<RectTransform>();
            var a = minus10.GetComponent<RectTransform>();
            var b = minus100.GetComponent<RectTransform>();
            var rect = _button.Go.GetComponent<RectTransform>();
            if (parentRect == null || a == null || b == null) return;

            Vector3 Local(RectTransform r, float x, float y) => parentRect.InverseTransformPoint(r.TransformPoint(new Vector3(x, y, 0f)));

            var aBottomLeft = Local(a, a.rect.xMin, a.rect.yMin);
            var aTopLeft = Local(a, a.rect.xMin, a.rect.yMax);
            var bBottomRight = Local(b, b.rect.xMax, b.rect.yMin);

            var refHeight = Mathf.Abs(aTopLeft.y - aBottomLeft.y);
            var height = refHeight * 0.85f;
            var gap = refHeight * 0.12f;
            var left = aBottomLeft.x;
            var right = bBottomRight.x;
            var top = Mathf.Min(aBottomLeft.y, bBottomRight.y) - gap;

            var centre = parentRect.rect.center;
            rect.sizeDelta = new Vector2(Mathf.Max(60f, right - left), Mathf.Max(12f, height));
            rect.anchoredPosition = new Vector2((left + right) * 0.5f - centre.x, top - height * 0.5f - centre.y);
        }

        private static Button FindButton(PlayerMarketOffer offer, string wanted)
        {
            var buttons = offer.GetComponentsInChildren<Button>(false);
            foreach (var button in buttons)
            {
                if (button == null || button.gameObject.name == ButtonName) continue;
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                if (text == null) continue;
                var shown = (text.text ?? "").Trim().Replace('\u2212', '-').Replace('\u2013', '-');
                if (shown == wanted) return button;
            }
            return null;
        }

        private static void Click()
        {
            try
            {
                var offer = _owner;
                if (offer == null) return;
                var target = StackWarnings.OwnedForOffer(offer) - 1;
                if (target < 1) return;

                offer.SetQuantityInputFieldAmount(target);

                if (offer.GetCurrentQuantity() != target && offer._quantityInputField != null)
                {
                    offer._quantityInputField.text = target.ToString();
                    offer.OnQuantityInputFieldModified();
                }
            }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            if (_failed) return;
            _failed = true;
            Plugin.Logger.LogWarning("[Market] The Sell all but 1 button failed: " + e.Message);
        }
    }
}
