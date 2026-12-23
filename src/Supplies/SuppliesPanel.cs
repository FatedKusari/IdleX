using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using IdleX.Menu;
using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace IdleX.Supplies
{
    internal sealed class SuppliesPanel
    {
        private static readonly Color PanelBg = new Color32(18, 55, 74, 248);
        private static readonly Color RowBg = new Color32(11, 39, 47, 240);
        private static readonly Color ButtonBg = new Color(0.133f, 0.569f, 0.482f, 1f);
        private static readonly Color Accent = new Color32(51, 217, 178, 255);
        private static readonly Color TextMain = new Color32(235, 243, 245, 255);
        private static readonly Color Muted = new Color32(158, 191, 199, 255);
        private static readonly Color TrackBg = new Color(0.02f, 0.09f, 0.12f, 0.85f);

        private const float DefaultWidth = 1120f;
        private static readonly Vector2 MinSize = new Vector2(420f, 300f);
        private const float FrameHeight = 142f;
        private const float Pad = 16f;
        private const float ScrollbarSpace = 16f;
        private const float CellW = 100f, CellH = 86f, CellGap = 4f, IconSize = 52f;

        private static TMP_FontAsset _font;

        private GameObject _root;
        private Canvas _canvas;
        private RectTransform _window;
        private RectTransform _content, _viewport;
        private sealed class TileRef
        {
            public RectTransform Rect;
            public Func<TipInfo> Tip;
            public Item Item;
        }

        private readonly List<TileRef> _tiles = new List<TileRef>();
        private Action<Item, bool, Vector3> _onOpenItem;
        private TileRef _pressTile;
        private int _pressButton;
        private Vector2 _pressPos;
        private readonly HoverTip _tip = new HoverTip();
        private string _tipKey;
        private LayoutElement _scrollElement;
        private ScrollRect _scroll;
        private string _signature = "";
        private bool _userSized;
        private bool _placed;
        private Vector2 _userSize;
        private Vector2 _lastCanvas;
        private bool _needFit;

        private readonly List<TextMeshProUGUI> _activeLabels = new List<TextMeshProUGUI>();
        private readonly List<PotionRow> _activeRows = new List<PotionRow>();

        public bool IsVisible => _root != null && _root.activeSelf;


        public static SuppliesPanel Create(Action onClose, Action onRefresh, Action<Item, bool, Vector3> onOpenItem)
        {
            var panel = new SuppliesPanel();
            panel._onOpenItem = onOpenItem;
            panel.Build(onClose, onRefresh);
            return panel;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.activeSelf != visible)
            {
                _root.SetActive(visible);
                if (visible) _needFit = true;
            }
            if (!visible) { _tip.Hide(); _tipKey = null; _pressTile = null; }
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        public void Show(SupplySnapshot snap)
        {
            if (_root == null) return;

            var signature = Signature(snap);
            if (signature != _signature)
            {
                _signature = signature;
                Rebuild(snap);
            }
            else
            {
                UpdateTimers(snap);
            }
        }

        public void Tick()
        {
            if (_root == null || !_root.activeSelf || !_tip.Built) return;

            KeepOnScreen();

            if (_needFit)
            {
                _needFit = false;
                if (!_userSized) AutoFit();
            }

            TileRef hit = null;
            var mouse = (Vector2)Input.mousePosition;
            if (RectTransformUtility.RectangleContainsScreenPoint(_viewport, mouse, null))
            {
                foreach (var tile in _tiles)
                {
                    if (tile.Rect == null || !RectTransformUtility.RectangleContainsScreenPoint(tile.Rect, mouse, null)) continue;
                    hit = tile;
                    break;
                }
            }

            if (HandleClicks(hit, mouse)) return;

            if (hit == null)
            {
                _tip.Hide();
                _tipKey = null;
                return;
            }

            var info = hit.Tip();
            var key = info.Key();
            if (key != _tipKey)
            {
                _tipKey = key;
                _tip.Fill(info);
            }
            _tip.Show(mouse);
        }

        private bool HandleClicks(TileRef hit, Vector2 mouse)
        {
            for (var button = 0; button < 2; button++)
            {
                if (hit != null && Input.GetMouseButtonDown(button))
                {
                    _pressTile = hit;
                    _pressButton = button;
                    _pressPos = mouse;
                }

                if (!Input.GetMouseButtonUp(button) || _pressTile == null || _pressButton != button) continue;

                var tile = _pressTile;
                _pressTile = null;
                if (tile != hit || tile.Item == null || (mouse - _pressPos).sqrMagnitude > 64f) continue;

                _tip.Hide();
                _tipKey = null;
                _onOpenItem?.Invoke(tile.Item, button == 1, tile.Rect.position);
                return true;
            }
            return false;
        }


        private void Build(Action onClose, Action onRefresh)
        {
            _root = new GameObject("IdleX_SuppliesCanvas");
            Object.DontDestroyOnLoad(_root);
            _root.layer = LayerMask.NameToLayer("UI");

            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 300;
            UiScale.Setup(_root.AddComponent<CanvasScaler>());
            _root.AddComponent<GraphicRaycaster>();

            IdleX.Menu.NativeUi.Backdrop(_root.transform, onClose);
            var window = NewUI("Window", _root.transform);
            _window = window.GetComponent<RectTransform>();
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.pivot = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = Vector2.zero;
            _window.sizeDelta = new Vector2(DefaultWidth, 500f);
            Rounded(window, PanelBg, 10f).raycastTarget = true;

            var layout = window.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset((int)Pad, (int)Pad, 10, 28);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            BuildTitleBar(window.transform, onClose);
            BuildScrollArea(window.transform);
            _tip.Build(_root.transform);

            var buttons = NewUI("Buttons", window.transform);
            var row = buttons.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = false;
            SetHeight(buttons, 40f);
            AddButton(buttons.transform, "Refresh now", onRefresh);

            BuildGrip(window.transform);
        }

        private void BuildGrip(Transform window)
        {
            var grip = NewUI("ResizeGrip", window);
            var rect = grip.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(22f, 22f);
            rect.anchoredPosition = new Vector2(-6f, 6f);
            GetOrAdd<LayoutElement>(grip).ignoreLayout = true;
            Rounded(grip, new Color(1f, 1f, 1f, 0.22f), 5f).raycastTarget = true;

            var trigger = grip.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entry.callback.AddListener((UnityAction<BaseEventData>)(data =>
            {
                var pointer = data.TryCast<PointerEventData>();
                if (pointer == null || _canvas == null) return;
                ResizeBy(pointer.delta / _canvas.scaleFactor);
            }));
            trigger.triggers.Add(entry);
        }

        private void ResizeBy(Vector2 delta)
        {
            var old = _window.sizeDelta;
            var size = UiScale.Fit(new Vector2(old.x + delta.x, old.y - delta.y), MinSize, CanvasSize());
            var applied = size - old;
            if (applied == Vector2.zero) return;

            _window.sizeDelta = size;
            _window.anchoredPosition += new Vector2(applied.x * 0.5f, -applied.y * 0.5f);   // the window's pivot is its centre
            _userSize = size;
            _userSized = true;
        }

        private Vector2 CanvasSize()
        {
            var scale = Mathf.Max(0.01f, _canvas.scaleFactor);
            return new Vector2(Screen.width, Screen.height) / scale;
        }

        private void KeepOnScreen()
        {
            if (_window == null || _canvas == null) return;
            var screen = CanvasSize();
            if (screen.x < 10f || screen.y < 10f) return;

            if ((screen - _lastCanvas).sqrMagnitude > 0.25f)
            {
                _lastCanvas = screen;
                if (_userSized)
                {
                    var wanted = UiScale.Fit(_userSize, MinSize, screen);
                    if ((_window.sizeDelta - wanted).sqrMagnitude > 0.01f) _window.sizeDelta = wanted;
                }
                else _needFit = true;
            }

            var size = _window.sizeDelta;
            var pos = _window.anchoredPosition;
            var limit = new Vector2(Mathf.Max(0f, (screen.x - size.x) / 2f), Mathf.Max(0f, (screen.y - size.y) / 2f));   // the window's pivot is its centre
            var clamped = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
            if ((pos - clamped).sqrMagnitude > 0.01f) _window.anchoredPosition = clamped;
        }

        private void AutoFit()
        {
            if (_window == null || _canvas == null) return;

            var screen = CanvasSize();
            var width = Mathf.Clamp(DefaultWidth, MinSize.x, screen.x * 0.6f);
            _window.sizeDelta = new Vector2(width, _window.sizeDelta.y);

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_window);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            var contentHeight = LayoutUtility.GetPreferredHeight(_content);

            var height = Mathf.Clamp(contentHeight + FrameHeight, MinSize.y, screen.y * 0.8f);
            _window.sizeDelta = new Vector2(width, height);
            if (!_placed)
            {
                _placed = true;
                _window.anchoredPosition = Vector2.zero;
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        private void BuildTitleBar(Transform parent, Action onClose)
        {
            var bar = NewUI("TitleBar", parent);
            var image = bar.AddComponent<Image>();
            image.color = new Color(0, 0, 0, 0);
            image.raycastTarget = true;

            var layout = bar.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            SetHeight(bar, 40f);

            var spacer = NewUI("Spacer", bar.transform);
            SetWidth(spacer, 40f);

            var title = NewText(bar.transform, "Supplies", 24f, TextMain, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.enableWordWrapping = false;
            GetOrAdd<LayoutElement>(title.gameObject).flexibleWidth = 1f;

            var close = AddButton(bar.transform, "X", onClose);
            SetWidth(close.gameObject, 40f);
            GetOrAdd<LayoutElement>(close.gameObject).flexibleWidth = 0f;

            var trigger = bar.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            entry.callback.AddListener((UnityAction<BaseEventData>)(data =>
            {
                var pointer = data.TryCast<PointerEventData>();
                if (pointer == null || _canvas == null) return;
                _window.anchoredPosition += pointer.delta / _canvas.scaleFactor;
            }));
            trigger.triggers.Add(entry);
        }

        private void BuildScrollArea(Transform parent)
        {
            var scrollGo = NewUI("Scroll", parent);
            _scrollElement = scrollGo.AddComponent<LayoutElement>();
            _scrollElement.minHeight = 120f;
            _scrollElement.preferredHeight = 300f;
            _scrollElement.flexibleWidth = 1f;
            _scrollElement.flexibleHeight = 1f;
            _scroll = scrollGo.AddComponent<ScrollRect>();

            var viewport = NewUI("Viewport", scrollGo.transform);
            var viewportRt = viewport.GetComponent<RectTransform>();
            _viewport = viewportRt;
            Stretch(viewportRt);
            viewportRt.offsetMax = new Vector2(-ScrollbarSpace, 0f);
            viewport.AddComponent<RectMask2D>();
            viewport.AddComponent<Image>().color = new Color(0, 0, 0, 0);

            var contentGo = NewUI("Content", viewport.transform);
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
            contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var barGo = NewUI("Scrollbar", scrollGo.transform);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(1, 0);
            barRt.anchorMax = new Vector2(1, 1);
            barRt.pivot = new Vector2(1, 0.5f);
            barRt.sizeDelta = new Vector2(10f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            Rounded(barGo, TrackBg, 5f).raycastTarget = true;

            var sliding = NewUI("SlidingArea", barGo.transform);
            Stretch(sliding.GetComponent<RectTransform>());

            var handle = NewUI("Handle", sliding.transform);
            var handleRt = handle.GetComponent<RectTransform>();
            Stretch(handleRt);
            Rounded(handle, Accent, 5f).raycastTarget = true;

            var scrollbar = barGo.AddComponent<Scrollbar>();
            scrollbar.handleRect = handleRt;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            _scroll.viewport = viewportRt;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 35f;
            _scroll.verticalScrollbar = scrollbar;
            _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }


        private void Rebuild(SupplySnapshot s)
        {
            for (var i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }
            _activeLabels.Clear();
            _activeRows.Clear();
            _tiles.Clear();
            _pressTile = null;
            _tip.Hide();
            _tipKey = null;

            if (s.Error != null)
            {
                var msg = NewText(_content, s.Error, 18f, Muted, TextAlignmentOptions.TopLeft);
                SetHeight(msg.gameObject, 40f);
                FinishLayout();
                return;
            }

            Heading("Food");
            if (s.Food.Count == 0) Note("No food found.");
            else
            {
                TotalRow("Total food", $"Bag {Icons.Short(s.TotalInInventory)}   Chest {Icons.Short(s.TotalInStorage)}", s.TotalFood.ToString("N0"));
                TotalRow("Total healing", "", s.TotalHeal.ToString("N0") + " HP");
                var grid = NewGrid();
                foreach (var f in s.Food)
                {
                    var tip = TipInfo.Of(f.Icon, f.Name, $"Amount: {f.Amount:N0}", $"Total heal: {f.TotalHeal:N0} HP", ClickHint(f.InInventory, f.InStorage));
                    Tile(grid, f.Icon, f.Name, Icons.Short(f.Amount), () => tip, null, f.Item);
                }
            }

            Heading("Potions in stock");
            if (s.PotionStock.Count == 0) Note("No potions found.");
            else
            {
                TotalRow("Total potions", $"Bag {Icons.Short(s.TotalPotionsInInventory)}   Chest {Icons.Short(s.TotalPotionsInStorage)}", s.TotalPotions.ToString("N0"));
                var grid = NewGrid(CellH + 18f);   // a little taller: amount, then the total time under it
                foreach (var p in s.PotionStock)
                {
                    var tip = PotionTimeTip(p);
                    Tile(grid, p.Icon, p.Name, Icons.Short(p.Amount), () => tip,
                         p.SecondsPerPotion > 0 ? SupplyReader.ShortDuration(p.TotalSeconds) : "", p.Item);
                }
            }

            Heading("Active potions");
            if (s.Potions.Count == 0) Note("No potions active.");
            else
            {
                var grid = NewGrid();
                for (var i = 0; i < s.Potions.Count; i++)
                {
                    var index = i;
                    _activeRows.Add(s.Potions[i]);
                    var type = s.Potions[i].Type;
                    var owned = s.PotionStock.Find(x => x.Type == type);   // clicking an active potion opens the one you have in stock
                    var label = Tile(grid, s.Potions[i].Icon, s.Potions[i].Name, TimeText(s.Potions[i]), () => ActiveTip(index), null, owned != null ? owned.Item : null);
                    _activeLabels.Add(label);
                }
            }

            FinishLayout();
        }

        private void UpdateTimers(SupplySnapshot s)
        {
            if (s.Error != null || s.Potions.Count != _activeLabels.Count) return;
            for (var i = 0; i < s.Potions.Count; i++)
            {
                _activeRows[i] = s.Potions[i];
                if (_activeLabels[i] != null) _activeLabels[i].text = TimeText(s.Potions[i]);
            }
        }

        private static TipInfo PotionTimeTip(PotionStockRow p)
        {
            return TipInfo.Of(p.Icon, p.Name,
                $"Amount: {p.Amount:N0}",
                p.SecondsPerPotion > 0 ? "Time each: " + SupplyReader.LongDuration(p.SecondsPerPotion) : null,
                p.SecondsPerPotion > 0 ? "Total time: " + SupplyReader.LongDuration(p.TotalSeconds) : null,
                ClickHint(p.InInventory, p.InStorage));
        }

        private static string ClickHint(long inBag, long inChest)
        {
            if (inBag > 0 && inChest > 0) return "Click: bag menu  |  Right-click: chest menu";
            return inBag > 0 || inChest > 0 ? "Click: open item menu" : null;
        }

        private static string TimeText(PotionRow p) => p.Permanent ? "Permanent" : SupplyReader.Duration(p.SecondsLeft);

        private TipInfo ActiveTip(int index)
        {
            if (index >= _activeRows.Count) return TipInfo.Of(null, "");
            var p = _activeRows[index];
            return TipInfo.Of(p.Icon, p.Name,
                p.Permanent ? "Permanent" : "Time left: " + TimeText(p),
                p.StrengthPercent > 0 ? $"Strength: {p.StrengthPercent}%" : null);
        }

        private void FinishLayout()
        {
            if (_userSized)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
                _scroll.verticalNormalizedPosition = 1f;
                return;
            }

            if (_root != null && _root.activeSelf) AutoFit();
            else _needFit = true;
        }

        private static string Signature(SupplySnapshot s)
        {
            var sb = new StringBuilder();
            if (s.Error != null) return "E:" + s.Error;
            foreach (var f in s.Food) sb.Append(f.Name).Append('|').Append(f.InInventory).Append('|').Append(f.InStorage).Append('|').Append(f.HealPerItem).Append(';');
            sb.Append('#');
            foreach (var p in s.PotionStock) sb.Append(p.Name).Append('|').Append(p.InInventory).Append('|').Append(p.InStorage).Append(';');
            sb.Append('#');
            foreach (var p in s.Potions) sb.Append(p.Name).Append('|').Append(p.Permanent).Append('|').Append(p.StrengthPercent).Append(';');
            return sb.ToString();
        }


        private void Heading(string text)
        {
            var label = NewText(_content, text, 22f, TextMain, TextAlignmentOptions.MidlineLeft);
            label.fontStyle = FontStyles.Bold;
            label.enableWordWrapping = false;
            SetHeight(label.gameObject, 36f);
        }

        private void Note(string text)
        {
            var label = NewText(_content, text, 17f, Muted, TextAlignmentOptions.MidlineLeft);
            SetHeight(label.gameObject, 32f);
        }

        private void TotalRow(string left, string middle, string right)
        {
            var row = NewUI("TotalRow", _content);
            Rounded(row, RowBg, 6f);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 4, 4);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            SetHeight(row, 38f);

            var l = NewText(row.transform, left, 18f, Accent, TextAlignmentOptions.MidlineLeft);
            l.fontStyle = FontStyles.Bold;
            l.enableWordWrapping = false;
            GetOrAdd<LayoutElement>(l.gameObject).flexibleWidth = 1f;

            if (!string.IsNullOrEmpty(middle))
            {
                var m = NewText(row.transform, middle, 16f, Muted, TextAlignmentOptions.MidlineRight);
                m.enableWordWrapping = false;
                SetWidth(m.gameObject, 240f);
            }

            var r = NewText(row.transform, right, 18f, Accent, TextAlignmentOptions.MidlineRight);
            r.fontStyle = FontStyles.Bold;
            r.enableWordWrapping = false;
            SetWidth(r.gameObject, 150f);
        }

        private Transform NewGrid(float cellHeight = CellH)
        {
            var go = NewUI("Grid", _content);
            var grid = go.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellW, cellHeight);
            grid.spacing = new Vector2(CellGap, CellGap);
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
            grid.childAlignment = TextAnchor.UpperLeft;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return go.transform;
        }

        private TextMeshProUGUI Tile(Transform grid, Sprite icon, string name, string label, Func<TipInfo> detail, string subLabel = null, Item item = null)
        {
            var cell = NewUI("Tile", grid);
            Rounded(cell, RowBg, 8f).raycastTarget = true;

            var iconGo = NewUI("Icon", cell.transform);
            var iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 1f);
            iconRt.pivot = new Vector2(0.5f, 1f);
            iconRt.anchoredPosition = new Vector2(0f, -6f);
            iconRt.sizeDelta = new Vector2(IconSize, IconSize);
            if (icon != null)
            {
                var image = iconGo.AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            else
            {
                var fallback = NewText(iconGo.transform, name, 12f, TextMain, TextAlignmentOptions.Center);
                Stretch(fallback.rectTransform);
                fallback.raycastTarget = false;
            }

            var text = NewText(cell.transform, label, 16f, TextMain, TextAlignmentOptions.Center);
            text.fontStyle = FontStyles.Bold;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            var textRt = text.rectTransform;
            textRt.anchorMin = new Vector2(0f, 0f);
            textRt.anchorMax = new Vector2(1f, 0f);
            textRt.pivot = new Vector2(0.5f, 0f);
            textRt.anchoredPosition = new Vector2(0f, subLabel != null ? 22f : 4f);
            textRt.sizeDelta = new Vector2(-6f, subLabel != null ? 22f : 24f);

            if (subLabel != null)
            {
                var sub = NewText(cell.transform, subLabel, 13f, Muted, TextAlignmentOptions.Center);
                sub.enableWordWrapping = false;
                sub.overflowMode = TextOverflowModes.Ellipsis;
                var subRt = sub.rectTransform;
                subRt.anchorMin = new Vector2(0f, 0f);
                subRt.anchorMax = new Vector2(1f, 0f);
                subRt.pivot = new Vector2(0.5f, 0f);
                subRt.anchoredPosition = new Vector2(0f, 4f);
                subRt.sizeDelta = new Vector2(-6f, 18f);
            }

            _tiles.Add(new TileRef { Rect = cell.GetComponent<RectTransform>(), Tip = detail, Item = item });

            return text;
        }


        private static TMP_FontAsset FindFont()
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

        private static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private static ProceduralImage Rounded(GameObject go, Color color, float radius)
        {
            var image = go.AddComponent<ProceduralImage>();
            image.color = color;
            image.raycastTarget = false;
            go.AddComponent<UniformModifier>().radius = radius;
            return image;
        }

        private static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            var go = NewUI("Text", parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            var font = FindFont();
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

        private static Button AddButton(Transform parent, string label, Action onClick)
        {
            var go = NewUI("Button", parent);
            var image = Rounded(go, ButtonBg, 5f);
            image.raycastTarget = true;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var element = go.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = 38f;
            element.flexibleWidth = 1f;

            var text = NewText(go.transform, label, 18f, Color.white, TextAlignmentOptions.Center);
            text.enableWordWrapping = false;
            Stretch(text.rectTransform);

            button.onClick.AddListener((UnityAction)(() => { try { onClick(); } catch (Exception e) { Plugin.Logger.LogWarning("[Supplies] button failed: " + e.Message); } }));
            return button;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetHeight(GameObject go, float height)
        {
            var element = GetOrAdd<LayoutElement>(go);
            element.minHeight = height;
            element.preferredHeight = height;
        }

        private static void SetWidth(GameObject go, float width)
        {
            var element = GetOrAdd<LayoutElement>(go);
            element.minWidth = width;
            element.preferredWidth = width;
        }
    }
}
