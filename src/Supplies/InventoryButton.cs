using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using IdleX.InventoryLayout;
using Navigation;
using Player.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace IdleX.Supplies
{
    internal static class InventoryButton
    {
        private const string ButtonName = "IdleX_SuppliesButton";
        private const string LayoutButtonName = "IdleX_LayoutButton";
        private const string FullText = "Show food/potions";
        private const string LayoutText = "Layout";
        private const float Gap = 8f;
        private const float MaxWidth = 260f;
        private const float Height = 34f;
        private const float LabelPadding = 20f;
        private const float FontSize = 17f;

        private static readonly Color Teal = new Color(0.133f, 0.569f, 0.482f, 1f);
        private static GameObject _button;
        private static TextMeshProUGUI _spaceText;
        private static string _placedFor;
        private static string _layoutKey;
        private static bool _fits = true;
        private static Sprite _compactIcon;
        private static TextMeshProUGUI _label;
        private static Image _icon;
        private static int _frame;

        private static GameObject _layoutButton;
        private static TextMeshProUGUI _layoutLabel;
        private static Image _layoutIcon;
        private static Sprite _bagIcon;
        private static bool _layoutFits = true;

        public static void Ensure(PlayerInventory inventory)
        {
            try
            {
                var text = inventory != null ? inventory._inventorySpaceText : null;
                if (text == null) return;

                _spaceText = text;
                var parent = text.transform.parent;
                var existing = parent.Find(ButtonName);
                _button = existing != null ? existing.gameObject : Build(text, parent);
                var existingLayout = parent.Find(LayoutButtonName);
                _layoutButton = existingLayout != null ? existingLayout.gameObject : BuildLayout(text, parent);
                if (_button != null)
                {
                    Replace();
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't add the inventory button: " + e);
            }
        }

        private static float _nextForce;

        public static void Tick()
        {
            if (_button == null || _spaceText == null) return;
            if (!_spaceText.gameObject.activeInHierarchy) return;

            var force = Time.unscaledTime >= _nextForce;
            if (!force && ++_frame % 4 != 0) return;
            if (!force && LayoutKey() == _layoutKey) return;

            _nextForce = Time.unscaledTime + 1f;
            Replace();
        }

        private static string LayoutKey()
        {
            var text = _spaceText;
            var parent = text.transform.parent.GetComponent<RectTransform>();
            var pos = text.transform.position;
            return $"{Screen.width}x{Screen.height}|{text.text}|{text.rectTransform.rect.width:0}|{pos.x:0.#},{pos.y:0.#}|{(parent != null ? parent.rect.width : 0f):0}";
        }

        private static void Replace()
        {
            try
            {
                if (_button == null || _spaceText == null) return;
                Place(_button.GetComponent<RectTransform>(), _spaceText);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't place the inventory button: " + e);
            }
        }

        public static void Refresh()
        {
            Replace();
            ApplyVisibility();
        }

        private static void ApplyVisibility()
        {
            if (_button != null) _button.SetActive(SuppliesFeature.Enabled && _fits);
            if (_layoutButton != null) _layoutButton.SetActive(LayoutFeature.Enabled && _layoutFits);
        }

        private static GameObject Build(TextMeshProUGUI text, Transform parent)
        {
            var go = MakeButton(ButtonName, FullText, text, parent, () => SuppliesWindow.Toggle(), out var label, out var icon);
            _label = label;
            _icon = icon;
            return go;
        }

        private static GameObject BuildLayout(TextMeshProUGUI text, Transform parent)
        {
            var go = MakeButton(LayoutButtonName, LayoutText, text, parent, () => LayoutWindow.Toggle(), out var label, out var icon);
            _layoutLabel = label;
            _layoutIcon = icon;
            return go;
        }

        private static GameObject MakeButton(string name, string labelText, TextMeshProUGUI text, Transform parent, Action onClick, out TextMeshProUGUI labelOut, out Image iconOut)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);

            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(Height, Height);

            go.AddComponent<LayoutElement>().ignoreLayout = true;

            var image = go.AddComponent<ProceduralImage>();
            image.color = Teal;
            go.AddComponent<UniformModifier>().radius = 4f;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener((UnityAction)(() => onClick()));

            var labelGo = new GameObject("Text");
            labelGo.layer = go.layer;
            var labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(6f, 0f);
            labelRect.offsetMax = new Vector2(-6f, 0f);

            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.enabled = false;
            if (text.font != null) label.font = text.font;
            label.text = labelText;
            label.fontSize = FontSize;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.raycastTarget = false;

            var iconGo = new GameObject("Icon");
            iconGo.layer = go.layer;
            var iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(4f, 4f);
            iconRect.offsetMax = new Vector2(-4f, -4f);
            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            iconGo.SetActive(false);
            labelOut = label;
            iconOut = icon;
            return go;
        }


        private static Vector2 ToLocal(RectTransform space, Vector3 world) => space.InverseTransformPoint(world);

        private static void Place(RectTransform button, TextMeshProUGUI text)
        {
            var parent = text.transform.parent.GetComponent<RectTransform>();
            if (parent == null)
            {
                Plugin.Logger.LogWarning("[Supplies] The header of the space text has no RectTransform; can't place the inventory button.");
                return;
            }

            var textRect = text.rectTransform;
            var corners = new Il2CppStructArray<Vector3>(4);
            textRect.GetWorldCorners(corners);
            var textMin = ToLocal(parent, corners[0]);
            var textMax = ToLocal(parent, corners[2]);

            var localWidth = Mathf.Max(1f, textMax.x - textMin.x);
            var ratio = localWidth / Mathf.Max(1f, textRect.rect.width);

            var wanted = string.IsNullOrEmpty(text.text) ? 150f : text.GetPreferredValues(text.text).x * ratio;
            var textWidth = Mathf.Min(wanted, localWidth);

            float start;
            switch (text.horizontalAlignment)
            {
                case HorizontalAlignmentOptions.Right: start = textMax.x - textWidth; break;
                case HorizontalAlignmentOptions.Center: start = (textMin.x + textMax.x) / 2f - textWidth / 2f; break;
                default: start = textMin.x; break;
            }
            var left = start + textWidth + 20f;
            var midY = (textMin.y + textMax.y) / 2f;

            try { FindParts(); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Supplies] Couldn't find the button parts: " + e); }
            var label = _label;
            var icon = _icon;
            if (label == null || icon == null)
                Plugin.Logger.LogWarning($"[Supplies] Inventory button parts missing (label {(label != null)}, icon {(icon != null)}).");

            var fullWidth = 190f;
            try { if (label != null) fullWidth = label.GetPreferredValues(FullText).x + LabelPadding; }
            catch (Exception e) { Plugin.Logger.LogWarning("[Supplies] Couldn't measure the button label: " + e.Message); }

            var room = RoomRight(parent, text, left, midY, fullWidth, out var edge, out var blocked);

            float width;
            bool compact;
            if (room >= fullWidth) { width = Mathf.Min(fullWidth, MaxWidth); compact = false; _fits = true; }
            else if (room >= Height) { width = Height; compact = true; _fits = true; }
            else { width = Height; compact = true; _fits = false; }

            if (label != null) { label.enabled = !compact; label.gameObject.SetActive(!compact); }
            if (icon != null)
            {
                icon.gameObject.SetActive(compact);
                if (compact && icon.sprite == null) icon.sprite = CompactIcon();
                icon.enabled = compact && icon.sprite != null;
                if (compact && icon.sprite == null && label != null)
                {
                    label.enabled = true;
                    label.gameObject.SetActive(true);
                    label.text = "F/P";
                }
                else if (label != null) label.text = FullText;
            }

            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0.5f);
            button.pivot = new Vector2(0f, 0.5f);
            button.sizeDelta = new Vector2(width, Height);
            var center = parent.rect.center;
            button.anchoredPosition = new Vector2(left - center.x, midY - center.y);

            _placedFor = text.text;
            _layoutKey = LayoutKey();
            try { PlaceLayout(button, parent, text, left, width, compact, midY); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Supplies] Couldn't place the Layout button: " + e.Message); }
            ApplyVisibility();

            var summary = $"{(_fits ? (compact ? "icon" : "label") : "hidden")} {width:0}px, room {room:0}px of {fullWidth:0} needed, to {edge}{(blocked ? ", stopped by another control" : "")}";
            if (summary != _lastSummary)
            {
                _lastSummary = summary;
                Plugin.Logger.LogInfo($"[Supplies] Inventory button next to '{text.text}': {summary} (header {parent.rect.width:0}px, '{parent.name}').");
            }
        }

        private static string _lastSummary;

        private static float RoomRight(RectTransform parent, TextMeshProUGUI text, float left, float midY, float needed, out string edge, out bool blocked)
        {
            var fullWidth = needed;
            var limit = parent.rect.xMax - 12f;
            edge = "header";
            if (limit - left < fullWidth)
            {
                var ancestor = parent.parent;
                for (var depth = 0; depth < 4 && ancestor != null; depth++, ancestor = ancestor.parent)
                {
                    var ancestorRect = ancestor.GetComponent<RectTransform>();
                    if (ancestorRect == null) break;
                    var corners2 = new Il2CppStructArray<Vector3>(4);
                    ancestorRect.GetWorldCorners(corners2);
                    var ancestorEdge = ToLocal(parent, corners2[2]).x - 12f;
                    if (ancestorEdge - left >= fullWidth)
                    {
                        limit = left + fullWidth;   // only as far as the full label needs
                        edge = "'" + ancestor.name + "'";
                        break;
                    }
                }
            }

            var edgeLimit = limit;
            try { limit = Mathf.Min(limit, NearestObstacleLeft(parent, left, midY, Height * 0.5f, limit, text.transform)); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Supplies] Obstacle search failed (ignored): " + e); }
            blocked = limit < edgeLimit - 0.5f;
            var room = limit - left;
            return room;
        }

        private static float NearestObstacleLeft(RectTransform parent, float left, float midY, float halfHeight, float limit, Transform spaceText)
        {
            var best = limit;
            var seen = new Il2CppStructArray<Vector3>(4);
            var parentWidth = parent.rect.width;

            void Consider(RectTransform rect)
            {
                rect.GetWorldCorners(seen);
                var min = ToLocal(parent, seen[0]);
                var max = ToLocal(parent, seen[2]);

                if (max.y < midY - halfHeight || min.y > midY + halfHeight) return;
                if (min.x < left || min.x >= best) return;
                if (max.x - min.x > parentWidth * 0.6f) return;
                best = min.x - 8f;
            }

            void Scan(Transform container)
            {
                if (container == null) return;
                for (var i = 0; i < container.childCount; i++)
                {
                    var child = container.GetChild(i);
                    if (child == null || child.name == ButtonName || child.name == LayoutButtonName || child == spaceText || child == parent) continue;
                    if (!child.gameObject.activeInHierarchy) continue;
                    var rect = child.GetComponent<RectTransform>();
                    if (rect != null) Consider(rect);
                }
            }

            Scan(parent);
            Scan(parent.parent);

            try
            {
                var canvas = parent.GetComponentInParent<Canvas>();
                var root = canvas != null ? canvas.rootCanvas : null;
                foreach (var selectable in Object.FindObjectsOfType<Selectable>())
                {
                    if (selectable == null || !selectable.gameObject.activeInHierarchy) continue;
                    if (_button != null && selectable.transform.IsChildOf(_button.transform)) continue;
                    if (_layoutButton != null && selectable.transform.IsChildOf(_layoutButton.transform)) continue;
                    var other = selectable.GetComponentInParent<Canvas>();
                    if (root != null && (other == null || other.rootCanvas != root)) continue;

                    var rect = selectable.GetComponent<RectTransform>();
                    if (rect != null) Consider(rect);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't scan for header buttons: " + e.Message);
            }
            return best;
        }

        private static void FindParts()
        {
            FindParts(_button, ref _label, ref _icon);
            FindParts(_layoutButton, ref _layoutLabel, ref _layoutIcon);
        }

        private static void FindParts(GameObject button, ref TextMeshProUGUI label, ref Image icon)
        {
            if (button == null) return;
            if (label == null) label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (icon == null)
            {
                var own = button.GetComponent<Image>();
                foreach (var image in button.GetComponentsInChildren<Image>(true))
                {
                    if (image == null || own != null && image.gameObject == own.gameObject) continue;
                    icon = image;
                    break;
                }
            }
        }

        private static void PlaceLayout(RectTransform supplies, RectTransform parent, TextMeshProUGUI text, float suppliesLeft, float suppliesWidth, bool suppliesCompact, float midY)
        {
            if (_layoutButton == null) return;

            var suppliesShown = SuppliesFeature.Enabled && _fits;
            var start = suppliesShown ? suppliesLeft + suppliesWidth + Gap : suppliesLeft;
            var wantWords = !(suppliesShown && suppliesCompact);

            var fullWidth = 90f;
            try { if (_layoutLabel != null) fullWidth = _layoutLabel.GetPreferredValues(LayoutText).x + LabelPadding; }
            catch (Exception) { }

            var room = RoomRight(parent, text, start, midY, wantWords ? fullWidth : Height, out _, out _);

            float width;
            bool compact;
            if (wantWords && room >= fullWidth) { width = fullWidth; compact = false; _layoutFits = true; }
            else if (room >= Height) { width = Height; compact = true; _layoutFits = true; }
            else { width = Height; compact = true; _layoutFits = false; }

            if (_layoutLabel != null)
            {
                _layoutLabel.text = LayoutText;
                _layoutLabel.enabled = !compact;
                _layoutLabel.gameObject.SetActive(!compact);
            }
            if (_layoutIcon != null)
            {
                _layoutIcon.gameObject.SetActive(compact);
                if (compact && _layoutIcon.sprite == null) _layoutIcon.sprite = BagIcon();
                _layoutIcon.enabled = compact && _layoutIcon.sprite != null;
                if (compact && _layoutIcon.sprite == null && _layoutLabel != null)
                {
                    _layoutLabel.text = "L";
                    _layoutLabel.enabled = true;
                    _layoutLabel.gameObject.SetActive(true);
                }
            }

            var rect = _layoutButton.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, Height);
            var center = parent.rect.center;
            rect.anchoredPosition = new Vector2(start - center.x, midY - center.y);
        }

        private static Sprite BagIcon()
        {
            if (_bagIcon != null) return _bagIcon;
            try
            {
                foreach (var tab in Object.FindObjectsOfType<NavigationTab>())
                {
                    if (tab == null || tab.ContentType != Content.Inventory) continue;
                    var image = tab.IconImage;
                    if (image != null && image.sprite != null) { _bagIcon = image.sprite; break; }
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't find the inventory bag icon: " + e.Message);
            }
            return _bagIcon;
        }

        private static Sprite CompactIcon()
        {
            if (_compactIcon != null) return _compactIcon;
            try
            {
                var snap = SupplyReader.Read();
                var pool = new System.Collections.Generic.List<Sprite>();
                if (snap != null && snap.Error == null)
                {
                    foreach (var f in snap.Food) if (f.Icon != null) pool.Add(f.Icon);
                    foreach (var p in snap.PotionStock) if (p.Icon != null) pool.Add(p.Icon);
                }
                if (pool.Count > 0) _compactIcon = pool[UnityEngine.Random.Range(0, pool.Count)];
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Supplies] Couldn't pick a compact button icon: " + e.Message);
            }
            return _compactIcon;
        }
    }
}
