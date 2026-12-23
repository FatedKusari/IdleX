using System;
using HarmonyLib;
using IdleX.Menu;
using IdleX.Patches;
using Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Inventory
{
    /// <summary>Multi Select counter.</summary>
    internal static class MultiSelectCounter
    {
        private static InventoryMultiItemInteractionView _view;
        private static GameObject _label;
        private static TextMeshProUGUI _text;
        private static GameObject _labelFor;
        private static float _next;
        private static bool _warnedMissing;

        public static bool Enabled => Plugin.MultiSelectCounterEnabled != null && Plugin.MultiSelectCounterEnabled.Value;
        public static int Limit => Mathf.Max(1, Plugin.MultiSelectSendLimit != null ? Plugin.MultiSelectSendLimit.Value : 20);

        public static void Attach(InventoryMultiItemInteractionView view) { _view = view; _next = 0f; }

        public static void Detach(InventoryMultiItemInteractionView view)
        {
            if (_view == view) _view = null;
            if (_label != null) _label.SetActive(false);
        }

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;

            try
            {
                if (_view == null || !_view.gameObject.activeInHierarchy || !Enabled)
                {
                    if (_label != null && _label.activeSelf) _label.SetActive(false);
                    return;
                }

                var button = FindSendButton(_view);
                if (button == null) return;
                if (_label == null || _labelFor != button.gameObject) CreateLabel(button);
                if (_label == null) return;

                var list = _view._selectedInstantiatedItems;
                var count = list != null ? list.Count : 0;
                var limit = Limit;

                var text = $"{count}/{limit}";
                if (_text.text != text) _text.text = text;
                _text.color = count > limit ? new Color32(240, 100, 100, 255)
                            : count >= limit - 2 ? NativeUi.Warn
                            : NativeUi.TextMain;
                _text.fontStyle = count > limit ? FontStyles.Bold : FontStyles.Normal;
                if (!_label.activeSelf) _label.SetActive(true);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[MultiSelect] " + e.Message);
                _next = Time.unscaledTime + 5f;
            }
        }

        private static Button FindSendButton(InventoryMultiItemInteractionView view)
        {
            foreach (var tmp in view.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;
                var t = tmp.text;
                if (t.IndexOf("send", StringComparison.OrdinalIgnoreCase) >= 0 && t.IndexOf("player", StringComparison.OrdinalIgnoreCase) >= 0)
                    return tmp.GetComponentInParent<Button>();
            }

            if (!_warnedMissing)
            {
                _warnedMissing = true;
                var names = new System.Text.StringBuilder();
                foreach (var tmp in view.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (tmp != null && !string.IsNullOrEmpty(tmp.text) && tmp.text.Length < 40) names.Append('\'').Append(tmp.text).Append("' ");
                Plugin.Logger.LogWarning("[MultiSelect] Couldn't find the 'Send to player' button. Texts in the view: " + names);
            }
            return null;
        }

        private static void CreateLabel(Button button)
        {
            if (_label != null) UnityEngine.Object.Destroy(_label);

            var go = NativeUi.New("IdleX_SendCounter", button.transform);
            NativeUi.GetOrAdd<LayoutElement>(go).ignoreLayout = true;
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-10f, 0f);
            rect.sizeDelta = new Vector2(74f, 30f);
            NativeUi.Rounded(go, new Color(0.03f, 0.1f, 0.14f, 0.85f), 6f);

            _text = NativeUi.Text(go.transform, "", 17f, NativeUi.TextMain, TextAlignmentOptions.Center);
            _text.enableWordWrapping = false;
            NativeUi.Stretch(_text.rectTransform);

            go.transform.SetAsLastSibling();
            _label = go;
            _labelFor = button.gameObject;
        }
    }

    [HarmonyPatch(typeof(InventoryMultiItemInteractionView), nameof(InventoryMultiItemInteractionView.OnEnable))]
    internal static class MultiSelectEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(InventoryMultiItemInteractionView __instance)
        {
            try { MultiSelectCounter.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(MultiSelectEnablePatch), e); }
        }
    }

    [HarmonyPatch(typeof(InventoryMultiItemInteractionView), nameof(InventoryMultiItemInteractionView.OnDisable))]
    internal static class MultiSelectDisablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(InventoryMultiItemInteractionView __instance)
        {
            try { MultiSelectCounter.Detach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(MultiSelectDisablePatch), e); }
        }
    }
}
