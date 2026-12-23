using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    internal static class NativeUi
    {
        public static readonly Color PanelBg = new Color32(18, 55, 74, 248);
        public static readonly Color RowBg = new Color32(11, 39, 47, 240);
        public static readonly Color ButtonBg = new Color(0.133f, 0.569f, 0.482f, 1f);
        public static readonly Color Accent = new Color32(51, 217, 178, 255);
        public static readonly Color TextMain = new Color32(235, 243, 245, 255);
        public static readonly Color Muted = new Color32(158, 191, 199, 255);
        public static readonly Color TrackBg = new Color(0.02f, 0.09f, 0.12f, 0.85f);
        public static readonly Color Amber = new Color32(150, 100, 30, 255);
        public static readonly Color Grey = new Color32(70, 92, 104, 255);
        public static readonly Color Warn = new Color32(240, 170, 90, 255);

        private static TMP_FontAsset _font;

        public static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            try
            {
                var any = Object.FindObjectOfType<TextMeshProUGUI>();
                if (any != null) _font = any.font;
                if (_font == null) _font = TMP_Settings.defaultFontAsset;
            }
            catch (Exception) { }
            return _font;
        }

        public static int LastClickFrame = -1;

        public static GameObject New(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go;
        }

        public static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        public static ProceduralImage Rounded(GameObject go, Color color, float radius)
        {
            var image = go.AddComponent<ProceduralImage>();
            image.color = color;
            image.raycastTarget = false;
            go.AddComponent<UniformModifier>().radius = radius;
            return image;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = New("Text", parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            var font = Font();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void Height(GameObject go, float height)
        {
            var element = GetOrAdd<LayoutElement>(go);
            element.minHeight = height;
            element.preferredHeight = height;
        }

        public static void Width(GameObject go, float width)
        {
            var element = GetOrAdd<LayoutElement>(go);
            element.minWidth = width;
            element.preferredWidth = width;
            element.flexibleWidth = 0f;
        }

        public static VerticalLayoutGroup Vertical(GameObject go, float spacing = 6f, int padding = 0)
        {
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static HorizontalLayoutGroup Horizontal(GameObject go, float spacing = 8f)
        {
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static TextMeshProUGUI Heading(Transform parent, string text)
        {
            var label = Text(parent, text, 22f, TextMain, TextAlignmentOptions.MidlineLeft);
            label.fontStyle = FontStyles.Bold;
            label.enableWordWrapping = false;
            Height(label.gameObject, 34f);
            return label;
        }

        public static TextMeshProUGUI Body(Transform parent, string text, Color? color = null)
        {
            return Text(parent, text, 17f, color ?? Muted, TextAlignmentOptions.TopLeft);
        }

        public static Transform Row(Transform parent, float height, float spacing = 8f)
        {
            var row = New("Row", parent);
            Horizontal(row, spacing);
            Height(row, height);
            return row.transform;
        }

        public static void Clear(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
        }

        public static void Backdrop(Transform canvasRoot, Action onClose)
        {
            var go = New("Backdrop", canvasRoot);
            go.transform.SetAsFirstSibling();
            Stretch(go.GetComponent<RectTransform>());
            var image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.4f);
            image.raycastTarget = true;
            var button = go.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener((UnityAction)(() => onClose()));
        }

        public static UiButton Button(Transform parent, string label, Action onClick, float height = 38f, float width = 0f)
        {
            var go = New("Button", parent);
            var image = Rounded(go, ButtonBg, 6f);
            image.raycastTarget = true;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.05f;
            button.colors = colors;

            var element = go.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            if (width > 0f) { element.minWidth = element.preferredWidth = width; element.flexibleWidth = 0f; }
            else element.flexibleWidth = 1f;

            var text = Text(go.transform, label, 18f, Color.white, TextAlignmentOptions.Center);
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(6f, 0f);
            text.rectTransform.offsetMax = new Vector2(-6f, 0f);

            button.onClick.AddListener((UnityAction)(() =>
            {
                LastClickFrame = Time.frameCount;
                try { onClick(); }
                catch (Exception e) { Plugin.Logger.LogWarning("[Layout] button failed: " + e); }
            }));
            return new UiButton { Button = button, Image = image, Label = text };
        }

        public static void BuildScroll(Transform parent, out ScrollRect scroll, out RectTransform viewport, out RectTransform content, float scrollbarSpace = 16f)
        {
            var scrollGo = New("Scroll", parent);
            scroll = scrollGo.AddComponent<ScrollRect>();

            var viewportGo = New("Viewport", scrollGo.transform);
            viewport = viewportGo.GetComponent<RectTransform>();
            Stretch(viewport);
            viewport.offsetMax = new Vector2(-scrollbarSpace, 0f);
            viewportGo.AddComponent<RectMask2D>();
            viewportGo.AddComponent<Image>().color = new Color(0, 0, 0, 0);   // receives wheel / drag

            var contentGo = New("Content", viewportGo.transform);
            content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            Vertical(contentGo, 6f);
            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var barGo = New("Scrollbar", scrollGo.transform);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1, 0);
            barRt.anchorMax = new Vector2(1, 1);
            barRt.pivot = new Vector2(1, 0.5f);
            barRt.sizeDelta = new Vector2(10f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            Rounded(barGo, TrackBg, 5f).raycastTarget = true;

            var sliding = New("SlidingArea", barGo.transform);
            Stretch(sliding.GetComponent<RectTransform>());
            var handle = New("Handle", sliding.transform);
            var handleRt = handle.GetComponent<RectTransform>();
            Stretch(handleRt);
            Rounded(handle, Accent, 5f).raycastTarget = true;

            var scrollbar = barGo.AddComponent<Scrollbar>();
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        public static void OnPointer(GameObject go, EventTriggerType type, Action<PointerEventData> onEvent)
        {
            var trigger = GetOrAdd<EventTrigger>(go);
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener((UnityAction<BaseEventData>)(data =>
            {
                var pointer = data.TryCast<PointerEventData>();
                if (pointer != null) onEvent(pointer);
            }));
            trigger.triggers.Add(entry);
        }
    }

    internal sealed class UiButton
    {
        public Button Button;
        public ProceduralImage Image;
        public TextMeshProUGUI Label;

        public GameObject Go => Button.gameObject;

        public void SetLabel(string text)
        {
            if (Label != null && Label.text != text) Label.text = text;
        }

        public void SetInteractable(bool value)
        {
            if (Button.interactable != value) Button.interactable = value;
        }

        public void SetActive(bool value)
        {
            if (Go.activeSelf != value) Go.SetActive(value);
        }
    }
}
