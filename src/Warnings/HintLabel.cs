using System;
using System.Text;
using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Warnings
{
    internal sealed class HintLabel
    {
        private const float RowHeight = 58f;      // two lines, in a list
        private const float FloatHeight = 22f;    // one line, free-floating
        private const float FloatFont = 15f;
        private const float FloatOffset = -3f;

        private static bool _warned;

        private GameObject _go;
        private TextMeshProUGUI _text;
        private RectTransform _list;
        private VerticalLayoutGroup _group;
        private float _width = -1f;

        public void Hide()
        {
            if (_go == null || !_go.activeSelf) return;
            _go.SetActive(false);
            Relayout();
        }

        public void ShowInList(Transform anchor, bool after, string message)
        {
            if (_go == null && !CreateInList(anchor, after)) return;

            var changed = FitWidth();
            if (!_go.activeSelf) { _go.SetActive(true); changed = true; }
            if (_text.text != message) { _text.text = message; changed = true; }
            if (changed) Relayout();
        }

        private bool CreateInList(Transform anchor, bool after)
        {
            var row = anchor;
            while (row != null && row.parent != null && row.parent.GetComponent<VerticalLayoutGroup>() == null)
                row = row.parent;

            if (row == null || row.parent == null || row.parent.GetComponent<VerticalLayoutGroup>() == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Logger.LogWarning("[Warnings] No vertical list found to put the warning line in. Path: " + PathOf(anchor));
                }
                return false;
            }

            _list = row.parent.GetComponent<RectTransform>();
            _group = row.parent.GetComponent<VerticalLayoutGroup>();

            _go = NativeUi.New("IdleX_StackHint", row.parent);
            var element = NativeUi.GetOrAdd<LayoutElement>(_go);
            element.minHeight = RowHeight;
            element.preferredHeight = RowHeight;
            element.flexibleHeight = 0f;
            element.flexibleWidth = 1f;

            _text = NativeUi.Text(_go.transform, "", 18f, NativeUi.Warn, TextAlignmentOptions.MidlineLeft);
            _text.enableWordWrapping = true;
            _text.margin = new Vector4(10f, 0f, 10f, 0f);
            NativeUi.Stretch(_text.rectTransform);

            _go.transform.SetSiblingIndex(after ? row.GetSiblingIndex() + 1 : row.GetSiblingIndex());
            _go.SetActive(false);
            _width = -1f;
            return true;
        }

        private bool FitWidth()
        {
            if (_list == null || _group == null) return false;

            var width = Mathf.Max(0f, _list.rect.width - _group.padding.horizontal);
            if (Mathf.Abs(width - _width) < 0.5f) return false;
            _width = width;

            _go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, RowHeight);
            NativeUi.GetOrAdd<LayoutElement>(_go).preferredWidth = width;
            return true;
        }

        private void Relayout()
        {
            if (_list != null) LayoutRebuilder.MarkLayoutForRebuild(_list);
        }

        public void ShowAbove(RectTransform target, Transform root, string message, float lift = 0f)
        {
            if (target == null || root == null) return;
            if (_go == null) CreateFloating(root);

            var rect = _go.GetComponent<RectTransform>();
            var parent = root.GetComponent<RectTransform>();
            rect.pivot = new Vector2(0f, 0f);
            _text.enableAutoSizing = false;
            _text.fontSize = FloatFont;
            if (parent != null)
            {
                var topLeft = parent.InverseTransformPoint(target.TransformPoint(new Vector3(target.rect.xMin, target.rect.yMax, 0f)));
                var centre = parent.rect.center;
                rect.sizeDelta = new Vector2(Mathf.Max(target.rect.width, 320f), FloatHeight);
                rect.anchoredPosition = new Vector2(topLeft.x - centre.x, topLeft.y - centre.y + FloatOffset + lift);
            }

            if (_text.text != message) _text.text = message;
            if (!_go.activeSelf) _go.SetActive(true);
            _go.transform.SetAsLastSibling();
        }

        public bool ShowBeside(TextMeshProUGUI heading, RectTransform box, Transform root, string message)
        {
            if (heading == null || box == null || root == null) return false;
            var parent = root.GetComponent<RectTransform>();
            if (parent == null) return false;
            if (_go == null) CreateFloating(root);

            var bounds = heading.textBounds;
            var end = parent.InverseTransformPoint(heading.transform.TransformPoint(new Vector3(bounds.max.x, bounds.center.y, 0f)));
            var boxRight = parent.InverseTransformPoint(box.TransformPoint(new Vector3(box.rect.xMax, 0f, 0f))).x;
            var left = end.x + 10f;
            var width = boxRight - left;
            if (width < 120f) return false;

            var rect = _go.GetComponent<RectTransform>();
            var centre = parent.rect.center;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, FloatHeight);
            rect.anchoredPosition = new Vector2(left - centre.x, end.y - centre.y);

            _text.enableAutoSizing = true;
            _text.fontSizeMax = FloatFont;
            _text.fontSizeMin = 9f;
            if (_text.text != message) _text.text = message;
            if (!_go.activeSelf) _go.SetActive(true);
            _go.transform.SetAsLastSibling();
            return true;
        }

        private void CreateFloating(Transform root)
        {
            _go = NativeUi.New("IdleX_StackHint", root);
            var rect = _go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(320f, FloatHeight);
            NativeUi.GetOrAdd<LayoutElement>(_go).ignoreLayout = true;

            _text = NativeUi.Text(_go.transform, "", FloatFont, NativeUi.Warn, TextAlignmentOptions.MidlineLeft);
            _text.enableWordWrapping = false;
            _text.overflowMode = TextOverflowModes.Overflow;
            NativeUi.Stretch(_text.rectTransform);
            _go.SetActive(false);
        }

        private static string PathOf(Transform from)
        {
            var path = new StringBuilder();
            var node = from;
            for (var i = 0; node != null && i < 8; i++, node = node.parent)
            {
                if (i > 0) path.Append("  <  ");
                path.Append(node.name);
                if (node.GetComponent<VerticalLayoutGroup>() != null) path.Append(" [V]");
                else if (node.GetComponent<HorizontalLayoutGroup>() != null) path.Append(" [H]");
                else if (node.GetComponent<GridLayoutGroup>() != null) path.Append(" [G]");
            }
            return path.ToString();
        }
    }
}
