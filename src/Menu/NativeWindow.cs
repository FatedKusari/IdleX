using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    internal sealed class NativeWindow
    {
        private readonly string _title;
        private readonly string[] _tabNames;
        private readonly Action _onClose;
        private readonly Action<int> _onTab;
        private readonly Vector2 _start, _min;
        private Vector2 _desired;
        private readonly int _order;

        public GameObject Root { get; private set; }
        public RectTransform Window { get; private set; }
        public RectTransform Viewport { get; private set; }
        public RectTransform Content { get; private set; }
        public ScrollRect Scroll { get; private set; }
        public TextMeshProUGUI Status { get; private set; }
        public Canvas Canvas { get; private set; }

        private RectTransform _canvasRect;
        private UiButton[] _tabButtons;
        private GameObject[] _pages;

        // popup
        private GameObject _popup;
        private TextMeshProUGUI _popupTitle, _popupBody;
        private LayoutElement _popupScrollElement;
        private RectTransform _popupContent;
        private UiButton _popupConfirm, _popupCancel, _popupOk;
        private string _shownPopupText;

        public NativeWindow(string title, string[] tabNames, int sortingOrder, Vector2 startSize, Vector2 minSize, Action onClose, Action<int> onTab)
        {
            _title = title; _tabNames = tabNames; _order = sortingOrder; _start = startSize; _min = minSize;
            _desired = startSize;
            _onClose = onClose; _onTab = onTab;
        }

        public bool Built => Root != null;
        public Transform Page(int index) => _pages[index].transform;

        public void Build()
        {
            Root = new GameObject("IdleX_" + _title.Replace(' ', '_') + "Canvas");
            Object.DontDestroyOnLoad(Root);
            Root.layer = LayerMask.NameToLayer("UI");

            Canvas = Root.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = _order;
            UiScale.Setup(Root.AddComponent<CanvasScaler>());
            Root.AddComponent<GraphicRaycaster>();
            _canvasRect = Root.GetComponent<RectTransform>();

            NativeUi.Backdrop(Root.transform, _onClose);
            var window = NativeUi.New("Window", Root.transform);
            Window = window.GetComponent<RectTransform>();
            Window.anchorMin = Window.anchorMax = new Vector2(0.5f, 0.5f);
            Window.pivot = new Vector2(0f, 1f);
            Window.sizeDelta = _start;
            Window.anchoredPosition = new Vector2(-_start.x / 2f, _start.y / 2f);
            NativeUi.Rounded(window, NativeUi.PanelBg, 10f).raycastTarget = true;
            NativeUi.Vertical(window, 6f, 14);

            BuildTitleBar(window.transform);
            BuildTabs(window.transform);

            Status = NativeUi.Text(window.transform, "", 17f, NativeUi.Accent, TextAlignmentOptions.TopLeft);
            NativeUi.GetOrAdd<LayoutElement>(Status.gameObject).minHeight = 24f;
            Status.gameObject.SetActive(false);

            Scroll = null;
            NativeUi.BuildScroll(window.transform, out var scroll, out var viewport, out var content);
            Scroll = scroll; Viewport = viewport; Content = content;
            var scrollElement = scroll.gameObject.AddComponent<LayoutElement>();
            scrollElement.flexibleHeight = 1f;
            scrollElement.flexibleWidth = 1f;
            scrollElement.minHeight = 120f;

            _pages = new GameObject[_tabNames.Length];
            for (var i = 0; i < _tabNames.Length; i++)
            {
                var page = NativeUi.New("Page" + i, Content);
                NativeUi.Vertical(page, 8f);
                _pages[i] = page;
            }

            BuildGrip(window.transform);
            BuildPopup();
        }

        private void BuildTitleBar(Transform parent)
        {
            var bar = NativeUi.New("TitleBar", parent);
            var image = bar.AddComponent<Image>();
            image.color = new Color(0, 0, 0, 0);
            image.raycastTarget = true;
            var layout = NativeUi.Horizontal(bar, 0f);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = false;
            NativeUi.Height(bar, 40f);

            NativeUi.Width(NativeUi.New("Spacer", bar.transform), 40f);
            var title = NativeUi.Text(bar.transform, _title, 24f, NativeUi.TextMain, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.enableWordWrapping = false;
            NativeUi.GetOrAdd<LayoutElement>(title.gameObject).flexibleWidth = 1f;
            var close = NativeUi.Button(bar.transform, "X", () => _onClose(), 36f, 40f);
            close.Image.color = new Color32(196, 62, 55, 255);

            NativeUi.OnPointer(bar, EventTriggerType.Drag, pointer => Window.anchoredPosition += pointer.delta / Canvas.scaleFactor);
        }

        private void BuildTabs(Transform parent)
        {
            var row = NativeUi.New("Tabs", parent);
            NativeUi.Horizontal(row, 6f);
            NativeUi.Height(row, 40f);
            _tabButtons = new UiButton[_tabNames.Length];
            for (var i = 0; i < _tabNames.Length; i++)
            {
                var index = i;
                _tabButtons[i] = NativeUi.Button(row.transform, _tabNames[i], () => _onTab(index), 40f);
            }
        }

        private void BuildGrip(Transform parent)
        {
            var grip = NativeUi.New("Grip", parent);
            NativeUi.GetOrAdd<LayoutElement>(grip).ignoreLayout = true;
            var rt = grip.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-4f, 4f);
            rt.sizeDelta = new Vector2(22f, 22f);
            NativeUi.Rounded(grip, new Color(1f, 1f, 1f, 0.35f), 4f).raycastTarget = true;
            NativeUi.OnPointer(grip, EventTriggerType.Drag, pointer =>
            {
                var delta = pointer.delta / Canvas.scaleFactor;
                _desired = UiScale.Fit(new Vector2(Window.sizeDelta.x + delta.x, Window.sizeDelta.y - delta.y), _min, _canvasRect.rect.size);
                Window.sizeDelta = _desired;
            });
        }

        private void BuildPopup()
        {
            _popup = NativeUi.New("Popup", Root.transform);
            var dim = _popup.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;
            NativeUi.Stretch(_popup.GetComponent<RectTransform>());

            var panel = NativeUi.New("Panel", _popup.transform);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 100f);
            NativeUi.Rounded(panel, NativeUi.PanelBg, 10f).raycastTarget = true;
            NativeUi.Vertical(panel, 10f, 16);
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _popupTitle = NativeUi.Text(panel.transform, "", 22f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            _popupTitle.fontStyle = FontStyles.Bold;
            NativeUi.Height(_popupTitle.gameObject, 34f);

            NativeUi.BuildScroll(panel.transform, out var scroll, out _, out _popupContent);
            _popupScrollElement = scroll.gameObject.AddComponent<LayoutElement>();
            _popupScrollElement.preferredHeight = 120f;
            _popupScrollElement.flexibleWidth = 1f;
            _popupBody = NativeUi.Body(_popupContent, "", NativeUi.TextMain);

            var buttons = NativeUi.Row(panel.transform, 40f);
            _popupConfirm = NativeUi.Button(buttons, "OK", () => _popupConfirmClick?.Invoke(), 40f);
            _popupCancel = NativeUi.Button(buttons, "Cancel", () => _popupCloseClick?.Invoke(), 40f);
            _popupOk = NativeUi.Button(buttons, "OK", () => _popupCloseClick?.Invoke(), 40f);
            _popup.SetActive(false);
        }

        private Action _popupConfirmClick, _popupCloseClick;

        public void SyncPopup(string title, string text, bool hasConfirm, string confirmLabel, Action confirm, Action close)
        {
            _popupConfirmClick = confirm;
            _popupCloseClick = close;

            var open = text != null;
            if (_popup.activeSelf != open) _popup.SetActive(open);
            if (!open) { _shownPopupText = null; return; }

            if (_shownPopupText != text)
            {
                _shownPopupText = text;
                _popupTitle.text = title ?? "";
                _popupBody.text = text;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_popupContent);
                _popupScrollElement.preferredHeight = Mathf.Clamp(LayoutUtility.GetPreferredHeight(_popupContent) + 4f, 60f, 380f);
            }

            _popupConfirm.SetActive(hasConfirm);
            _popupCancel.SetActive(hasConfirm);
            _popupOk.SetActive(!hasConfirm);
            if (hasConfirm) _popupConfirm.SetLabel(confirmLabel ?? "OK");
        }

        public void SetTab(int tab, Func<int, string> labelFor)
        {
            tab = Mathf.Clamp(tab, 0, _tabNames.Length - 1);
            for (var i = 0; i < _tabNames.Length; i++)
            {
                _tabButtons[i].SetLabel(labelFor(i));
                _tabButtons[i].Image.color = i == tab ? NativeUi.Accent : NativeUi.ButtonBg;
                _tabButtons[i].Label.color = i == tab ? new Color32(8, 38, 46, 255) : Color.white;
                if (_pages[i].activeSelf != (i == tab)) _pages[i].SetActive(i == tab);
            }
        }

        public void SetStatus(string text)
        {
            var show = !string.IsNullOrEmpty(text);
            if (Status.gameObject.activeSelf != show) Status.gameObject.SetActive(show);
            if (show && Status.text != text) Status.text = text;
        }

        public void ResetScroll() { if (Scroll != null) Scroll.verticalNormalizedPosition = 1f; }

        public void SetVisible(bool visible)
        {
            if (Root != null && Root.activeSelf != visible) Root.SetActive(visible);
        }

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root);
            Root = null;
        }

        public void KeepOnScreen()
        {
            var size = _canvasRect.rect.size;
            if (size.x < 10f || size.y < 10f) return;

            var wanted = UiScale.Fit(_desired, _min, size);
            var w = wanted.x;
            var h = wanted.y;
            if ((Window.sizeDelta - wanted).sqrMagnitude > 0.01f) Window.sizeDelta = wanted;

            var pos = Window.anchoredPosition;
            var clamped = new Vector2(Mathf.Clamp(pos.x, -size.x / 2f, size.x / 2f - w), Mathf.Clamp(pos.y, -size.y / 2f + h, size.y / 2f));
            if ((pos - clamped).sqrMagnitude > 0.01f) Window.anchoredPosition = clamped;
        }
    }
}
