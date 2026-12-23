using System;
using System.Collections.Generic;
using System.Text;
using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.UI.ProceduralImage;
using Object = UnityEngine.Object;

namespace IdleX.InventoryLayout
{
    internal sealed class LayoutPanel
    {
        private const float StartW = 780f, StartH = 800f, MinW = 500f, MinH = 440f;
        private Vector2 _desired = new Vector2(StartW, StartH);   // the size you chose; shown squeezed to fit the screen
        private const float CellH = 52f;
        private const int Cols = 8;
        private const int TabCount = 4;
        private static readonly string[] TabNames = { "Layout", "Editor", "Saved", "Log" };

        private readonly LayoutWindow _w;

        // window
        private GameObject _root;
        private Canvas _canvas;
        private RectTransform _canvasRect, _window, _viewport, _content;
        private ScrollRect _scroll;
        private readonly UiButton[] _tabButtons = new UiButton[TabCount];
        private readonly GameObject[] _pages = new GameObject[TabCount];
        private TextMeshProUGUI _status;
        private GameObject _progressBox;
        private RectTransform _progressFill;
        private TextMeshProUGUI _progressText;

        // layout page
        private GameObject _lBlock, _lWarnBox;
        private GameSection _lPlan, _lGhostSection;
        private TextMeshProUGUI _lSub, _lStatPlace, _lStatSwaps, _lStatGhosts, _lOverflow, _lWarn, _lLeaveDesc, _lGhostReasons, _lGhost;
        private UiButton _lCopy, _lPaste, _lFit, _lLeave, _lApply, _lRecheck, _lClear;
        private int _ghostsPref = -1;       // the "can't be placed" list: -1 = automatic (open when short), 0 = closed, 1 = open
        private bool _ghostsOpen;
        private object _ghostPlan;          // the plan the preference above belongs to

        // editor page
        private GameObject _eEmpty, _eBlock, _ePicker;
        private TextMeshProUGUI _eHint, _eWarn, _eHover;
        private UiButton _eStart, _eFit, _eAdd, _eClearSlot, _eDeselect, _eFilter;
        private RectTransform _pickContent, _grid, _hoverBox;
        private readonly List<Cell> _cells = new List<Cell>();
        private bool _iconsPending;
        private int _hoverSlot = -2;

        // saved page
        private TextMeshProUGUI _sCount, _sEmpty;
        private UiButton _sName, _sSaveLoaded, _sSaveMine;
        private RectTransform _sList;

        // log page
        private TextMeshProUGUI _logText;
        private UiButton _logClear;

        // popup
        private GameObject _popup;
        private TextMeshProUGUI _popupTitle, _popupBody;
        private LayoutElement _popupScrollElement;
        private RectTransform _popupContent;
        private UiButton _popupConfirm, _popupCancel, _popupOk;
        private string _shownPopupText;

        // change detection
        private long _sig;
        private float _nextPoll;
        private int _lastTab = -1;

        public LayoutPanel(LayoutWindow w) { _w = w; }

        public bool Built => _root != null;

