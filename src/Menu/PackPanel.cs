using System.Collections.Generic;
using System.Diagnostics;
using IdleX.Packs;
using IdleX.Patches;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    internal static class PackPanel
    {
        private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.25f);
        private static readonly Color ButtonColor = new Color(0.12f, 0.56f, 0.47f, 1f);
        private static readonly Color SelectedColor = new Color(0.18f, 0.83f, 0.67f, 1f);

        private sealed class Row
        {
            public Image Image;
            public TextMeshProUGUI Label;
            public ResourcePack Pack;
            public string Text;
        }

        private static readonly List<Row> Rows = new List<Row>();
        private static RectTransform _content;
        private static TextMeshProUGUI _status;
        private static TMP_FontAsset _font;

        public static bool IsBuilt => _content != null;

        public static void Build(GameObject root, TMP_FontAsset font)
        {
            _font = font;
            Rows.Clear();

            var bg = root.AddComponent<Image>();
            bg.color = PanelColor;

            var title = NewText(root.transform, "Resource Packs", 30f, TextAlignmentOptions.TopLeft);
            title.characterSpacing = 6f;
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                new Vector2(0, -14), new Vector2(-40, 40));

            var help = NewText(root.transform,
                "Choose a pack below. Add packs (folders or .zip files) to:\n" + PackManager.PacksFolder,
                17f, TextAlignmentOptions.TopLeft);
            Place(help.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
                new Vector2(0, -54), new Vector2(-40, 52));

            var scrollGo = NewUI("Scroll", root.transform);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0, 0);
            scrollRt.anchorMax = new Vector2(1, 1);
            scrollRt.offsetMin = new Vector2(20, 76);
            scrollRt.offsetMax = new Vector2(-20, -112);
            var scroll = scrollGo.AddComponent<ScrollRect>();

            var viewportGo = NewUI("Viewport", scrollGo.transform);
            var viewportRt = viewportGo.GetComponent<RectTransform>();
            Stretch(viewportRt, 0, 0, 0, 0);
            viewportGo.AddComponent<RectMask2D>();
            var viewportImage = viewportGo.AddComponent<Image>();
            viewportImage.color = new Color(0, 0, 0, 0);

            var contentGo = NewUI("Content", viewportGo.transform);
            _content = contentGo.GetComponent<RectTransform>();
            _content.anchorMin = new Vector2(0, 1);
            _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            var layout = contentGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRt;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;

            var reload = NewButton(root.transform, "Reload pack list");
            Place(reload.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(20, 18), new Vector2(230, 44));
            reload.onClick.AddListener((UnityAction)(() =>
            {
                PackManager.Rescan();
                GameBackgroundManagerPatch.Apply(true);
                RebuildRows();
                SetStatus($"Found {PackManager.Packs.Count} pack(s).");
            }));

            var open = NewButton(root.transform, "Open packs folder");
            Place(open.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(260, 18), new Vector2(230, 44));
            open.onClick.AddListener((UnityAction)(() =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo { FileName = PackManager.PacksFolder, UseShellExecute = true });
                }
                catch (System.Exception e)
                {
                    SetStatus("Couldn't open folder: " + e.Message);
                }
            }));

            _status = NewText(root.transform, "", 17f, TextAlignmentOptions.MidlineLeft);
            Place(_status.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0),
                new Vector2(510, 18), new Vector2(-530, 44));

            RebuildRows();
        }

        public static void RebuildRows()
        {
            if (_content == null) return;

            for (var i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i);
                child.SetParent(null);
                Object.Destroy(child.gameObject);
            }
            Rows.Clear();

            AddRow("None (game default)", null);
            foreach (var pack in PackManager.Packs)
                AddRow(pack.Meta.Name + "   -   " + pack.Meta.Author, pack);

            RefreshHighlights();
        }

        private static void AddRow(string text, ResourcePack pack)
        {
            var go = NewUI("Row", _content);
            var image = go.AddComponent<Image>();
            image.color = ButtonColor;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var element = go.AddComponent<LayoutElement>();
            element.minHeight = 44f;
            element.preferredHeight = 44f;

            var label = NewText(go.transform, text, 22f, TextAlignmentOptions.MidlineLeft);
            Stretch(label.rectTransform, 16, 0, 16, 0);

            Rows.Add(new Row { Image = image, Label = label, Pack = pack, Text = text });

            button.onClick.AddListener((UnityAction)(() =>
            {
                PackManager.Select(pack);
                RefreshHighlights();
                SetStatus(pack == null
                    ? "Resource pack turned off."
                    : $"Using '{pack.Meta.Name}'. Open screens update when reopened.");
            }));
        }

        private static void RefreshHighlights()
        {
            var current = PackManager.Current;
            foreach (var row in Rows)
            {
                var selected = ReferenceEquals(row.Pack, current);
                row.Image.color = selected ? SelectedColor : ButtonColor;
                row.Label.text = (selected ? "[x]  " : "[  ]  ") + row.Text;
            }
        }

        private static void SetStatus(string text)
        {
            if (_status != null) _status.text = text;
        }


        private static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI NewText(Transform parent, string text, float size, TextAlignmentOptions align)
        {
            var go = NewUI("Text", parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = Color.white;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button NewButton(Transform parent, string label)
        {
            var go = NewUI("Button", parent);
            var image = go.AddComponent<Image>();
            image.color = ButtonColor;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var text = NewText(go.transform, label, 20f, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 8, 0, 8, 0);
            return button;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;
        }
    }
}
