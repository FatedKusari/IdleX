using System;
using Guilds;
using IdleX.Menu;
using IdleX.OfflineLog;
using Popups;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Loadouts
{

    internal static class LoadoutButtons
    {
        private const string ButtonName = "IdleX_LoadoutsButton";
        private const string Full = "LoadoutsX";
        private const string Short = "LX";

        private static UiButton _row, _combat, _skill, _profile;
        private static TextMeshProUGUI _rowHeader;
        private static float _next;

        private static void Open()
        {
            try { LoadoutWindow.TogglePanel(); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Loadouts] Couldn't open the panel from a button: " + e.Message); }
        }


        public static void TickProfileRow(TextMeshProUGUI header, UiButton offline)
        {
            if (header == null) return;
            if (!LoadoutsFeature.Enabled && (_row == null || _row.Button == null)) return;

            if (_row == null || _row.Button == null || _rowHeader != header)
            {
                _row = BuildOnText(header);
                _rowHeader = header;
            }

            ProfileButtonFit.Place(_row, header, LoadoutsFeature.Enabled, Full, Short, "Loadouts button (profile)", ProfileButtonFit.LetterOffset(header), offline);
            if (_row.Go.activeInHierarchy) OfflineProfileButton.Unblock(_row, header);
        }


        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;

            try { TickCombat(); } catch (Exception e) { Plugin.Logger.LogWarning("[Loadouts] Combat loadouts button: " + e.Message); }
            try { TickSkill(); } catch (Exception e) { Plugin.Logger.LogWarning("[Loadouts] Skill loadouts button: " + e.Message); }
            try { TickProfile(); } catch (Exception e) { Plugin.Logger.LogWarning("[Loadouts] Profile button: " + e.Message); }
        }

        private static bool IsOpen(HardPopup popup)
        {
            var manager = PopupManager.Instance;
            return manager != null && manager.PopupIsActive(popup);
        }

        private static void TickCombat()
        {
            if (!IsOpen(HardPopup.CombatLoadoutsPopup)) return;
            var popup = Object.FindObjectOfType<CombatLoadoutsPopup>();
            TitleButton(ref _combat, popup != null ? popup._titleText : null, "Loadouts button (combat loadouts)");
        }

        private static void TickSkill()
        {
            if (!IsOpen(HardPopup.LoadoutsPopup)) return;
            var popup = Object.FindObjectOfType<LoadoutsPopup>();
            TitleButton(ref _skill, popup != null ? FindTitle(popup) : null, "Loadouts button (skill loadouts)");
        }

        private static void TitleButton(ref UiButton button, TextMeshProUGUI title, string tag)
        {
            if (title == null || !title.gameObject.activeInHierarchy) return;
            if (!LoadoutsFeature.Enabled && (button == null || button.Button == null)) return;

            if (button == null || button.Button == null || button.Go.transform.parent != title.transform)
                button = BuildOnText(title);

            ProfileButtonFit.Place(button, title, LoadoutsFeature.Enabled, Full, Short, tag, ProfileButtonFit.LetterOffset(title));
            if (button.Go.activeInHierarchy) OfflineProfileButton.Unblock(button, title);
        }

        private static UiButton BuildOnText(TextMeshProUGUI text)
        {
            var stale = text.transform.Find(ButtonName);
            if (stale != null) Object.DestroyImmediate(stale.gameObject);

            var size = Mathf.Max(14f, text.fontSize);
            var button = NativeUi.Button(text.transform, Full, Open, size * 1.4f, size * 8f);
            button.Go.name = ButtonName;

            var rect = button.Go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            return button;
        }

        private static TextMeshProUGUI FindTitle(Component popup)
        {
            TextMeshProUGUI best = null;
            foreach (var text in popup.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (text == null || text.name.StartsWith("IdleX_", StringComparison.Ordinal)) continue;
                if (text.GetComponentInParent<Selectable>() != null || string.IsNullOrWhiteSpace(text.text)) continue;
                if (string.Equals(text.text.Trim(), "Loadouts", StringComparison.OrdinalIgnoreCase)) return text;

                if (best == null || text.fontSize > best.fontSize + 0.1f
                    || Mathf.Abs(text.fontSize - best.fontSize) <= 0.1f && text.transform.position.y > best.transform.position.y)
                    best = text;
            }
            return best;
        }

        private static void TickProfile()
        {
            if (!IsOpen(HardPopup.PlayerProfilePopup)) return;
            var popup = Object.FindObjectOfType<PlayerProfilePopup>();
            var buttons = popup != null ? popup._interactionButtons : null;
            if (buttons == null) return;

            RectTransform last = null;
            foreach (var entry in buttons)
            {
                if (entry == null || !entry.gameObject.activeInHierarchy) continue;
                var rect = entry.GetComponent<RectTransform>();
                if (rect == null) continue;
                if (last == null) { last = rect; continue; }
                var dy = rect.position.y - last.position.y;
                if (dy < -1f || Mathf.Abs(dy) <= 1f && rect.position.x > last.position.x) last = rect;
            }
            if (last == null) return;

            var parent = last.parent;
            if (!LoadoutsFeature.Enabled && (_profile == null || _profile.Button == null)) return;

            if (_profile == null || _profile.Button == null || _profile.Go.transform.parent != parent)
            {
                var stale = parent.Find(ButtonName);
                if (stale != null) Object.DestroyImmediate(stale.gameObject);

                var sibling = last.GetComponentInChildren<TextMeshProUGUI>(true);
                var width = Mathf.Max(60f, last.rect.width);
                var height = Mathf.Max(24f, last.rect.height);
                _profile = NativeUi.Button(parent, Full, Open, height, width);
                _profile.Go.name = ButtonName;
                if (sibling != null)
                {
                    _profile.Label.fontSize = sibling.fontSize;
                    _profile.Label.enableAutoSizing = false;
                }
                _profile.Go.transform.SetAsLastSibling();

                if (parent.GetComponent<LayoutGroup>() == null)
                {
                    var rect = _profile.Go.GetComponent<RectTransform>();
                    rect.anchorMin = last.anchorMin;
                    rect.anchorMax = last.anchorMax;
                    rect.pivot = last.pivot;
                    rect.sizeDelta = last.sizeDelta;
                    rect.anchoredPosition = last.anchoredPosition + new Vector2(last.rect.width + 10f, 0f);
                }
            }

            _profile.SetActive(LoadoutsFeature.Enabled);
        }
    }
}