        public void SetVisible(bool visible)
        {
            if (_root == null) { if (visible) Build(); else return; }
            if (_root != null && _root.activeSelf != visible)
            {
                _root.SetActive(visible);
                if (visible) { _sig = 0; _nextPoll = 0f; }
            }
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        public bool PointerOver()
        {
            return _root != null && _root.activeSelf && _window != null &&
                   RectTransformUtility.RectangleContainsScreenPoint(_window, Input.mousePosition, null);
        }


        private void Build()
        {
            _root = new GameObject("IdleX_LayoutCanvas");
            Object.DontDestroyOnLoad(_root);
            _root.layer = LayerMask.NameToLayer("UI");

            _canvas = _root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 310;
            UiScale.Setup(_root.AddComponent<CanvasScaler>());
            _root.AddComponent<GraphicRaycaster>();
            _canvasRect = _root.GetComponent<RectTransform>();

            NativeUi.Backdrop(_root.transform, () => { _w._visible = false; });
            var window = NativeUi.New("Window", _root.transform);
            _window = window.GetComponent<RectTransform>();
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.pivot = new Vector2(0f, 1f);
            _window.sizeDelta = new Vector2(StartW, StartH);
            _window.anchoredPosition = new Vector2(-StartW / 2f, StartH / 2f);
            NativeUi.Rounded(window, NativeUi.PanelBg, 10f).raycastTarget = true;
            NativeUi.Vertical(window, 6f, 14);

            BuildTitleBar(window.transform);
            BuildTabs(window.transform);

            _status = NativeUi.Text(window.transform, "", 17f, NativeUi.Muted, TextAlignmentOptions.TopLeft);
            var statusElement = NativeUi.GetOrAdd<LayoutElement>(_status.gameObject);
            statusElement.minHeight = 26f;

            BuildProgress(window.transform);

            NativeUi.BuildScroll(window.transform, out _scroll, out _viewport, out _content);
            var scrollElement = _scroll.gameObject.AddComponent<LayoutElement>();
            scrollElement.flexibleHeight = 1f;
            scrollElement.flexibleWidth = 1f;
            scrollElement.minHeight = 120f;

            for (var i = 0; i < TabCount; i++)
            {
                var page = NativeUi.New("Page" + i, _content);
                NativeUi.Vertical(page, 8f);
                _pages[i] = page;
            }
            BuildLayoutPage(_pages[0].transform);
            BuildEditorPage(_pages[1].transform);
            BuildSavedPage(_pages[2].transform);
            BuildLogPage(_pages[3].transform);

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
            var title = NativeUi.Text(bar.transform, "Inventory Layout", 24f, NativeUi.TextMain, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.enableWordWrapping = false;
            NativeUi.GetOrAdd<LayoutElement>(title.gameObject).flexibleWidth = 1f;
            var close = NativeUi.Button(bar.transform, "X", () => { _w._visible = false; }, 36f, 40f);
            close.Image.color = ToolStyle.CloseRed;

            NativeUi.OnPointer(bar, EventTriggerType.Drag, pointer =>
                _window.anchoredPosition += pointer.delta / _canvas.scaleFactor);
        }

        private void BuildTabs(Transform parent)
        {
            var row = NativeUi.New("Tabs", parent);
            NativeUi.Horizontal(row, 6f);
            NativeUi.Height(row, 40f);
            for (var i = 0; i < TabCount; i++)
            {
                var index = i;
                _tabButtons[i] = NativeUi.Button(row.transform, TabNames[i], () => SelectTab(index), 40f);
            }
        }

        private void SelectTab(int index)
        {
            _w._tab = index;
            _w._focus = 0;
            if (index == 2) _w._saved = LayoutStore.LoadAll();
            if (index != 1) { _w._sel = -1; _w._armedItem = 0; _w._pickerOpen = false; }
            _w.Version++;
        }

        private void BuildProgress(Transform parent)
        {
            _progressBox = NativeUi.New("Progress", parent);
            NativeUi.Vertical(_progressBox, 6f);

            var track = NativeUi.New("Track", _progressBox.transform);
            NativeUi.Rounded(track, NativeUi.RowBg, 6f);
            NativeUi.Height(track, 34f);

            var fill = NativeUi.New("Fill", track.transform);
            _progressFill = fill.GetComponent<RectTransform>();
            _progressFill.anchorMin = Vector2.zero;
            _progressFill.anchorMax = new Vector2(0f, 1f);
            _progressFill.offsetMin = _progressFill.offsetMax = Vector2.zero;
            NativeUi.Rounded(fill, NativeUi.Accent, 6f);

            _progressText = NativeUi.Text(track.transform, "", 17f, Color.white, TextAlignmentOptions.Center);
            _progressText.enableWordWrapping = false;
            NativeUi.Stretch(_progressText.rectTransform);
            _progressText.fontStyle = FontStyles.Bold;

            NativeUi.Button(_progressBox.transform, "Stop", () => { _w._queue.Clear(); _w.FinishApply(true); }, 40f);
            _progressBox.SetActive(false);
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
            var image = NativeUi.Rounded(grip, new Color(1f, 1f, 1f, 0.35f), 4f);
            image.raycastTarget = true;
            NativeUi.OnPointer(grip, EventTriggerType.Drag, pointer =>
            {
                var delta = pointer.delta / _canvas.scaleFactor;
                _desired = UiScale.Fit(new Vector2(_window.sizeDelta.x + delta.x, _window.sizeDelta.y - delta.y), new Vector2(MinW, MinH), _canvasRect.rect.size);
                _window.sizeDelta = _desired;
            });
        }


        private static TextMeshProUGUI Body(Transform parent, string text, Color? color = null)
        {
            return NativeUi.Text(parent, text, 17f, color ?? NativeUi.Muted, TextAlignmentOptions.TopLeft);
        }

        private static Transform Row(Transform parent, float height, float spacing = 8f)
        {
            var row = NativeUi.New("Row", parent);
            NativeUi.Horizontal(row, spacing);
            NativeUi.Height(row, height);
            return row.transform;
        }

        private UiButton InputField(Transform parent, int id)
        {
            return NativeUi.Button(parent, "", () => { _w._focus = _w._focus == id ? 0 : id; _sig = 0; }, 38f);
        }


        private void BuildLayoutPage(Transform p)
        {
            // copy / paste
            var mine = ToolStyle.AddGameSection(p, "Your layout");
            ToolStyle.AddGameText(mine.Content, "Copy how your inventory is arranged as a code, to back it up or share it. Or paste a code to preview it here before you apply it.");
            var row = Row(mine.Content, 44f);
            _lCopy = NativeUi.Button(row, "Copy my layout", () => { _w.CopyMine(); _w.Version++; }, 44f);
            _lPaste = NativeUi.Button(row, "Paste layout code", () => { _w.PasteTheirs(); _w.Version++; }, 44f);

            var block = NativeUi.New("PlanBlock", p);
            _lBlock = block;
            NativeUi.Vertical(block, 10f);

            _lPlan = ToolStyle.AddGameSection(block.transform, "Layout");
            _lSub = ToolStyle.AddGameText(_lPlan.Content, "");
            _lStatPlace = ToolStyle.AddStatRow(_lPlan.Content, "Already in the right slot");
            _lStatSwaps = ToolStyle.AddStatRow(_lPlan.Content, "Swaps needed");
            _lStatGhosts = ToolStyle.AddStatRow(_lPlan.Content, "Can't be placed");
            _lOverflow = ToolStyle.AddGameText(_lPlan.Content, "");

            _lWarnBox = NativeUi.New("Space", _lPlan.Content);
            NativeUi.Vertical(_lWarnBox, 6f);
            _lWarn = ToolStyle.AddGameText(_lWarnBox.transform, "", NativeUi.Warn);
            _lFit = NativeUi.Button(_lWarnBox.transform, "Fit to my space (move them into free slots)", () => { _w.FitToSpace(); }, 40f);

            var how = ToolStyle.AddGameSection(block.transform, "How to apply");
            _lLeave = NativeUi.Button(how.Content, "", () => { _w._leaveOthers = !_w._leaveOthers; _w.Preview(); }, 44f);
            _lLeaveDesc = ToolStyle.AddGameText(how.Content, "");
            var actions = Row(how.Content, 44f);
            _lApply = NativeUi.Button(actions, "Apply layout", () => _w.ConfirmApply(), 44f);
            _lRecheck = NativeUi.Button(actions, "Re-check", () => { _w.Preview(); _w._status = "Re-checked against your current inventory."; }, 44f, 120f);
            _lClear = NativeUi.Button(actions, "Clear", () =>
            {
                _w._plan = null; _w._target = null; _w._owner = null;
                _w._targetCapacity = 0;
                _w.RebuildIndex(); _w._ghostSlots.Clear();
                _w._status = "Layout cleared.";
            }, 44f, 100f);


            _lGhostSection = ToolStyle.AddGameSection(block.transform, "Can't be placed", "Show list", () =>
            {
                _ghostsPref = _ghostsOpen ? 0 : 1;
                _sig = 0;
            });
            _lGhostReasons = ToolStyle.AddGameText(_lGhostSection.Content, "");
            _lGhost = ToolStyle.AddGameText(_lGhostSection.Content, "", NativeUi.Warn, 17f);
        }

        private void RefreshLayoutPage()
        {
            var busy = _w.Busy;
            _lCopy.SetInteractable(!busy);
            _lPaste.SetInteractable(!busy);

            var plan = _w._plan;
            _lBlock.SetActive(plan != null);
            if (plan == null) return;

            var items = _w._target != null ? _w._target.Count : 0;
            var steps = plan.Steps.Count;
            var ghosts = plan.Ghosts.Count;

            _lPlan.Title.text = _w.LayoutTitle();
            _lSub.text = $"{items} item{(items == 1 ? "" : "s")} in the layout. " +
                         (steps > 0 ? "Review the changes below, then apply." : "Your inventory already matches it.");

            _lStatPlace.text = plan.AlreadyCorrect.ToString("N0");
            _lStatSwaps.text = steps.ToString("N0");
            _lStatSwaps.color = steps > 0 ? NativeUi.Accent : NativeUi.TextMain;
            _lStatGhosts.text = ghosts.ToString("N0");
            _lStatGhosts.color = ghosts > 0 ? NativeUi.Warn : NativeUi.TextMain;

            _lOverflow.gameObject.SetActive(plan.Overflow > 0);
            if (plan.Overflow > 0)
                _lOverflow.text = $"{plan.Overflow} extra item(s) have no free slot after the layout and will stay inside it.";

            var warning = _w.SpaceWarning();
            _lWarnBox.SetActive(warning != null);
            if (warning != null) _lWarn.text = warning;
            _lFit.SetActive(warning != null && _w.BeyondCount() > 0);
            _lFit.SetInteractable(!busy);

            var leave = _w._leaveOthers;
            _lLeave.SetLabel(leave ? "Mode:  Only move the layout's items" : "Mode:  Match the layout exactly");
            _lLeave.Image.color = leave ? NativeUi.Accent : NativeUi.ButtonBg;
            _lLeave.Label.color = leave ? ToolStyle.DarkText : Color.white;
            _lLeave.SetInteractable(!busy);
            _lLeaveDesc.text = leave
                ? "Items that aren't in the layout stay where they are, and gaps in the layout don't clear any slots. Click to match the layout exactly instead."
                : "Your inventory is rearranged to match the layout exactly, empty gaps included. Click to only move the layout's items instead.";

            _lApply.SetLabel(steps > 0 ? $"Apply  ({steps} {LayoutWindow.Plural(steps, "swap", "swaps")})" : "Nothing to change");
            _lApply.SetInteractable(!busy && steps > 0);
            _lRecheck.SetInteractable(!busy);
            _lClear.SetInteractable(!busy);

            if (!ReferenceEquals(_ghostPlan, plan)) { _ghostPlan = plan; _ghostsPref = -1; }
            _lGhostSection.Box.SetActive(ghosts > 0);
            if (ghosts == 0) return;

            _ghostsOpen = _ghostsPref == 1 || (_ghostsPref == -1 && ghosts <= 6);

            var notOwned = plan.Count(LayoutOps.ReasonNotOwned);
            var noPh = plan.Count(LayoutOps.ReasonNoPlaceholder);
            var locked = plan.Count(LayoutOps.ReasonLocked);
            var reasons = new List<string>();
            if (notOwned > 0) reasons.Add($"{notOwned} not owned");
            if (noPh > 0) reasons.Add($"{noPh} placeholder{(noPh == 1 ? "" : "s")} you don't have");
            if (locked > 0) reasons.Add($"{locked} in locked slots");

            _lGhostSection.Title.text = $"Can't be placed  ({ghosts})";
            _lGhostSection.Action.SetLabel(_ghostsOpen ? "Hide list" : "Show list");
            _lGhostReasons.gameObject.SetActive(reasons.Count > 0);
            if (reasons.Count > 0) _lGhostReasons.text = string.Join(",  ", reasons);

            _lGhost.gameObject.SetActive(_ghostsOpen);
            if (!_ghostsOpen) return;

            var g = new StringBuilder();
            var shown = Mathf.Min(LayoutWindow.MaxGhostRows, ghosts);
            for (var i = 0; i < shown; i++)
            {
                var gs = plan.Ghosts[i];
                g.Append($"Slot {gs.Slot + 1}: {gs.Name}{(gs.Placeholder ? " (placeholder)" : "")} - {gs.Reason}\n");
            }
            if (ghosts > shown) g.Append($"...and {ghosts - shown} more");
            _lGhost.text = g.ToString().TrimEnd('\n');
        }


        private void BuildEditorPage(Transform p)
        {
            ToolStyle.AddGameHeading(p, "Layout editor");

            _eEmpty = NativeUi.New("Empty", p);
            NativeUi.Vertical(_eEmpty, 8f);
            Body(_eEmpty.transform, "Nothing loaded yet. Paste a layout, load a saved one, or start from your current inventory.");
            _eStart = NativeUi.Button(_eEmpty.transform, "Start from my current inventory", () => _w.StartFromInventory(), 40f);

            _eBlock = NativeUi.New("Editor", p);
            NativeUi.Vertical(_eBlock, 8f);

            _eHint = NativeUi.Text(_eBlock.transform, "", 17f, NativeUi.TextMain, TextAlignmentOptions.TopLeft);
            NativeUi.Height(_eHint.gameObject, 70f);

            _eWarn = Body(_eBlock.transform, "", NativeUi.Warn);
            _eFit = NativeUi.Button(_eBlock.transform, "Fit to my space (move them into free slots)", () => _w.FitToSpace(), 38f);

            var row = Row(_eBlock.transform, 38f);
            _eAdd = NativeUi.Button(row, "Add item...", () => _w.TogglePicker(), 38f);
            _eClearSlot = NativeUi.Button(row, "Clear slot", () =>
            {
                if (_w._targetBySlot.Remove(_w._sel)) { _w._sel = -1; _w.EditedLayout(); }
            }, 38f, 120f);
            _eDeselect = NativeUi.Button(row, "Deselect", () => { _w._sel = -1; _w._armedItem = 0; _w.Version++; }, 38f, 120f);

            // item picker
            _ePicker = NativeUi.New("Picker", _eBlock.transform);
            NativeUi.Vertical(_ePicker, 6f);
            Body(_ePicker.transform, "Items in your inventory - pick one, then click the slot to put it in:", NativeUi.TextMain);
            _eFilter = InputField(_ePicker.transform, 2);
            _eFilter.Label.alignment = TextAlignmentOptions.MidlineLeft;
            NativeUi.BuildScroll(_ePicker.transform, out var pickScroll, out _, out _pickContent);
            var pickElement = pickScroll.gameObject.AddComponent<LayoutElement>();
            pickElement.preferredHeight = 210f;
            pickElement.minHeight = 210f;
            pickElement.flexibleWidth = 1f;
            _ePicker.SetActive(false);

            _eHover = NativeUi.Text(_eBlock.transform, "Hover a slot to see what it is.", 17f, NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
            _eHover.enableWordWrapping = false;
            _eHover.overflowMode = TextOverflowModes.Ellipsis;
            NativeUi.Height(_eHover.gameObject, 32f);

            var gridGo = NativeUi.New("Grid", _eBlock.transform);
            _grid = gridGo.GetComponent<RectTransform>();
            _grid.pivot = new Vector2(0f, 1f);
            var gridElement = gridGo.AddComponent<LayoutElement>();
            gridElement.flexibleWidth = 1f;
            gridElement.minHeight = gridElement.preferredHeight = CellH * 8f;

            var hover = NativeUi.New("Hover", gridGo.transform);
            _hoverBox = hover.GetComponent<RectTransform>();
            NativeUi.Rounded(hover, new Color(1f, 1f, 1f, 0.2f), 6f);
            NativeUi.GetOrAdd<LayoutElement>(hover).ignoreLayout = true;
            hover.SetActive(false);
        }

        private sealed class Cell
        {
            public GameObject Go;
            public ProceduralImage Bg;
            public Image Icon;
            public TextMeshProUGUI Label;
            public int Item = -2;
            public int Kind = -1;
            public Sprite Sprite;
        }

        private static void PlaceCell(RectTransform rt, int slot)
        {
            var c = slot % Cols;
            var r = slot / Cols;
            rt.anchorMin = new Vector2(c / (float)Cols, 1f);
            rt.anchorMax = new Vector2((c + 1) / (float)Cols, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(-4f, CellH - 4f);
            rt.anchoredPosition = new Vector2(0f, -(r * CellH + 2f));
        }

        private void CreateCell(int slot)
        {
            var go = NativeUi.New("Cell" + slot, _grid);
            NativeUi.GetOrAdd<LayoutElement>(go).ignoreLayout = true;
            PlaceCell(go.GetComponent<RectTransform>(), slot);
            var bg = NativeUi.Rounded(go, NativeUi.RowBg, 6f);

            var iconGo = NativeUi.New("Icon", go.transform);
            var iconRt = iconGo.GetComponent<RectTransform>();
            NativeUi.Stretch(iconRt);
            iconRt.offsetMin = new Vector2(5f, 4f);
            iconRt.offsetMax = new Vector2(-5f, -4f);
            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            iconGo.SetActive(false);

            _cells.Add(new Cell { Go = go, Bg = bg, Icon = icon });
        }

        private static Color KindColor(int kind)
        {
            switch (kind)
            {
                case 1: return NativeUi.ButtonBg;
                case 2: return NativeUi.Amber;
                case 3: return NativeUi.Grey;
                case 4: return NativeUi.Accent;
                default: return NativeUi.RowBg;
            }
        }

        private void RefreshEditorPage()
        {
            var hasTarget = _w._target != null;
            _eEmpty.SetActive(!hasTarget);
            _eBlock.SetActive(hasTarget);
            if (!hasTarget) return;

            _eHint.text = _w.LayoutTitle() + " - " + _w.EditorHint();

            var warning = _w.SpaceWarning();
            _eWarn.gameObject.SetActive(warning != null);
            if (warning != null) _eWarn.text = warning;
            _eFit.SetActive(warning != null && _w.BeyondCount() > 0);
            _eFit.SetInteractable(!_w.Busy);

            _eAdd.SetLabel(_w._pickerOpen ? "Close item list" : "Add item...");
            _eClearSlot.SetInteractable(_w._sel >= 0);
            _eDeselect.SetInteractable(_w._sel >= 0 || _w._armedItem != 0);

            _ePicker.SetActive(_w._pickerOpen);
            if (_w._pickerOpen) RebuildPicker();

            RefreshGrid();
        }

        private void RebuildPicker()
        {
            for (var i = _pickContent.childCount - 1; i >= 0; i--)
            {
                var child = _pickContent.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            var filter = (_w._pickFilter ?? "").Trim();
            var shown = 0;
            for (var i = 0; i < _w._pickIds.Count && shown < 80; i++)
            {
                if (filter.Length > 0 && _w._pickNames[i].IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown++;
                var inLayout = false;
                foreach (var kv in _w._targetBySlot) if (kv.Value.ItemId == _w._pickIds[i]) { inLayout = true; break; }
                var label = _w._pickNames[i] + (_w._pickPh[i] ? " (placeholder)" : "") + (inLayout ? "  - already in layout, will move" : "");
                var index = i;
                var button = NativeUi.Button(_pickContent, label, () =>
                {
                    _w._armedItem = _w._pickIds[index];
                    _w._armedPlaceholder = _w._pickPh[index];
                    _w._sel = -1;
                    _w._pickerOpen = false;
                    _w.Version++;
                }, 32f);
                button.Label.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (shown == 0) Body(_pickContent, "No matching items.");
        }

        private void RefreshGrid()
        {
            var n = Mathf.Max(Cols, LayoutOps.UsableCount());
            var rows = Mathf.CeilToInt(n / (float)Cols);
            var element = _grid.GetComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = rows * CellH;

            _iconsPending = false;
            var count = Mathf.Min(n, _cells.Count);
            for (var slot = 0; slot < count; slot++) UpdateCell(slot);
            for (var slot = n; slot < _cells.Count; slot++) if (_cells[slot].Go.activeSelf) _cells[slot].Go.SetActive(false);
        }

        private void UpdateCell(int slot)
        {
            var cell = _cells[slot];
            if (!cell.Go.activeSelf) cell.Go.SetActive(true);

            var has = _w._targetBySlot.TryGetValue(slot, out var e);
            var kind = 0;
            if (_w._sel == slot) kind = 4;
            else if (has) kind = _w._ghostSlots.Contains(slot) ? 2 : (e.Placeholder ? 3 : 1);
            var item = has ? e.ItemId : -1;

            Sprite sprite = null;
            if (has)
            {
                sprite = Icons.Get(item);
                if (sprite == null && Icons.IsPending(item)) _iconsPending = true;
            }

            if (cell.Kind == kind && cell.Item == item && cell.Sprite == sprite) return;
            cell.Kind = kind;
            cell.Item = item;
            cell.Sprite = sprite;

            cell.Bg.color = KindColor(kind);

            var showIcon = has && sprite != null;
            if (cell.Icon.gameObject.activeSelf != showIcon) cell.Icon.gameObject.SetActive(showIcon);
            if (showIcon)
            {
                cell.Icon.sprite = sprite;
                cell.Icon.color = e.Placeholder ? new Color(0.7f, 0.78f, 0.85f, 0.5f) : Color.white;
            }

            var needLabel = has && !showIcon;
            if (needLabel && cell.Label == null)
            {
                cell.Label = NativeUi.Text(cell.Go.transform, "", 12f, Color.white, TextAlignmentOptions.Center);
                cell.Label.enableWordWrapping = true;
                cell.Label.overflowMode = TextOverflowModes.Ellipsis;
                NativeUi.Stretch(cell.Label.rectTransform);
                cell.Label.rectTransform.offsetMin = new Vector2(3f, 2f);
                cell.Label.rectTransform.offsetMax = new Vector2(-3f, -2f);
            }
            if (cell.Label != null)
            {
                if (cell.Label.gameObject.activeSelf != needLabel) cell.Label.gameObject.SetActive(needLabel);
                if (needLabel)
                {
                    cell.Label.text = LabelFor(e);
                    cell.Label.color = kind == 4 ? new Color32(8, 38, 46, 255) : (e.Placeholder ? new Color32(205, 215, 220, 255) : Color.white);
                    cell.Label.fontStyle = e.Placeholder ? FontStyles.Italic : FontStyles.Normal;
                }
            }
        }

        private readonly Dictionary<int, string> _labelCache = new Dictionary<int, string>();

        private string LabelFor(LayoutSlot e)
        {
            var key = e.ItemId * 2 + (e.Placeholder ? 1 : 0);
            if (!_labelCache.TryGetValue(key, out var text))
            {
                var name = LayoutOps.ItemName(e.ItemId);
                if (name.Length > 16) name = name.Substring(0, 15) + "..";
                text = e.Placeholder ? name + "\n(placeholder)" : name;
                _labelCache[key] = text;
            }
            return text;
        }

        private void GrowCells()
        {
            var n = Mathf.Max(Cols, LayoutOps.UsableCount());
            if (_cells.Count >= n) return;
            var target = Mathf.Min(n, _cells.Count + Cols * 2);
            while (_cells.Count < target) CreateCell(_cells.Count);
            _sig = 0;
        }

        private void EditorPointer()
        {
            if (_w._tab != 1 || _w._target == null || _w._popupText != null || !_eBlock.activeInHierarchy) { SetHover(-1); return; }

            var n = Mathf.Max(Cols, LayoutOps.UsableCount());
            var mouse = (Vector2)Input.mousePosition;
            var slot = -1;
            if (RectTransformUtility.RectangleContainsScreenPoint(_viewport, mouse, null) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_grid, mouse, null, out var local))
            {
                var rect = _grid.rect;
                var x = local.x - rect.xMin;
                var y = rect.yMax - local.y;
                if (x >= 0f && x < rect.width && y >= 0f)
                {
                    var c = Mathf.FloorToInt(x / (rect.width / Cols));
                    var r = Mathf.FloorToInt(y / CellH);
                    var s = r * Cols + c;
                    if (c >= 0 && c < Cols && s >= 0 && s < n && s < _cells.Count) slot = s;
                }
            }

            SetHover(slot);
            if (slot < 0) return;

            if (Input.GetMouseButtonDown(0)) { _w.HandleCell(slot); }
            else if (Input.GetMouseButtonDown(1))
            {
                if (_w._targetBySlot.Remove(slot))
                {
                    if (_w._sel == slot) _w._sel = -1;
                    _w.EditedLayout();
                }
            }
        }

        private void SetHover(int slot)
        {
            if (slot == _hoverSlot) return;
            _hoverSlot = slot;
            if (slot < 0) { _hoverBox.gameObject.SetActive(false); return; }

            PlaceCell(_hoverBox, slot);
            _hoverBox.gameObject.SetActive(true);
            _hoverBox.SetAsLastSibling();

            var has = _w._targetBySlot.TryGetValue(slot, out var e);
            var ghost = has && _w._ghostSlots.Contains(slot);
            _eHover.text = has
                ? $"Slot {slot + 1}: {LayoutOps.ItemName(e.ItemId)}{(e.Placeholder ? " (placeholder)" : "")}{(ghost ? " - not in your inventory" : "")}"
                : $"Slot {slot + 1}: empty";
        }


        private void BuildSavedPage(Transform p)
        {
            var save = ToolStyle.AddGameSection(p, "Save a layout");
            ToolStyle.AddGameText(save.Content, "Kept permanently in BepInEx/plugins/IdleX/inventory-layout/saved. They work on any character.");
            ToolStyle.AddGameText(save.Content, "Name", NativeUi.TextMain, 19f);
            _sName = InputField(save.Content, 1);
            _sName.Label.alignment = TextAlignmentOptions.MidlineLeft;

            var row = Row(save.Content, 44f);
            _sSaveLoaded = NativeUi.Button(row, "Save loaded layout", () => _w.SaveLayout(false), 44f);
            _sSaveMine = NativeUi.Button(row, "Save my inventory", () => _w.SaveLayout(true), 44f);

            var mine = ToolStyle.AddGameSection(p, "Your layouts");
            _sCount = mine.Title;
            _sEmpty = ToolStyle.AddGameText(mine.Content, "Nothing saved yet.");
            var list = NativeUi.New("List", mine.Content);
            _sList = list.GetComponent<RectTransform>();
            NativeUi.Vertical(list, 6f);
        }

        private void RefreshSavedPage()
        {
            if (_w._saved == null) _w._saved = LayoutStore.LoadAll();
            var busy = _w.Busy;
            _sSaveLoaded.SetInteractable(_w._target != null && !busy);
            _sSaveMine.SetInteractable(!busy);

            _sCount.text = $"Your layouts  ({_w._saved.Count})";
            _sEmpty.gameObject.SetActive(_w._saved.Count == 0);

            for (var i = _sList.childCount - 1; i >= 0; i--)
            {
                var child = _sList.GetChild(i);
                child.SetParent(null, false);
                Object.Destroy(child.gameObject);
            }

            foreach (var saved in _w._saved)
            {
                var sl = saved;
                var rowGo = NativeUi.New("Saved", _sList);
                NativeUi.Rounded(rowGo, ToolStyle.GameBand, 5f);
                var rowLayout = NativeUi.Horizontal(rowGo, 8f);
                rowLayout.padding = new RectOffset(12, 6, 4, 4);
                NativeUi.Height(rowGo, 52f);
                var row = rowGo.transform;
                var label = NativeUi.Text(row, $"{sl.Name}  ({sl.Count} items)", 19f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                NativeUi.GetOrAdd<LayoutElement>(label.gameObject).flexibleWidth = 1f;

                var load = NativeUi.Button(row, "Load", () => _w.LoadSaved(sl), 40f, 80f);
                load.SetInteractable(!busy);
                NativeUi.Button(row, "Copy", () =>
                {
                    GUIUtility.systemCopyBuffer = sl.Code;
                    _w._status = $"Copied \"{sl.Name}\" to the clipboard.";
                    _w.Log(_w._status);
                }, 40f, 80f);
                var delete = NativeUi.Button(row, "X", () =>
                {
                    _w.ShowPopup("Delete saved layout?", $"\"{sl.Name}\" will be deleted permanently.", () =>
                    {
                        LayoutStore.Delete(sl);
                        _w._saved = LayoutStore.LoadAll();
                        _w.Log($"Deleted \"{sl.Name}\".");
                        _w.Version++;
                    }, "Delete");
                }, 40f, 44f);
                delete.Image.color = ToolStyle.CloseRed;
            }
        }


        private void BuildLogPage(Transform p)
        {
            var section = ToolStyle.AddGameSection(p, "Log", "Clear log", () => { _w._log.Clear(); });
            _logClear = section.Action;
            _logText = ToolStyle.AddGameText(section.Content, "(nothing yet)", NativeUi.TextMain, 17f);
        }

        private void RefreshLogPage()
        {
            _logClear.SetActive(_w._log.Count > 0);
            if (_w._log.Count == 0) { _logText.text = "(nothing yet)"; return; }
            var sb = new StringBuilder();
            for (var i = _w._log.Count - 1; i >= 0; i--) sb.Append(_w._log[i]).Append('\n');
            _logText.text = sb.ToString().TrimEnd('\n');
        }


        private void BuildPopup()
        {
            _popup = NativeUi.New("Popup", _root.transform);
            var dim = _popup.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;
            NativeUi.Stretch(_popup.GetComponent<RectTransform>());

            var panel = NativeUi.New("Panel", _popup.transform);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(520f, 100f);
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
            _popupBody = Body(_popupContent, "", NativeUi.TextMain);

            var buttons = Row(panel.transform, 40f);
            _popupConfirm = NativeUi.Button(buttons, "Apply", () =>
            {
                var go = _w._popupConfirm;
                _w.ClosePopup();
                go?.Invoke();
            }, 40f);
            _popupCancel = NativeUi.Button(buttons, "Cancel", () => _w.ClosePopup(), 40f);
            _popupOk = NativeUi.Button(buttons, "OK", () => _w.ClosePopup(), 40f);
            _popup.SetActive(false);
        }

        private void RefreshPopup()
        {
            var open = _w._popupText != null;
            if (_popup.activeSelf != open) _popup.SetActive(open);
            if (!open) { _shownPopupText = null; return; }

            if (_shownPopupText != _w._popupText)
            {
                _shownPopupText = _w._popupText;
                _popupTitle.text = _w._popupTitle ?? "";
                _popupBody.text = _w._popupText;
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_popupContent);
                _popupScrollElement.preferredHeight = Mathf.Clamp(LayoutUtility.GetPreferredHeight(_popupContent) + 4f, 60f, 360f);
            }

            var confirm = _w._popupConfirm != null;
            _popupConfirm.SetActive(confirm);
            _popupCancel.SetActive(confirm);
            _popupOk.SetActive(!confirm);
            if (confirm) _popupConfirm.SetLabel(_w._popupConfirmLabel ?? "Apply");
        }


        public void Tick()
        {
            if (_root == null) Build();
            if (_root == null) return;

            KeepOnScreen();
            GrowCells();

            var sig = Signature();
            if (sig != _sig || Time.unscaledTime >= _nextPoll || _iconsPending)
            {
                _sig = sig;
                _nextPoll = Time.unscaledTime + 1f;
                Refresh();
            }

            UpdateInputs();
            UpdateProgress();
            EditorPointer();
        }

        private long Signature()
        {
            unchecked
            {
                long h = 17;
                h = h * 31 + _w._tab;
                h = h * 31 + _w._sel;
                h = h * 31 + _w._armedItem;
                h = h * 31 + (_w._pickerOpen ? 1 : 0);
                h = h * 31 + (_w._leaveOthers ? 1 : 0);
                h = h * 31 + (_w._showIcons ? 1 : 0);
                h = h * 31 + (_w.Busy ? 1 : 0);
                h = h * 31 + _w.Version;
                h = h * 31 + (_w._plan != null ? _w._plan.Steps.Count + 1000 * _w._plan.Ghosts.Count : -1);
                h = h * 31 + (_w._target != null ? _w._target.Count : -1);
                h = h * 31 + (_w._saved != null ? _w._saved.Count : -1);
                h = h * 31 + _w._log.Count;
                h = h * 31 + (_w._pickFilter != null ? _w._pickFilter.GetHashCode() : 0);
                h = h * 31 + (_w._popupText != null ? _w._popupText.GetHashCode() : 0);
                h = h * 31 + (_w._status != null ? _w._status.GetHashCode() : 0);
                return h;
            }
        }

        private void Refresh()
        {
            var tab = Mathf.Clamp(_w._tab, 0, TabCount - 1);
            for (var i = 0; i < TabCount; i++)
            {
                var label = i == 3 && _w._log.Count > 0 ? $"Log ({_w._log.Count})" : TabNames[i];
                _tabButtons[i].SetLabel(label);
                _tabButtons[i].Image.color = i == tab ? NativeUi.Accent : NativeUi.ButtonBg;
                _tabButtons[i].Label.color = i == tab ? new Color32(8, 38, 46, 255) : Color.white;
                if (_pages[i].activeSelf != (i == tab)) _pages[i].SetActive(i == tab);
            }
            if (_lastTab != tab) { _lastTab = tab; _scroll.verticalNormalizedPosition = 1f; }

            _status.text = _w._status ?? "";
            _status.gameObject.SetActive(!_w.Busy);

            switch (tab)
            {
                case 0: RefreshLayoutPage(); break;
                case 1: RefreshEditorPage(); break;
                case 2: RefreshSavedPage(); break;
                default: RefreshLogPage(); break;
            }
            RefreshPopup();
        }

        private void UpdateInputs()
        {
            if (_w._tab == 1 && _ePicker.activeInHierarchy) _eFilter.SetLabel(InputText(_w._pickFilter, 2, "Click here, then type to search"));
            if (_w._tab == 2) _sName.SetLabel(InputText(_w._nameInput, 1, "Click here, then type a name"));
        }

        private string InputText(string value, int id, string placeholder)
        {
            var focused = _w._focus == id;
            value = value ?? "";
            var caret = focused ? (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? "|" : " ") : "";
            return value.Length == 0 && !focused ? placeholder : value + caret;
        }

        private void UpdateProgress()
        {
            var busy = _w.Busy;
            if (_progressBox.activeSelf != busy) { _progressBox.SetActive(busy); _sig = 0; }
            if (!busy) return;

            var done = _w._total - _w._queue.Count;
            var frac = _w._total > 0 ? Mathf.Clamp01((float)done / _w._total) : 0f;
            var secsLeft = Mathf.CeilToInt(_w._queue.Count * LayoutFeature.StepDelay);
            _progressFill.anchorMax = new Vector2(frac, 1f);
            var text = $"Sorting inventory...  {done} / {_w._total}  -  {Mathf.RoundToInt(frac * 100f)}%  -  ~{secsLeft}s left";
            if (_progressText.text != text) _progressText.text = text;
        }

        private void KeepOnScreen()
        {
            var size = _canvasRect.rect.size;
            if (size.x < 10f || size.y < 10f) return;

            var wanted = UiScale.Fit(_desired, new Vector2(MinW, MinH), size);
            var w = wanted.x;
            var h = wanted.y;
            if ((_window.sizeDelta - wanted).sqrMagnitude > 0.01f) _window.sizeDelta = wanted;

            var pos = _window.anchoredPosition;
            var clamped = new Vector2(Mathf.Clamp(pos.x, -size.x / 2f, size.x / 2f - w), Mathf.Clamp(pos.y, -size.y / 2f + h, size.y / 2f));
            if ((pos - clamped).sqrMagnitude > 0.01f) _window.anchoredPosition = clamped;
        }
    }
}
