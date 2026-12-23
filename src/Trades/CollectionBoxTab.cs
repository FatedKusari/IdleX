using System;
using System.Collections.Generic;
using IdleX.Menu;
using Popups;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Trades
{
    /// <summary>
    /// Trade history tab.</summary>
    internal static class CollectionBoxTab
    {
        private const string TabName = "IdleX_TradeTab";

        private static readonly Color TabSelected = new Color32(196, 136, 51, 255);
        private static readonly Color TabIdle = new Color32(11, 36, 48, 255);

        private static ItemWithdrawalPopup _popup;
        private static GameObject _title, _tab;
        private static Graphic _titleBg, _tabBg;
        private static Color _color;
        private static TradesPanel _panel;
        private static readonly List<CanvasGroup> Native = new List<CanvasGroup>();
        private static bool _selected, _failed;

        private const string PanelName = "IdleX_TradeHistory";

        private static ItemWithdrawalPopup _pending;
        private static int _wait;

        public static void OnOpened(ItemWithdrawalPopup popup)
        {
            if (popup == null) return;
            _selected = false;
            _pending = popup;
            _wait = 0;
        }

        public static void Tick()
        {
            if (_failed) return;
            try
            {
                if (_pending != null) TryAttach();
                if (_popup == null || _tab == null || !_popup.gameObject.activeInHierarchy) return;
                if (_tab.activeSelf != TradeTracker.Enabled)
                {
                    _tab.SetActive(TradeTracker.Enabled);
                    if (!TradeTracker.Enabled) Select(false);
                }
                if (_selected && _panel != null)
                {
                    Fit();
                    _panel.Tick();
                }
            }
            catch (Exception e) { Fail(e); }
        }

        private static void TryAttach()
        {
            if (!_pending.gameObject.activeInHierarchy || ++_wait < 10) return;
            var section = _pending.PlayerSection;
            if (section == null || (section._itemLimitsText.rectTransform.rect.width < 100f && _wait < 120)) return;

            var popup = _pending;
            _pending = null;
            if (_popup != popup || _tab == null) Build(popup);
            _tab.SetActive(TradeTracker.Enabled);
            Select(false);
        }

        private static void Build(ItemWithdrawalPopup popup)
        {
            var section = popup.PlayerSection;

            var old = popup.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < old.Length; i++)
                if (old[i] != null && (old[i].name == TabName || old[i].name == PanelName)) Object.DestroyImmediate(old[i].gameObject);
            Canvas.ForceUpdateCanvases();

            TextMeshProUGUI title = null;
            var top = float.MinValue;
            var texts = popup.GetComponentsInChildren<TextMeshProUGUI>(false);
            for (var i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == section._itemLimitsText || t == section._noItemsToClaimText || t == section._claimAllItemsText) continue;
                if (t.transform.IsChildOf(section._itemEntryParent) || string.IsNullOrWhiteSpace(t.text) || t.text.Trim().Length < 4) continue;
                var y = t.rectTransform.TransformPoint(t.rectTransform.rect.center).y;
                if (y > top) { top = y; title = t; }
            }
            if (title == null) throw new InvalidOperationException("Collection box title not found.");

            var limit = section._itemLimitsText.rectTransform.rect.width * 0.75f;
            _title = null;
            for (var t = title.transform; t != null && t != popup.transform; t = t.parent)
            {
                var graphic = t.GetComponent<Image>();
                if (graphic != null && t.GetComponent<RectTransform>().rect.width < limit) { _title = t.gameObject; _titleBg = graphic; break; }
            }
            if (_title == null) throw new InvalidOperationException("Collection box title background not found.");
            _color = _titleBg.color;

            _tab = Object.Instantiate(_title, _title.transform, false);
            _tab.name = TabName;
            var label = _tab.GetComponentInChildren<TextMeshProUGUI>(true);
            var localization = label.GetComponent<LocalizationText>();
            if (localization != null) Object.DestroyImmediate(localization);
            label.text = "Trade history";
            _tabBg = _tab.GetComponent<Image>();

            NativeUi.GetOrAdd<LayoutElement>(_tab).ignoreLayout = true;
            var source = _title.GetComponent<RectTransform>();
            var rect = _tab.GetComponent<RectTransform>();
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = source.rect.size;
            rect.anchoredPosition = new Vector2(6f, 0f);

            Clickable(_title, _titleBg, false);
            Clickable(_tab, _tabBg, true);
            BuildPanel(section);
            _popup = popup;
        }

        private static void Clickable(GameObject go, Graphic graphic, bool history)
        {
            graphic.raycastTarget = true;
            var button = NativeUi.GetOrAdd<Button>(go);
            button.transition = Selectable.Transition.None;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener((UnityAction)(() => Select(history)));
        }

        private static void BuildPanel(ItemWithdrawalPlayerSection section)
        {
            _panel?.Destroy();
            Native.Clear();

            var scroll = section._itemEntryParent.GetComponentInParent<ScrollRect>();
            foreach (var part in new[]
            {
                section._itemLimitsText.gameObject,
                scroll != null ? scroll.gameObject : section._itemEntryParent.gameObject,
                section._claimAllItemsButton.gameObject,
                section._noItemsToClaimText.gameObject
            })
                Native.Add(NativeUi.GetOrAdd<CanvasGroup>(part));

            _scale = Mathf.Clamp(section._itemLimitsText.fontSize / 20f, 0.8f, 2f);
            _host = section.GetComponent<RectTransform>();
            var go = NativeUi.New(PanelName, _host);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            _area = go.GetComponent<RectTransform>();
            _area.pivot = Vector2.zero;
            _area.localScale = new Vector3(_scale, _scale, 1f);
            _panel = new TradesPanel(go);
            Fit();

            var title = _title.GetComponent<RectTransform>().rect;
            Plugin.Logger.LogInfo($"[Trades] Collection box tab v3: title '{_title.name}' {title.width:0}x{title.height:0}, " +
                                  $"history area {_area.sizeDelta.x * _scale:0}x{_area.sizeDelta.y * _scale:0}.");
        }

        private static RectTransform _host, _area;
        private static float _scale = 1f;

        private static void Fit()
        {
            if (_area == null || _host == null) return;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var group in Native)
            {
                if (group == null || !group.gameObject.activeInHierarchy) continue;
                var rt = group.GetComponent<RectTransform>();
                var r = rt.rect;
                foreach (var corner in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax) })
                {
                    Vector2 p = _host.InverseTransformPoint(rt.TransformPoint(corner));
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            }
            if (max.x - min.x < 100f || max.y - min.y < 100f) return;

            var size = (max - min) / _scale;
            if ((_area.sizeDelta - size).sqrMagnitude < 0.5f && ((Vector2)_area.localPosition - min).sqrMagnitude < 0.5f) return;
            _area.sizeDelta = size;
            _area.localPosition = new Vector3(min.x, min.y, 0f);
        }

        private static void Select(bool history)
        {
            if (_tab == null || _panel == null) return;
            _selected = history;
            var dim = new Color(_color.r * 0.55f, _color.g * 0.55f, _color.b * 0.55f, _color.a);
            _titleBg.color = history ? dim : _color;
            _tabBg.color = history ? TabSelected : TabIdle;

            foreach (var group in Native)
            {
                if (group == null) continue;
                group.alpha = history ? 0f : 1f;
                group.blocksRaycasts = !history;
            }
            _panel.SetVisible(history);
        }

        private static void Fail(Exception e)
        {
            _failed = true;
            _selected = false;
            foreach (var group in Native)
                if (group != null) { group.alpha = 1f; group.blocksRaycasts = true; }
            if (_tab != null) Object.Destroy(_tab);
            _panel?.Destroy();
            Plugin.Logger.LogWarning("[Trades] The Collection box tab failed: " + e);
        }
    }
}
