using System;
using System.Collections.Generic;
using System.Text;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace IdleX.InventoryLayout
{
    /// <summary>Prettyish Layout</summary>
    public class LayoutWindow : MonoBehaviour
    {
        public LayoutWindow(IntPtr ptr) : base(ptr) { }

        private static readonly Color PanelBg  = new Color32(18, 55, 74, 250);
        private static readonly Color RowBg    = new Color32(11, 39, 47, 235);
        private static readonly Color Teal     = new Color32(33, 140, 116, 255);
        private static readonly Color TealHot  = new Color32(42, 170, 141, 255);
        private static readonly Color TealDown = new Color32(24, 108, 89, 255);
        private static readonly Color Accent   = new Color32(51, 217, 178, 255);
        private static readonly Color TextMain = new Color32(235, 243, 245, 255);

        private const int PopupId = 0x1AC1;
        private static readonly string[] TabNames = { "Layout", "Editor", "Saved", "Log" };
        private const int TabLayout = 0, TabEditor = 1, TabSaved = 2, TabLog = 3;

        internal bool _visible;
        internal int Version;
        internal static LayoutWindow Instance;

        internal static void Toggle()
        {
            if (Instance != null && LayoutFeature.Enabled) Instance._visible = !Instance._visible;
        }
        internal int _tab;
        private Rect _windowRect = new Rect(60, 60, 640, 720);
        private Vector2 _prefSize = new Vector2(640f, 720f);
        private bool _sized;
        private bool _resizing;
        private Vector2 _resizeStartMouse, _resizeStartSize;
        private const float ScreenMargin = 16f, MinW = 420f, MinH = 360f, GripSize = 22f;
        private Vector2 _scroll, _popupScroll;
        private readonly ClickBlocker _blocker = new ClickBlocker();

        private LayoutPanel _panel;
        private bool _nativeFailed;
        private bool UseNative => !_nativeFailed && LayoutFeature.NativeUi;

        // layout state
        internal string _owner;
        internal int _targetCapacity;
        internal List<LayoutSlot> _target;
        internal LayoutPlan _plan;
        internal string _status = "Copy your layout, or paste someone else's.";
        internal readonly List<string> _log = new List<string>();

        // apply state
        internal readonly Queue<LayoutStep> _queue = new Queue<LayoutStep>();
        private int _waitTicks;
        private float _nextStep;
        internal int _total, _failed;
        internal bool Busy => _queue.Count > 0;

        // layout editing (the "fake inventory")
        internal readonly Dictionary<int, LayoutSlot> _targetBySlot = new Dictionary<int, LayoutSlot>();
        internal readonly HashSet<int> _ghostSlots = new HashSet<int>();
        internal bool _leaveOthers;
        internal int _sel = -1;
        internal int _armedItem;
        internal bool _armedPlaceholder;
        internal bool _pickerOpen;
        internal string _pickFilter = "";
        internal int _focus;
        private readonly bool[] _tabFault = new bool[4];
        private Vector2 _pickScroll;
        internal readonly List<int> _pickIds = new List<int>();
        internal readonly List<string> _pickNames = new List<string>();
        internal readonly List<bool> _pickPh = new List<bool>();
        internal const int GridCols = 8;
        private const float CellH = 46f;
        internal bool _showIcons;
        private string _hoverText = "";
        private Texture2D _tOk, _tGhost, _tPh, _tEmpty, _tSel;

        // saved layouts
        internal List<SavedLayout> _saved;
        internal string _nameInput = "";

        // popup
        internal string _popupTitle, _popupText, _popupConfirmLabel = "Apply";
        internal Action _popupConfirm;
        private float _popupScrollHeight = 120f;
        private float _popupWidth = 480f;

        // styles
        private Texture2D _bgTex, _rowTex, _btnTex, _btnHotTex, _btnDownTex, _popupTex, _fillTex;
        private GUIStyle _cellText, _inputStyle, _inputFocusStyle, _cellOk, _cellGhost, _cellPh, _cellEmpty, _cellSel, _closeStyle, _windowStyle, _popupStyle, _headerStyle, _bodyStyle, _buttonStyle, _tabStyle, _tabActiveStyle, _missingStyle, _barTextStyle;

        private static Texture2D Solid(Color c) => IdleX.Menu.GameSkin.Rounded(c);

        private void EnsureStyles()
        {
            if (_bgTex != null) return;

            _bgTex = Solid(PanelBg); _rowTex = Solid(RowBg); _btnTex = Solid(Teal);
            _btnHotTex = Solid(TealHot); _btnDownTex = Solid(TealDown); _fillTex = Solid(Accent);

            _windowStyle = new GUIStyle(GUI.skin.window) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, padding = new RectOffset(14, 14, 36, 26) };
            foreach (var st in new[] { _windowStyle.normal, _windowStyle.onNormal, _windowStyle.focused, _windowStyle.onFocused })
            { st.background = _bgTex; st.textColor = TextMain; }

            _popupTex = Solid(new Color32(26, 78, 100, 255));
            _popupStyle = new GUIStyle(_windowStyle);
            foreach (var st in new[] { _popupStyle.normal, _popupStyle.onNormal, _popupStyle.focused, _popupStyle.onFocused })
            { st.background = _popupTex; st.textColor = Accent; }

            _headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 21, padding = new RectOffset(4, 4, 6, 4) };
            _headerStyle.normal.textColor = TextMain;

            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, padding = new RectOffset(12, 12, 8, 8) };
            _bodyStyle.normal.textColor = TextMain;
            _bodyStyle.normal.background = _rowTex;

            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(10, 10, 10, 10), border = new RectOffset(0, 0, 0, 0) };
            foreach (var st in new[] { _buttonStyle.normal, _buttonStyle.onNormal, _buttonStyle.focused, _buttonStyle.onFocused })
            { st.background = _btnTex; st.textColor = Color.white; }
            foreach (var st in new[] { _buttonStyle.hover, _buttonStyle.onHover })
            { st.background = _btnHotTex; st.textColor = Color.white; }
            foreach (var st in new[] { _buttonStyle.active, _buttonStyle.onActive })
            { st.background = _btnDownTex; st.textColor = Color.white; }

            _tabStyle = new GUIStyle(_buttonStyle) { fontSize = 17 };
            foreach (var st in new[] { _tabStyle.normal, _tabStyle.onNormal, _tabStyle.focused, _tabStyle.onFocused })
            { st.background = _rowTex; st.textColor = TextMain; }
            foreach (var st in new[] { _tabStyle.hover, _tabStyle.onHover })
            { st.background = _btnDownTex; st.textColor = Color.white; }
            foreach (var st in new[] { _tabStyle.active, _tabStyle.onActive })
            { st.background = _btnTex; st.textColor = Color.white; }

            _tabActiveStyle = new GUIStyle(_tabStyle) { fontStyle = FontStyle.Bold };
            foreach (var st in new[] { _tabActiveStyle.normal, _tabActiveStyle.onNormal, _tabActiveStyle.focused, _tabActiveStyle.onFocused,
                                       _tabActiveStyle.hover, _tabActiveStyle.onHover, _tabActiveStyle.active, _tabActiveStyle.onActive })
            { st.background = _btnTex; st.textColor = Color.white; }

            _missingStyle = new GUIStyle(_bodyStyle);
            foreach (var st in new[] { _missingStyle.normal, _missingStyle.hover, _missingStyle.active, _missingStyle.focused })
                st.textColor = new Color(1f, 0.72f, 0.3f);

            _closeStyle = new GUIStyle(_buttonStyle) { fontSize = 18, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 2) };
            foreach (var st in new[] { _closeStyle.normal, _closeStyle.onNormal, _closeStyle.focused, _closeStyle.onFocused })
            { st.background = _rowTex; st.textColor = TextMain; }
            foreach (var st in new[] { _closeStyle.hover, _closeStyle.onHover })
            { st.background = _btnHotTex; st.textColor = Color.white; }
            foreach (var st in new[] { _closeStyle.active, _closeStyle.onActive })
            { st.background = _btnDownTex; st.textColor = Color.white; }

            var focusTex = Solid(new Color32(14, 56, 70, 255));
            _inputStyle = new GUIStyle(_buttonStyle) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 8, 8) };
            foreach (var st in new[] { _inputStyle.normal, _inputStyle.hover, _inputStyle.active, _inputStyle.focused, _inputStyle.onNormal, _inputStyle.onHover, _inputStyle.onActive, _inputStyle.onFocused })
            { st.background = _rowTex; st.textColor = TextMain; }
            _inputFocusStyle = new GUIStyle(_inputStyle);
            foreach (var st in new[] { _inputFocusStyle.normal, _inputFocusStyle.hover, _inputFocusStyle.active, _inputFocusStyle.focused, _inputFocusStyle.onNormal, _inputFocusStyle.onHover, _inputFocusStyle.onActive, _inputFocusStyle.onFocused })
            { st.background = focusTex; st.textColor = Color.white; }

            _tOk = Solid(Teal); _tGhost = Solid(new Color32(150, 100, 30, 255)); _tPh = Solid(new Color32(70, 92, 104, 255));
            _tEmpty = Solid(RowBg); _tSel = Solid(Accent);
            _cellText = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip, padding = new RectOffset(2, 2, 2, 2) };
            _cellText.normal.textColor = Color.white;

            _cellOk    = MakeCell(Teal, TealHot, Color.white, false);
            _cellGhost = MakeCell(new Color32(150, 100, 30, 255), new Color32(180, 125, 45, 255), Color.white, false);
            _cellPh    = MakeCell(new Color32(70, 92, 104, 255), new Color32(90, 115, 128, 255), new Color32(205, 215, 220, 255), true);
            _cellEmpty = MakeCell(RowBg, new Color32(22, 66, 80, 255), TextMain, false);
            _cellSel   = MakeCell(Accent, Accent, new Color32(8, 38, 46, 255), false);

            _barTextStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _barTextStyle.normal.textColor = TextMain;

            IdleX.Menu.GameSkin.Finish(this);
        }

        private void Update()
        {
            if (Instance == null) Instance = this;
            if (!LayoutFeature.Enabled)
            {
                if (!Busy) _visible = false;
                _blocker.Update(false, _windowRect);
                if (!Busy) return;
            }
            if (!_visible) _focus = 0;
            if (_visible && _focus != 0) HandleTyping();
            if (_visible) FitToScreen();
            _blocker.Update(_visible && !UseNative, _windowRect);
            UpdateNativePanel();

            if (Busy && Time.unscaledTime >= _nextStep && LayoutFeature.OneMessage)
            {
                try
                {
                    if (!LayoutOps.DoAll(new List<LayoutStep>(_queue), out var why))
                    {
                        Log("Stopped: " + why);
                        _failed = _queue.Count;
                        _queue.Clear();
                        FinishApply(true, "Inventory changed - press Re-check, then Apply again.");
                        return;
                    }
                    _queue.Clear();
                    FinishApply();
                }
                catch (Exception ex) { Log("Sort failed: " + ex.Message); _failed = _queue.Count; _queue.Clear(); FinishApply(true, "Stopped after an error (see Log)."); }
            }
            else if (Busy && Time.unscaledTime >= _nextStep)
            {
                _nextStep = Time.unscaledTime + LayoutFeature.StepDelay;
                try
                {
                    var st = _queue.Peek();
                    var res = LayoutOps.DoStep(st, _waitTicks >= 10, out var note);
                    if (res == LayoutOps.StepResult.Sent) { _queue.Dequeue(); _waitTicks = 0; }
                    else if (res == LayoutOps.StepResult.Waiting) { _waitTicks++; }
                    else
                    {
                        Log("Stopped: " + note);
                        _failed = _queue.Count;
                        _queue.Clear();
                        FinishApply(true, "Inventory changed while sorting - press Re-check, then Apply again.");
                        return;
                    }
                }
                catch (Exception ex) { Log("Move failed: " + ex.Message); _failed = _queue.Count; _queue.Clear(); FinishApply(true, "Stopped after an error (see Log)."); return; }

                if (!Busy) FinishApply();
            }
        }

        private void UpdateNativePanel()
        {
            if (!UseNative)
            {
                if (_panel != null) _panel.SetVisible(false);
                return;
            }

            try
            {
                if (_panel == null) _panel = new LayoutPanel(this);
                _panel.SetVisible(_visible);
                if (_visible) _panel.Tick();
            }
            catch (Exception e)
            {
                _nativeFailed = true;
                Plugin.Logger.LogWarning("[Layout] The native window failed (" + e + "); using the simple window instead.");
                if (_panel != null) { try { _panel.Destroy(); } catch (Exception) { } _panel = null; }
            }
        }

        private void HandleTyping()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { _focus = 0; return; }
            var typed = Input.inputString;
            if (string.IsNullOrEmpty(typed)) return;

            var id = _focus;
            var cur = (id == 1 ? _nameInput : _pickFilter) ?? "";
            var max = id == 1 ? 40 : 30;
            foreach (var c in typed)
            {
                if (c == '\b') { if (cur.Length > 0) cur = cur.Substring(0, cur.Length - 1); }
                else if (c == '\n' || c == '\r') { _focus = 0; break; }
                else if (!char.IsControl(c) && cur.Length < max) cur += c;
            }
            if (id == 1) _nameInput = cur; else _pickFilter = cur;
        }

        private void DrawInput(int id, string value, string placeholder)
        {
            var focused = _focus == id;
            value = value ?? "";
            var caret = focused ? (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? "|" : " ") : "";
            var text = value.Length == 0 && !focused ? placeholder : value + caret;
            if (GUILayout.Button(text, focused ? _inputFocusStyle : _inputStyle, GUILayout.Height(38))) _focus = focused ? 0 : id;
        }

        private void FitToScreen()
        {
            var sw = Screen.width; var sh = Screen.height;
            var maxW = Mathf.Max(200f, sw - ScreenMargin * 2f);
            var maxH = Mathf.Max(200f, sh - ScreenMargin * 2f);

            if (!_sized)
            {
                _sized = true;
                _showIcons = LayoutFeature.EnableIcons || UseNative;   // the native window draws icons as normal sprites
                _prefSize = new Vector2(Mathf.Min(640f, sw * 0.9f), Mathf.Min(720f, sh * 0.9f));
                _windowRect = new Rect((sw - _prefSize.x) / 2f, (sh - _prefSize.y) / 2f, _prefSize.x, _prefSize.y);
            }

            if (_resizing)
            {
                if (!Input.GetMouseButton(0)) _resizing = false;
                else
                {
                    var d = (Vector2)Input.mousePosition - _resizeStartMouse;   // screen y points up, window y points down
                    _prefSize = new Vector2(_resizeStartSize.x + d.x, _resizeStartSize.y - d.y);
                }
            }

            var minW = Mathf.Min(MinW, maxW); var minH = Mathf.Min(MinH, maxH);
            _prefSize.x = Mathf.Max(minW, _prefSize.x);
            _prefSize.y = Mathf.Max(minH, _prefSize.y);

            var w = Mathf.Min(_prefSize.x, maxW);
            var h = Mathf.Min(_prefSize.y, maxH);
            var x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, sw - w));
            var y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, sh - h));
            _windowRect = new Rect(x, y, w, h);
        }

        private void DrawGrip()
        {
            var r = new Rect(_windowRect.width - GripSize - 4f, _windowRect.height - GripSize - 4f, GripSize, GripSize);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _resizing || r.Contains(Event.current.mousePosition) ? 0.95f : 0.45f);
            for (var c = 0; c < 3; c++)
                for (var row = 0; row + c < 3; row++)
                    GUI.DrawTexture(new Rect(r.xMax - 5f - c * 6f, r.yMax - 5f - row * 6f, 3f, 3f), _fillTex);
            GUI.color = old;

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                _resizing = true;
                _resizeStartMouse = Input.mousePosition;
                _resizeStartSize = new Vector2(_windowRect.width, _windowRect.height);
                e.Use();
            }
        }

        private void OnDestroy()
        {
            _blocker.Destroy();
            if (_panel != null) _panel.Destroy();
        }

        private void OnGUI() => IdleX.Menu.GameSkin.Run(DrawGui);

        private void DrawGui()
        {
            if (!_visible || !LayoutFeature.Enabled || UseNative) return;
            EnsureStyles();
            _windowRect = GUI.Window(GetInstanceID(), _windowRect, (GUI.WindowFunction)(Action<int>)DrawWindow, "Inventory Layout", _windowStyle);

            if (_popupText != null)
            {
                var w = Mathf.Min(480f, Mathf.Max(240f, _windowRect.width - 40f));
                _popupWidth = w;
                var textH = _bodyStyle.CalcHeight(new GUIContent(_popupText), w - 28f - 20f);
                var chrome = 36f + 14f + 10f + 40f + 12f;
                var h = Mathf.Clamp(textH + chrome, 170f, _windowRect.height - 80f);
                _popupScrollHeight = h - chrome;
                var r = new Rect(_windowRect.x + (_windowRect.width - w) / 2f, _windowRect.y + 50f, w, h);
                GUI.ModalWindow(PopupId, r, (GUI.WindowFunction)(Action<int>)DrawPopup, _popupTitle, _popupStyle);
            }
        }

        private void DrawWindow(int id)
        {
            DrawTabBar();

            if (Busy) DrawProgress();
            else GUILayout.Label(_status, _bodyStyle);

            GUILayout.Space(6);
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.BeginVertical(GUILayout.Width(_windowRect.width - 28f - 26f));   // window padding + scrollbar
            if (_tabFault[_tab]) DrawFaulted();
            else
            {
                try
                {
                    if (_tab == TabLayout) DrawTabLayout();
                    else if (_tab == TabEditor) DrawTabEditor();
                    else if (_tab == TabSaved) DrawTabSaved();
                    else DrawTabLog();
                }
                catch (Exception ex)
                {
                    _tabFault[_tab] = true;
                    _sel = -1; _armedItem = 0; _pickerOpen = false; _focus = 0;
                    Log($"{TabNames[_tab]} tab error: {ex.GetType().Name}: {ex.Message}");
                }
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();

            if (GUI.Button(new Rect(_windowRect.width - 42f, 5f, 32f, 30f), "X", _closeStyle)) _visible = false;

            DrawGrip();

            GUI.DragWindow();
        }

        private void DrawTabBar()
        {
            GUILayout.BeginHorizontal();
            for (var i = 0; i < TabNames.Length; i++)
            {
                var label = i == TabLog && _log.Count > 0 ? $"Log ({_log.Count})" : TabNames[i];
                if (GUILayout.Button(label, i == _tab ? _tabActiveStyle : _tabStyle, GUILayout.Height(38)))
                {
                    _tab = i;
                    _focus = 0;
                    if (i == TabSaved) _saved = LayoutStore.LoadAll();
                    if (i != TabEditor) { _sel = -1; _armedItem = 0; _pickerOpen = false; }
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        private void DrawProgress()
        {
            var done = _total - _queue.Count;
            var frac = _total > 0 ? Mathf.Clamp01((float)done / _total) : 0f;
            var secsLeft = Mathf.CeilToInt(_queue.Count * LayoutFeature.StepDelay);

            GUILayout.Label("Sorting inventory...", _bodyStyle);
            var r = GUILayoutUtility.GetRect(10f, 34f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, _rowTex);
            if (frac > 0f) GUI.DrawTexture(new Rect(r.x, r.y, r.width * frac, r.height), _fillTex);
            var txt = $"{done} / {_total}  -  {Mathf.RoundToInt(frac * 100f)}%  -  ~{secsLeft}s left";
            var shadow = new Rect(r.x + 1, r.y + 1, r.width, r.height);
            var old = _barTextStyle.normal.textColor;
            _barTextStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(shadow, txt, _barTextStyle);
            _barTextStyle.normal.textColor = old;
            GUI.Label(r, txt, _barTextStyle);

            if (GUILayout.Button("Stop", _buttonStyle, GUILayout.Height(40)))
            {
                _queue.Clear();
                FinishApply(true);
            }
        }

        internal const int MaxGhostRows = 40;

        internal static string Plural(int n, string one, string many) => n == 1 ? one : many;

        internal string LayoutTitle()
        {
            var o = (_owner ?? "").Trim();
            if (o.Length == 0 || o == "me" || o == "unknown") return "Pasted layout";
            return "Layout from " + o;
        }

        private void DrawTabLayout()
        {
            GUILayout.Label("Your layout", _headerStyle);
            GUILayout.BeginHorizontal();
            GUI.enabled = !Busy;
            if (GUILayout.Button("Copy my layout", _buttonStyle, GUILayout.Height(40))) CopyMine();
            if (GUILayout.Button("Paste layout code", _buttonStyle, GUILayout.Height(40))) PasteTheirs();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (_plan == null) return;

            GUILayout.Space(10);
            GUILayout.Label(LayoutTitle(), _headerStyle);
            var notOwned = _plan.Count(LayoutOps.ReasonNotOwned);
            var noPh = _plan.Count(LayoutOps.ReasonNoPlaceholder);
            var locked = _plan.Count(LayoutOps.ReasonLocked);
            var sb = new StringBuilder();
            sb.Append($"Items in layout: {_target.Count}\n");
            sb.Append($"Already in the right slot: {_plan.AlreadyCorrect}\n");
            sb.Append($"Swaps needed: {_plan.Steps.Count}\n");
            sb.Append($"Can't be placed: {_plan.Ghosts.Count}");
            if (_plan.Ghosts.Count > 0)
            {
                var parts = new List<string>();
                if (notOwned > 0) parts.Add($"{notOwned} not owned");
                if (noPh > 0) parts.Add($"{noPh} placeholder{(noPh == 1 ? "" : "s")} you don't have");
                if (locked > 0) parts.Add($"{locked} in locked slots");
                sb.Append("  (" + string.Join(", ", parts) + ")");
            }
            if (_plan.Overflow > 0)
                sb.Append($"\n{_plan.Overflow} extra item(s) have no free slot after the layout and will stay inside it.");
            GUILayout.Label(sb.ToString(), _bodyStyle);
            DrawSpaceWarning();

            GUILayout.Space(6);
            GUI.enabled = !Busy;
            if (GUILayout.Button((_leaveOthers ? "[x] " : "[ ] ") + "Leave my other items where they are", _buttonStyle, GUILayout.Height(36)))
            {
                _leaveOthers = !_leaveOthers;
                Preview();
            }
            GUI.enabled = true;
            GUILayout.Label(_leaveOthers
                ? "Only the items in the layout are moved. Gaps in the layout don't clear anything."
                : "Your inventory is rearranged to match the layout exactly, empty gaps included.", _bodyStyle);

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUI.enabled = !Busy && _plan.Steps.Count > 0;
            var label = _plan.Steps.Count > 0 ? $"Apply layout ({_plan.Steps.Count} {Plural(_plan.Steps.Count, "swap", "swaps")})" : "Nothing to change";
            if (GUILayout.Button(label, _buttonStyle, GUILayout.Height(40))) ConfirmApply();
            GUI.enabled = !Busy;
            if (GUILayout.Button("Re-check", _buttonStyle, GUILayout.Height(40), GUILayout.Width(130)))
            {
                Preview();
                _status = "Re-checked against your current inventory.";
            }
            if (GUILayout.Button("Clear", _buttonStyle, GUILayout.Height(40), GUILayout.Width(100)))
            {
                _plan = null; _target = null; _owner = null;
                _targetCapacity = 0;
                RebuildIndex(); _ghostSlots.Clear();
                _status = "Layout cleared.";
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (_plan != null && _plan.Ghosts.Count > 0)
            {
                GUILayout.Space(10);
                GUILayout.Label("Can't be placed", _headerStyle);
                var shown = Mathf.Min(MaxGhostRows, _plan.Ghosts.Count);
                for (var i = 0; i < shown; i++)
                {
                    var g = _plan.Ghosts[i];
                    GUILayout.Label($"Slot {g.Slot + 1}: {g.Name}{(g.Placeholder ? " (placeholder)" : "")} - {g.Reason}", _missingStyle);
                }
                if (_plan.Ghosts.Count > shown)
                    GUILayout.Label($"...and {_plan.Ghosts.Count - shown} more", _bodyStyle);
            }
        }


        internal void RebuildIndex()
        {
            Version++;
            _targetBySlot.Clear();
            if (_target == null) return;
            foreach (var e in _target) _targetBySlot[e.Slot] = e;
        }

        private void SyncTarget()
        {
            var list = new List<LayoutSlot>(_targetBySlot.Values);
            list.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            _target = list;
        }

        internal void EditedLayout()
        {
            Version++;
            _warnAt = -10f;
            SyncTarget();
            Preview();
            _status = $"Layout edited: {_target.Count} items, {_plan.Steps.Count} swaps needed.";
        }

        internal void StartFromInventory()
        {
            Version++;
            if (!LayoutOps.Read(out var slots, out var err)) { _status = err; Log(err); return; }
            _target = slots; _owner = "My inventory"; _targetCapacity = LayoutOps.UsableCount();
            RebuildIndex();
            Preview();
            _status = $"Started from your inventory: {_target.Count} items. Click slots to rearrange.";
            Log(_status);
        }

        private static string Short(string name, bool placeholder)
        {
            if (name.Length > 16) name = name.Substring(0, 15) + "..";
            return placeholder ? name + "\n(placeholder)" : name;
        }

        internal string EditorHint()
        {
            if (_armedItem != 0) return $"Placing {LayoutOps.ItemName(_armedItem)}: click the slot it should go in.";
            if (_sel >= 0 && _targetBySlot.TryGetValue(_sel, out var cur))
                return $"Slot {_sel + 1}: {LayoutOps.ItemName(cur.ItemId)}. Click another slot to swap or move it there.";
            return DefaultEditorHint;
        }

        private const string DefaultEditorHint =
            "Click a slot to pick it up, then another to swap or move. Right-click clears a slot.\nTeal: you have it. Amber: you don't. Grey: placeholder.";

        internal int BeyondCount()
        {
            var mine = LayoutOps.UsableCount();
            if (mine <= 0 || _targetBySlot.Count == 0) return 0;
            var n = 0;
            foreach (var kv in _targetBySlot) if (kv.Key >= mine) n++;
            return n;
        }

        internal string SpaceWarning()
        {
            var mine = LayoutOps.UsableCount();
            if (mine <= 0 || _target == null) return null;
            var beyond = BeyondCount();
            var smaller = _targetCapacity > mine;
            if (beyond == 0 && !smaller) return null;

            var sb = new StringBuilder();
            if (_targetCapacity > 0) sb.Append($"This layout was made for an inventory of {_targetCapacity} slots; yours has {mine}. ");
            else sb.Append($"Your inventory has {mine} slots. ");
            if (beyond > 0) sb.Append($"{beyond} {Plural(beyond, "item sits", "items sit")} in slots you don't have, so {Plural(beyond, "it", "they")} can't be placed as-is.");
            else sb.Append("Everything in it still fits in your slots.");
            return sb.ToString();
        }

        private string _warnText;
        private int _warnBeyond;
        private float _warnAt = -10f;

        private void DrawSpaceWarning()
        {
            if (Event.current.type == EventType.Layout && Time.unscaledTime - _warnAt > 0.5f)
            {
                _warnText = SpaceWarning();
                _warnBeyond = _warnText == null ? 0 : BeyondCount();
                _warnAt = Time.unscaledTime;
            }

            if (_warnText == null) return;
            GUILayout.Space(4);
            GUILayout.Label(_warnText, _missingStyle);
            if (_warnBeyond > 0)
            {
                GUI.enabled = !Busy;
                if (GUILayout.Button("Fit to my space (move them into free slots)", _buttonStyle, GUILayout.Height(38))) FitToSpace();
                GUI.enabled = true;
            }
        }

        internal void FitToSpace()
        {
            var n = LayoutOps.UsableCount();
            if (n <= 0 || _target == null) return;

            var owned = new HashSet<int>();
            if (LayoutOps.Read(out var mine, out _)) foreach (var m in mine) owned.Add(m.ItemId);

            var over = new List<int>();
            foreach (var kv in _targetBySlot) if (kv.Key >= n) over.Add(kv.Key);
            over.Sort((a, b) =>
            {
                var oa = owned.Contains(_targetBySlot[a].ItemId) ? 0 : 1;
                var ob = owned.Contains(_targetBySlot[b].ItemId) ? 0 : 1;
                return oa != ob ? oa.CompareTo(ob) : a.CompareTo(b);
            });

            int moved = 0, dropped = 0, free = 0;
            foreach (var slot in over)
            {
                var e = _targetBySlot[slot];
                _targetBySlot.Remove(slot);
                while (free < n && _targetBySlot.ContainsKey(free)) free++;
                if (free >= n) { dropped++; continue; }
                _targetBySlot[free] = new LayoutSlot { Slot = free, ItemId = e.ItemId, Placeholder = e.Placeholder };
                moved++;
            }
            _targetCapacity = n;
            EditedLayout();
            _status = $"Fitted to your {n} slots: {moved} moved into free slots" + (dropped > 0 ? $", {dropped} didn't fit and were dropped." : ".");
            Log(_status);
        }

        private void DrawTabEditor()
        {
            GUILayout.Label("Layout editor", _headerStyle);
            if (_target == null)
            {
                GUILayout.Label("Nothing loaded yet. Paste a layout, load a saved one, or start from your current inventory.", _bodyStyle);
                if (GUILayout.Button("Start from my current inventory", _buttonStyle, GUILayout.Height(40))) StartFromInventory();
                return;
            }

            DrawEditorHint();
            DrawSpaceWarning();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_pickerOpen ? "Close item list" : "Add item...", _buttonStyle, GUILayout.Height(36))) TogglePicker();
            if (LayoutFeature.EnableIcons)
            {
                if (GUILayout.Button(_showIcons ? "Icons: on" : "Icons: off", _buttonStyle, GUILayout.Height(36), GUILayout.Width(130)))
                {
                    _showIcons = !_showIcons;
                    Log(_showIcons ? "Editor icons on (experimental)." : "Editor icons off.");
                }
            }
            GUI.enabled = _sel >= 0;
            if (GUILayout.Button("Clear slot", _buttonStyle, GUILayout.Height(36), GUILayout.Width(130)))
            {
                if (_targetBySlot.Remove(_sel)) { _sel = -1; EditedLayout(); }
            }
            GUI.enabled = _sel >= 0 || _armedItem != 0;
            if (GUILayout.Button("Deselect", _buttonStyle, GUILayout.Height(36), GUILayout.Width(130))) { _sel = -1; _armedItem = 0; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (_pickerOpen) DrawPicker();

            GUILayout.Space(6);
            GUILayout.Label(_hoverText.Length > 0 ? _hoverText : "Hover a slot to see what it is.", _bodyStyle, GUILayout.Height(40));
            DrawGrid();
        }

        private float _hintHeight = 40f;

        private void DrawEditorHint()
        {
            var title = LayoutTitle() + " - ";
            if (Event.current.type == EventType.Layout)
            {
                var width = _windowRect.width - 28f - 26f;
                var tallest = _bodyStyle.CalcHeight(new GUIContent(title + DefaultEditorHint), width);
                tallest = Mathf.Max(tallest, _bodyStyle.CalcHeight(new GUIContent(title + EditorHint()), width));
                _hintHeight = tallest;
            }
            GUILayout.Label(title + EditorHint(), _bodyStyle, GUILayout.Height(_hintHeight));
        }

        internal void TogglePicker()
        {
            Version++;
            _pickerOpen = !_pickerOpen;
            if (!_pickerOpen) return;
            _pickFilter = ""; _focus = 0; _pickScroll = Vector2.zero;
            _pickIds.Clear(); _pickNames.Clear(); _pickPh.Clear();
            if (!LayoutOps.Read(out var slots, out var err)) { _status = err; _pickerOpen = false; return; }
            var order = new List<int>();
            for (var i = 0; i < slots.Count; i++) order.Add(i);
            order.Sort((a, b) => string.Compare(LayoutOps.ItemName(slots[a].ItemId), LayoutOps.ItemName(slots[b].ItemId), StringComparison.OrdinalIgnoreCase));
            foreach (var i in order)
            {
                _pickIds.Add(slots[i].ItemId);
                _pickNames.Add(LayoutOps.ItemName(slots[i].ItemId));
                _pickPh.Add(slots[i].Placeholder);
            }
        }

        private void DrawPicker()
        {
            GUILayout.Label("Items in your inventory - pick one, then click the slot to put it in:", _bodyStyle);
            DrawInput(2, _pickFilter, "Click here, then type to search");

            _pickScroll = GUILayout.BeginScrollView(_pickScroll, GUILayout.Height(200));
            var f = (_pickFilter ?? "").Trim();
            var shown = 0;
            for (var i = 0; i < _pickIds.Count && shown < 80; i++)
            {
                if (f.Length > 0 && _pickNames[i].IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown++;
                var inLayout = false;
                foreach (var kv in _targetBySlot) if (kv.Value.ItemId == _pickIds[i]) { inLayout = true; break; }
                var label = _pickNames[i] + (_pickPh[i] ? " (placeholder)" : "") + (inLayout ? "  - already in layout, will move" : "");
                if (GUILayout.Button(label, _tabStyle, GUILayout.Height(32)))
                {
                    _armedItem = _pickIds[i]; _armedPlaceholder = _pickPh[i];
                    _sel = -1; _pickerOpen = false;
                }
            }
            if (shown == 0) GUILayout.Label("No matching items.", _bodyStyle);
            GUILayout.EndScrollView();
        }

        private readonly Dictionary<int, string> _shortCache = new Dictionary<int, string>();

        private string ShortLabel(LayoutSlot e)
        {
            var key = e.ItemId * 2 + (e.Placeholder ? 1 : 0);
            if (!_shortCache.TryGetValue(key, out var text))
            {
                text = Short(LayoutOps.ItemName(e.ItemId), e.Placeholder);
                _shortCache[key] = text;
            }
            return text;
        }

        private void DrawGrid()
        {
            var n = Mathf.Max(GridCols, LayoutOps.UsableCount());
            var contentW = _windowRect.width - 28f - 26f;
            var cw = Mathf.Max(30f, Mathf.Floor(contentW / GridCols) - 4f);
            var rows = Mathf.CeilToInt(n / (float)GridCols);
            var area = GUILayoutUtility.GetRect(cw * GridCols, rows * CellH, GUILayout.Width(cw * GridCols), GUILayout.Height(rows * CellH));
            var ev = Event.current;

            if (ev.type == EventType.Repaint)
            {
                var hovered = SlotAt(area, cw, n, ev.mousePosition);

                var first = Mathf.Max(0, Mathf.FloorToInt((_scroll.y - 4f - area.y) / CellH));
                var last = Mathf.Min(rows - 1, Mathf.CeilToInt((_scroll.y + _windowRect.height - area.y) / CellH));
                for (var r = first; r <= last; r++)
                {
                    for (var c = 0; c < GridCols; c++)
                    {
                        var slot = r * GridCols + c;
                        if (slot >= n) break;
                        DrawCell(slot, new Rect(area.x + c * cw, area.y + r * CellH, cw, CellH), slot == hovered);
                    }
                }
            }
            else if (ev.type == EventType.MouseDown)
            {
                var slot = SlotAt(area, cw, n, ev.mousePosition);
                if (slot >= 0)
                {
                    if (ev.button == 1)
                    {
                        if (_targetBySlot.Remove(slot))
                        {
                            if (_sel == slot) _sel = -1;
                            EditedLayout();
                        }
                    }
                    else HandleCell(slot);
                    ev.Use();
                }
            }
        }

        private static int SlotAt(Rect area, float cw, int n, Vector2 mouse)
        {
            if (!area.Contains(mouse)) return -1;
            var c = Mathf.FloorToInt((mouse.x - area.x) / cw);
            var r = Mathf.FloorToInt((mouse.y - area.y) / CellH);
            if (c < 0 || c >= GridCols || r < 0) return -1;
            var slot = r * GridCols + c;
            return slot < n ? slot : -1;
        }

        private void DrawCell(int slot, Rect rect, bool hovered)
        {
            var has = _targetBySlot.TryGetValue(slot, out var e);
            var ghost = has && _ghostSlots.Contains(slot);

            var cell = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
            Texture2D bg = _tEmpty;
            if (_sel == slot) bg = _tSel;
            else if (has) bg = ghost ? _tGhost : (e.Placeholder ? _tPh : _tOk);
            GUI.DrawTexture(cell, bg);

            if (has)
            {
                var drewIcon = false;
                if (_showIcons)
                {
                    var sprite = Icons.Get(e.ItemId);
                    if (sprite != null)
                    {
                        var old = GUI.color;
                        GUI.color = e.Placeholder ? new Color(0.7f, 0.78f, 0.85f, 0.5f) : Color.white;
                        Icons.Draw(new Rect(cell.x + 3f, cell.y + 3f, cell.width - 6f, cell.height - 6f), sprite);
                        GUI.color = old;
                        drewIcon = true;
                    }
                }
                if (!drewIcon) GUI.Label(cell, ShortLabel(e), _cellText);
            }

            if (hovered)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(cell, _fillTex);
                GUI.color = old;
                _hoverText = has
                    ? $"Slot {slot + 1}: {LayoutOps.ItemName(e.ItemId)}{(e.Placeholder ? " (placeholder)" : "")}{(ghost ? " - not in your inventory" : "")}"
                    : $"Slot {slot + 1}: empty";
            }
        }

        internal void HandleCell(int slot)
        {
            Version++;
            if (_armedItem != 0)
            {
                var old = -1;
                foreach (var kv in _targetBySlot) if (kv.Value.ItemId == _armedItem) { old = kv.Key; break; }
                if (old >= 0) _targetBySlot.Remove(old);
                _targetBySlot[slot] = new LayoutSlot { Slot = slot, ItemId = _armedItem, Placeholder = _armedPlaceholder };
                _armedItem = 0;
                EditedLayout();
                return;
            }

            var has = _targetBySlot.ContainsKey(slot);
            if (_sel < 0) { if (has) _sel = slot; return; }
            if (_sel == slot) { _sel = -1; return; }

            var a = _sel; var b = slot;
            var hasA = _targetBySlot.TryGetValue(a, out var ea);
            var hasB = _targetBySlot.TryGetValue(b, out var eb);
            _targetBySlot.Remove(a); _targetBySlot.Remove(b);
            if (hasA) _targetBySlot[b] = new LayoutSlot { Slot = b, ItemId = ea.ItemId, Placeholder = ea.Placeholder };
            if (hasB) _targetBySlot[a] = new LayoutSlot { Slot = a, ItemId = eb.ItemId, Placeholder = eb.Placeholder };
            _sel = -1;
            EditedLayout();
        }


        private void DrawTabSaved()
        {
            GUILayout.Label("Saved layouts", _headerStyle);
            GUILayout.Label("Kept permanently in BepInEx/plugins/IdleX/inventory-layout/saved. They work on any character.", _bodyStyle);

            GUILayout.Space(4);
            GUILayout.Label("Name", _bodyStyle);
            DrawInput(1, _nameInput, "Click here, then type a name");

            GUILayout.BeginHorizontal();
            GUI.enabled = _target != null && !Busy;
            if (GUILayout.Button("Save loaded layout", _buttonStyle, GUILayout.Height(40))) SaveLayout(false);
            GUI.enabled = !Busy;
            if (GUILayout.Button("Save my inventory", _buttonStyle, GUILayout.Height(40))) SaveLayout(true);
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (_saved == null) _saved = LayoutStore.LoadAll();
            GUILayout.Space(8);
            GUILayout.Label($"Your layouts ({_saved.Count})", _headerStyle);
            if (_saved.Count == 0) { GUILayout.Label("Nothing saved yet.", _bodyStyle); return; }

            foreach (var sl in _saved)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{sl.Name}  ({sl.Count} items)", _bodyStyle, GUILayout.Height(40));
                GUI.enabled = !Busy;
                if (GUILayout.Button("Load", _buttonStyle, GUILayout.Width(80), GUILayout.Height(40))) LoadSaved(sl);
                GUI.enabled = true;
                if (GUILayout.Button("Copy", _buttonStyle, GUILayout.Width(80), GUILayout.Height(40)))
                {
                    GUIUtility.systemCopyBuffer = sl.Code;
                    _status = $"Copied \"{sl.Name}\" to the clipboard.";
                    Log(_status);
                }
                if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(44), GUILayout.Height(40)))
                {
                    var victim = sl;
                    ShowPopup("Delete saved layout?", $"\"{victim.Name}\" will be deleted permanently.", () =>
                    {
                        LayoutStore.Delete(victim);
                        _saved = LayoutStore.LoadAll();
                        Log($"Deleted \"{victim.Name}\".");
                    }, "Delete");
                }
                GUILayout.EndHorizontal();
            }
        }

        internal void SaveLayout(bool fromInventory)
        {
            Version++;
            List<LayoutSlot> slots;
            if (fromInventory)
            {
                if (!LayoutOps.Read(out slots, out var err)) { _status = err; Log(err); return; }
            }
            else slots = _target;
            if (slots == null || slots.Count == 0) { _status = "Nothing to save."; return; }

            var name = (_nameInput ?? "").Trim();
            if (name.Length == 0) name = "Layout " + DateTime.Now.ToString("yyyy-MM-dd HH-mm");
            try
            {
                var used = LayoutStore.Save(name, slots, out var overwrote, fromInventory ? LayoutOps.UsableCount() : _targetCapacity);
                _saved = LayoutStore.LoadAll();
                _status = (overwrote ? "Updated" : "Saved") + $" \"{used}\" ({slots.Count} items).";
                Log(_status);
            }
            catch (Exception ex) { _status = "Couldn't save: " + ex.Message; Log(_status); }
        }

        [HideFromIl2Cpp]
        internal void LoadSaved(SavedLayout sl)
        {
            Version++;
            if (!LayoutCode.TryDecode(sl.Code, out _, out _target, out _targetCapacity)) { _status = $"\"{sl.Name}\" is unreadable."; Log(_status); return; }
            _owner = sl.Name;
            RebuildIndex();
            Preview();
            _tab = TabLayout;
            _status = $"Loaded \"{sl.Name}\": {_target.Count} items. Review it or tweak it in the Editor, then Apply.";
            Log(_status);
        }

        private void DrawFaulted()
        {
            GUILayout.Label("This tab hit an error and was stopped so the rest keeps working. Details are in the Log tab.", _missingStyle);
            if (GUILayout.Button("Try again", _buttonStyle, GUILayout.Height(40))) _tabFault[_tab] = false;
        }

        private void DrawTabLog()
        {
            GUILayout.Label("Log", _headerStyle);
            if (_log.Count == 0) { GUILayout.Label("(nothing yet)", _bodyStyle); return; }
            if (GUILayout.Button("Clear log", _buttonStyle, GUILayout.Height(40))) _log.Clear();
            GUILayout.Space(4);
            for (var i = _log.Count - 1; i >= 0; i--) GUILayout.Label(_log[i], _bodyStyle);
        }

        private void DrawPopup(int id)
        {
            if (GUI.Button(new Rect(_popupWidth - 42f, 5f, 32f, 30f), "X", _closeStyle)) { ClosePopup(); return; }

            _popupScroll = GUILayout.BeginScrollView(_popupScroll, GUILayout.Height(_popupScrollHeight));
            GUILayout.Label(_popupText, _bodyStyle);
            GUILayout.EndScrollView();

            GUILayout.Space(10);
            if (_popupConfirm == null)
            {
                if (GUILayout.Button("OK", _buttonStyle, GUILayout.Height(40))) ClosePopup();
            }
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(_popupConfirmLabel, _buttonStyle, GUILayout.Height(40)))
                {
                    var go = _popupConfirm;
                    ClosePopup();
                    go();
                }
                if (GUILayout.Button("Cancel", _buttonStyle, GUILayout.Height(40))) ClosePopup();
                GUILayout.EndHorizontal();
            }
        }

        [HideFromIl2Cpp]
        internal void ShowPopup(string title, string text, Action onConfirm = null, string confirmLabel = "Apply")
        {
            Version++;
            _popupTitle = title; _popupText = text; _popupConfirm = onConfirm; _popupConfirmLabel = confirmLabel; _popupScroll = Vector2.zero;
        }

        [HideFromIl2Cpp]
        private GUIStyle MakeCell(Color bg, Color hover, Color text, bool italic)
        {
            var bgT = Solid(bg); var hvT = Solid(hover);
            var st = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip,
                fontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
                padding = new RectOffset(2, 2, 2, 2), margin = new RectOffset(2, 2, 2, 2), border = new RectOffset(0, 0, 0, 0)
            };
            foreach (var x in new[] { st.normal, st.onNormal, st.focused, st.onFocused }) { x.background = bgT; x.textColor = text; }
            foreach (var x in new[] { st.hover, st.onHover, st.active, st.onActive }) { x.background = hvT; x.textColor = text; }
            return st;
        }

        internal void ClosePopup() { Version++; _popupText = null; _popupConfirm = null; }

        internal void Log(string line)
        {
            _log.Add($"[{DateTime.Now:HH:mm:ss}] {line}");
            if (_log.Count > 200) _log.RemoveAt(0);
            Plugin.Logger.LogInfo("[Layout] " + line);
        }

        internal void CopyMine()
        {
            if (!LayoutOps.Read(out var slots, out var err)) { _status = err; Log(err); return; }
            var ph = 0;
            foreach (var s in slots) if (s.Placeholder) ph++;
            GUIUtility.systemCopyBuffer = LayoutCode.Encode("", slots, LayoutOps.UsableCount());
            _status = $"Copied to clipboard: {slots.Count} {Plural(slots.Count, "item", "items")}, {ph} {Plural(ph, "placeholder", "placeholders")}.";
            Log(_status);
            Log("Slots: " + LayoutOps.Diagnose());
        }

        internal void PasteTheirs()
        {
            if (!LayoutCode.TryDecode(GUIUtility.systemCopyBuffer, out _owner, out _target, out _targetCapacity))
            {
                _status = "The clipboard doesn't hold a layout code.";
                Log(_status);
                return;
            }
            RebuildIndex();
            Preview();
            _status = $"Layout pasted: {_target.Count} items. Review it, then Apply.";
            if (SpaceWarning() != null) { _status += " Heads up: it doesn't fit your inventory size."; Log(SpaceWarning()); }
            Log($"{LayoutTitle()} loaded: {_target.Count} items, {_plan.Steps.Count} swaps, {_plan.Ghosts.Count} can't be placed.");
        }

        internal void Preview()
        {
            Version++;
            if (_target == null) return;
            _plan = LayoutOps.BuildPlan(_target, !_leaveOthers);
            _ghostSlots.Clear();
            foreach (var g in _plan.Ghosts) _ghostSlots.Add(g.Slot);
            if (_plan.Error != null) { _status = _plan.Error; Log(_plan.Error); }
        }

        internal void ConfirmApply()
        {
            Preview();
            if (_plan == null || _plan.Error != null || _plan.Steps.Count == 0) return;

            var sb = new StringBuilder();
            sb.Append($"This will rearrange your inventory with {_plan.Steps.Count} swap(s), one at a time, so it matches the layout - including its empty spaces. Items that aren't in the layout are moved to free slots after it.\n\n");
            if (_plan.Ghosts.Count > 0)
                sb.Append($"{_plan.Ghosts.Count} item(s) from the layout aren't in your inventory (not owned, or no placeholder) and will be left alone.\n\n");
            sb.Append("You can press Stop at any time.");
            ShowPopup("Apply layout?", sb.ToString(), BeginApply);
        }

        private void BeginApply()
        {
            _queue.Clear();
            _failed = 0;
            _waitTicks = 0;
            foreach (var m in _plan.Steps) _queue.Enqueue(m);
            _total = _queue.Count;
            _nextStep = 0f;
            Log($"Applying {_total} moves.");
        }

        internal void FinishApply(bool stopped = false, string message = null)
        {
            var sent = _total - _queue.Count - _failed;
            _status = message ?? (stopped ? $"Stopped. {sent} of {_total} swaps sent."
                                          : $"Done. {sent} {Plural(sent, "swap", "swaps")} sent.");
            Log(_status);
            Preview();
        }
    }
}
