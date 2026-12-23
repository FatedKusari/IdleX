using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    internal static class ProfileButtonFit
    {
        private const float EdgeMargin = 8f;
        private const float LabelPadding = 16f;
        private const float ButtonGap = 6f;
        private const string OwnPrefix = "IdleX_";

        private static readonly Dictionary<string, string> LastSummary = new Dictionary<string, string>();

        public static float LetterOffset(TextMeshProUGUI text)
        {
            var mesh = text != null ? text.mesh : null;
            if (mesh == null || mesh.bounds.size.y < 1f) return 0f;
            return mesh.bounds.center.y - text.rectTransform.rect.center.y;
        }

        public static void Place(UiButton button, TextMeshProUGUI text, bool wanted, string fullLabel, string shortLabel, string tag, float y = 0f, UiButton after = null)
        {
            if (button == null || button.Button == null || text == null) return;
            if (!wanted) { button.SetActive(false); return; }
            if (!text.gameObject.activeInHierarchy) return;

            try { Fit(button, text, fullLabel, shortLabel, tag, y, after); }
            catch (Exception e) { Plugin.Logger.LogWarning("[ProfileButtons] " + tag + ": couldn't place the button: " + e.Message); }
        }

        private static void Fit(UiButton button, TextMeshProUGUI text, string fullLabel, string shortLabel, string tag, float y, UiButton after)
        {
            var rect = button.Go.GetComponent<RectTransform>();

            var room0 = Measure(text, tag);
            var size = room0.Size;
            var height = room0.Height;
            var left = room0.Left;
            if (after != null && after.Button != null && after.Go.activeSelf)
            {
                var other = after.Go.GetComponent<RectTransform>();
                left = Mathf.Max(left, other.anchoredPosition.x + other.sizeDelta.x + ButtonGap);
            }
            var limit = room0.Limit;
            var blocked = room0.Blocked;

            var label = button.Label;
            label.fontSize = size * 0.75f;
            var fullWidth = Mathf.Min(label.GetPreferredValues(fullLabel).x + LabelPadding, size * 9f);
            var shortWidth = label.GetPreferredValues(shortLabel).x + LabelPadding;
            var room = limit - left;

            string shown;
            float width;
            bool visible;
            if (room >= fullWidth) { shown = fullLabel; width = fullWidth; visible = true; }
            else if (room >= shortWidth) { shown = shortLabel; width = Mathf.Min(shortWidth, room); visible = true; }
            else { shown = shortLabel; width = shortWidth; visible = false; }

            if (label.text != shown) label.text = shown;
            if (Mathf.Abs(rect.sizeDelta.x - width) > 0.3f || Mathf.Abs(rect.sizeDelta.y - height) > 0.3f) rect.sizeDelta = new Vector2(width, height);
            var wantedPos = new Vector2(left, y);
            if (Mathf.Abs(rect.anchoredPosition.x - wantedPos.x) > 0.3f || Mathf.Abs(rect.anchoredPosition.y - y) > 0.3f) rect.anchoredPosition = wantedPos;
            button.SetActive(visible);

            var summary = (visible ? (shown == fullLabel ? "label" : "short label") : "hidden") + $" {width:0}px, room {room:0}px (needs {fullWidth:0} / {shortWidth:0})" + (blocked ? ", stopped by another control" : "");
            if (!LastSummary.TryGetValue(tag, out var before) || before != summary)
            {
                LastSummary[tag] = summary;
                Plugin.Logger.LogInfo($"[ProfileButtons] {tag}: {summary}.");
            }
        }

        internal struct RoomInfo
        {
            public float Left, Limit, Height, Size;
            public bool Blocked;
        }

        internal static RoomInfo Measure(TextMeshProUGUI text, string tag, Transform ignore = null)
        {
            var textRect = text.rectTransform;
            var container = text.transform.parent != null ? text.transform.parent.GetComponent<RectTransform>() : null;

            var size = Mathf.Max(14f, text.fontSize);
            var height = size * 1.4f;

            var box = textRect.rect;
            var margin = text.margin;
            var avail = Mathf.Max(1f, box.width - margin.x - margin.z);
            var content = string.IsNullOrEmpty(text.text) ? 0f : text.GetPreferredValues(text.text).x;
            var textWidth = Mathf.Min(content, avail);

            float start;
            switch (text.horizontalAlignment)
            {
                case HorizontalAlignmentOptions.Right: start = margin.x + avail - textWidth; break;
                case HorizontalAlignmentOptions.Center: start = margin.x + (avail - textWidth) * 0.5f; break;
                default: start = margin.x; break;
            }
            var left = start + textWidth + size * 0.8f;

            var limit = box.width;
            var containerWidth = box.width;
            if (container != null)
            {
                containerWidth = Mathf.Max(1f, container.rect.width);
                var right = textRect.InverseTransformPoint(container.TransformPoint(new Vector3(container.rect.xMax, 0f, 0f))).x - box.xMin;
                limit = box.width >= containerWidth * 0.5f ? Mathf.Min(right, box.width) : right;
            }
            limit -= EdgeMargin;

            var blocked = false;
            try
            {
                var best = NearestObstacle(textRect, container, text.transform, left, height * 0.5f, limit, containerWidth, ignore);
                if (best < limit) { limit = best; blocked = true; }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("[ProfileButtons] " + tag + ": obstacle search failed (ignored): " + e.Message); }

            return new RoomInfo { Left = left, Limit = limit, Height = height, Size = size, Blocked = blocked };
        }

        private static float NearestObstacle(RectTransform space, RectTransform container, Transform ownText, float left, float halfHeight, float limit, float containerWidth, Transform ignore)
        {
            var best = limit;
            var originX = space.rect.xMin;
            var midY = space.rect.center.y;

            void Consider(RectTransform other)
            {
                var min = space.InverseTransformPoint(other.TransformPoint(new Vector3(other.rect.xMin, other.rect.yMin, 0f)));
                var max = space.InverseTransformPoint(other.TransformPoint(new Vector3(other.rect.xMax, other.rect.yMax, 0f)));
                if (max.y < midY - halfHeight || min.y > midY + halfHeight) return;
                var x = min.x - originX;
                if (x < left || x >= best) return;
                if (max.x - min.x > containerWidth * 0.6f) return;
                best = x - EdgeMargin;
            }

            void Scan(Transform parent)
            {
                if (parent == null) return;
                for (var i = 0; i < parent.childCount; i++)
                {
                    var child = parent.GetChild(i);
                    if (child == null || child == ownText || child == container) continue;
                    if (child.name.StartsWith(OwnPrefix, StringComparison.Ordinal)) continue;
                    if (!child.gameObject.activeInHierarchy) continue;
                    if (ignore != null && (ignore.IsChildOf(child) || child.IsChildOf(ignore))) continue;   // or whatever holds it
                    var rect = child.GetComponent<RectTransform>();
                    if (rect != null) Consider(rect);
                }
            }

            Scan(container);
            if (container != null) Scan(container.parent);
            return best;
        }
    }
}
