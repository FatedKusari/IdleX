using System;
using Profile;
using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.OfflineLog
{
    /// <summary>A small "Offline History" button right after the "Skills" title on the profile page.</summary>
    internal static class OfflineProfileButton
    {
        public const string ButtonName = "IdleX_OfflineHistoryButton";

        private static UiButton _button;
        private static TextMeshProUGUI _header;
        private static ProfilePanel _panel;
        private static float _nextFit;

        public static void Attach(ProfilePanel panel)
        {
            if (panel == null) return;
            _panel = panel;
            _nextFit = Time.unscaledTime + 0.25f;
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _nextFit) return;
            _nextFit = Time.unscaledTime + 0.25f;

            if (_header == null || _button == null || _button.Button == null)
            {
                var header = FindHeader();
                if (header == null) return;
                Build(header);
            }

            ProfileButtonFit.Place(_button, _header, OfflineTracker.Enabled, "Offline History", "Offline", "Offline History button", LetterOffset(_header));
            if (_button.Go.activeInHierarchy) Unblock(_button, _header);

            IdleX.Loadouts.LoadoutButtons.TickProfileRow(_header, _button);
        }

        private static float LetterOffset(TextMeshProUGUI header)
        {
            var mesh = header.mesh;
            if (mesh == null || mesh.bounds.size.y < 1f) return 0f;
            return mesh.bounds.center.y - header.rectTransform.rect.center.y;
        }

        private static string _lastBlockers;

        internal static void Unblock(UiButton uiButton, TextMeshProUGUI header)
        {
            var scope = header.transform.parent;
            if (scope != null && scope.parent != null) scope = scope.parent;
            if (scope == null) return;

            var button = uiButton.Go.GetComponent<RectTransform>();
            var mine = button.rect;
            var found = "";
            foreach (var graphic in scope.GetComponentsInChildren<Graphic>(false))
            {
                if (graphic == null || !graphic.raycastTarget) continue;
                if (graphic.transform.IsChildOf(button) || button.IsChildOf(graphic.transform)) continue;   // ours, or behind us

                var rt = graphic.rectTransform;
                var a = button.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.xMin, rt.rect.yMin, 0f)));
                var b = button.InverseTransformPoint(rt.TransformPoint(new Vector3(rt.rect.xMax, rt.rect.yMax, 0f)));
                if (b.x <= mine.xMin || a.x >= mine.xMax || b.y <= mine.yMin || a.y >= mine.yMax) continue;

                if (graphic.GetComponentInParent<Selectable>() != null || graphic.GetComponentInParent<EventTrigger>() != null)
                {
                    found += $" '{graphic.name}' (a control, left alone)";
                    continue;
                }
                graphic.raycastTarget = false;
                found += $" '{graphic.name}'";
            }

            if (found.Length > 0 && found != _lastBlockers)
            {
                _lastBlockers = found;
                Plugin.Logger.LogInfo("[OfflineLog] Overlapping the Offline History button:" + found);
            }
        }

        private static void Build(TextMeshProUGUI header)
        {
            var stale = header.transform.Find(ButtonName);
            if (stale != null) Object.DestroyImmediate(stale.gameObject);

            var size = Mathf.Max(14f, header.fontSize);
            var button = NativeUi.Button(header.transform, "Offline History", () => OfflineWindow.Toggle(), size * 1.4f, size * 8f);
            button.Go.name = ButtonName;

            var rect = button.Go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);

            _header = header;
            _button = button;
        }

        private static TextMeshProUGUI FindHeader()
        {
            var user = _panel != null ? _panel._usernameText : null;
            if (user == null || !user.gameObject.activeInHierarchy) return null;
            var userRect = user.rectTransform;
            if (userRect.rect.width < 1f) return null;

            var canvas = user.GetComponentInParent<Canvas>();
            if (canvas == null) return null;

            TextMeshProUGUI best = null;
            var bestX = float.MaxValue;
            foreach (var text in canvas.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (text == null || text == user || string.IsNullOrWhiteSpace(text.text)) continue;
                var content = text.text.Trim();
                var rect = text.rectTransform;
                var p = userRect.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                var above = p.y - userRect.rect.center.y;
                if (above <= 1f || above > 320f || p.x <= userRect.rect.center.x) continue;

                if (string.Equals(content, "Skills", StringComparison.OrdinalIgnoreCase)) return text;

                if (content.Length > 28 || content.IndexOf(':') >= 0 || text.fontSize < user.fontSize * 1.1f) continue;
                if (content.IndexOfAny("0123456789".ToCharArray()) >= 0 || text.name.StartsWith("IdleX_", StringComparison.Ordinal)) continue;
                if (p.x < bestX) { bestX = p.x; best = text; }
            }
            return best;
        }
    }
}
