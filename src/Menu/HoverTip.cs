using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Menu
{
    /// <summary>What a tooltip shows: an optional icon, a title, and detail lines.</summary>
    internal sealed class TipInfo
    {
        public Sprite Icon;
        public string Amount;
        public string Title = "";
        public readonly List<string> Lines = new List<string>();

        public static TipInfo Of(Sprite icon, string title, params string[] lines)
        {
            var info = new TipInfo { Icon = icon, Title = title };
            foreach (var line in lines)
                if (!string.IsNullOrEmpty(line)) info.Lines.Add(line);
            return info;
        }

        public string Key() => Title + "|" + Amount + "|" + string.Join("|", Lines);
    }

    internal sealed class HoverTip
    {
        private static readonly Color Outer = new Color32(34, 126, 112, 250);
        private static readonly Color Inner = new Color32(22, 100, 90, 255);

        private RectTransform _canvas, _rect;
        private Image _icon;
        private TextMeshProUGUI _amount, _title, _detail;
        private GameObject _left, _detailBox;
        private bool _dirty;

        public bool Built => _rect != null;

        public void Build(Transform canvasRoot)
        {
            _canvas = canvasRoot.GetComponent<RectTransform>();

            var go = NativeUi.New("Tooltip", canvasRoot);
            _rect = go.GetComponent<RectTransform>();
            _rect.anchorMin = new Vector2(0.5f, 0.5f);
            _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0f, 1f);

            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            NativeUi.Rounded(go, Outer, 10f);
            var layout = NativeUi.Horizontal(go, 10f);
            layout.padding = new RectOffset(10, 12, 10, 10);
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _left = NativeUi.New("Left", go.transform);
            var left = NativeUi.Vertical(_left, 2f);
            left.childAlignment = TextAnchor.UpperCenter;
            left.childForceExpandHeight = false;
            var iconGo = NativeUi.New("Icon", _left.transform);
            NativeUi.Width(iconGo, 54f);
            NativeUi.Height(iconGo, 54f);
            _icon = iconGo.AddComponent<Image>();
            _icon.preserveAspect = true;
            _icon.raycastTarget = false;
            _amount = NativeUi.Text(_left.transform, "", 19f, Color.white, TextAlignmentOptions.Center);
            _amount.fontStyle = FontStyles.Bold;
            _amount.enableWordWrapping = false;

            var right = NativeUi.New("Right", go.transform);
            var rightLayout = NativeUi.Vertical(right, 4f);
            rightLayout.childForceExpandHeight = false;

            var nameBox = NativeUi.New("Name", right.transform);
            NativeUi.Rounded(nameBox, Inner, 8f);
            var nameLayout = NativeUi.Vertical(nameBox, 0f);
            nameLayout.padding = new RectOffset(14, 14, 8, 8);
            _title = NativeUi.Text(nameBox.transform, "", 22f, Color.white, TextAlignmentOptions.MidlineLeft);
            _title.fontStyle = FontStyles.Bold;
            _title.enableWordWrapping = false;

            _detailBox = NativeUi.New("Detail", right.transform);
            NativeUi.Rounded(_detailBox, Inner, 8f);
            var detailLayout = NativeUi.Vertical(_detailBox, 0f);
            detailLayout.padding = new RectOffset(14, 14, 8, 8);
            _detail = NativeUi.Text(_detailBox.transform, "", 19f, new Color(0.9f, 0.97f, 0.95f, 1f), TextAlignmentOptions.TopLeft);
            _detail.enableWordWrapping = false;

            go.SetActive(false);
        }

        public void Fill(TipInfo info)
        {
            _icon.sprite = info.Icon;
            _icon.gameObject.SetActive(info.Icon != null);

            var hasAmount = !string.IsNullOrEmpty(info.Amount);
            _amount.gameObject.SetActive(hasAmount);
            _amount.text = hasAmount ? info.Amount : "";
            _left.SetActive(info.Icon != null || hasAmount);

            _title.text = info.Title ?? "";
            var hasDetail = info.Lines.Count > 0;
            _detailBox.SetActive(hasDetail);
            _detail.text = hasDetail ? string.Join("\n", info.Lines) : "";
            _dirty = true;
        }

        public void Show(Vector2 mouse)
        {
            if (_rect == null) return;

            if (!_rect.gameObject.activeSelf)
            {
                _rect.gameObject.SetActive(true);
                _rect.SetAsLastSibling();
                _dirty = true;
            }
            if (_dirty)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_rect);
                _dirty = false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, mouse, null, out var local)) return;

            var bounds = _canvas.rect;
            var at = local - bounds.center;
            var size = _rect.rect.size;
            var half = bounds.size / 2f;

            var pos = at + new Vector2(18f, -22f);
            if (pos.x + size.x > half.x - 6f) pos.x = at.x - 18f - size.x;
            if (pos.y - size.y < -half.y + 6f) pos.y = at.y + 22f + size.y;
            pos.x = Mathf.Max(pos.x, -half.x + 6f);
            pos.y = Mathf.Min(pos.y, half.y - 6f);
            _rect.anchoredPosition = pos;
        }

        public void Hide()
        {
            if (_rect != null && _rect.gameObject.activeSelf) _rect.gameObject.SetActive(false);
        }
    }
}
