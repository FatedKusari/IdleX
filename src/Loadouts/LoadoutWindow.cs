using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace IdleX.Loadouts
{
    public class LoadoutWindow : MonoBehaviour
    {
        public LoadoutWindow(IntPtr ptr) : base(ptr) { }

        internal bool _visible;
        internal int Version;
        private Rect _windowRect = new Rect(60, 60, 640, 720);

        internal string _myLoadoutText = "(press Refresh, or open the panel while in-game)";
        internal string _viewedOwner = "";
        internal string _viewedLoadoutText = "(no profile popup open)";

        internal string _importCode = "";

        internal readonly List<string> _log = new List<string>();
        private const int MaxLogLines = 60;

        private int _seenAccountVersion;
        private float _nextAutoRefresh;
        private Vector2 _scroll;

        // Tabs
        private static readonly string[] TabNames = { "Current", "My Loadouts", "Import", "Log" };
        private const int TabCurrent = 0, TabMine = 1, TabImport = 2, TabLog = 3;
        internal int _tab;
        private GUIStyle _tabStyle, _tabActiveStyle, _foldStyle, _sectionStyle, _toggleStyle, _missingStyle;

        // My Loadouts: collapsible sections + what to share (everything is selected unless you untick it)
        internal bool _combatSectionOpen = true, _skillSectionOpen = true;
        internal readonly HashSet<string> _unselected = new HashSet<string>();

        // Import tab: which loadouts of the pasted code are ticked / expanded, and how many items you're missing in each
        internal bool _impCombatOpen = true, _impSkillOpen = true;
        internal readonly HashSet<string> _impUnselected = new HashSet<string>();
        internal readonly HashSet<string> _impOpen = new HashSet<string>();
        internal readonly Dictionary<string, int> _impMissing = new Dictionary<string, int>();
        internal readonly Dictionary<string, Dictionary<int, string>> _impReasons = new Dictionary<string, Dictionary<int, string>>();   // loadout key -> item id -> why you can't use it

        // "My Loadouts" tab: snapshot of your own saved loadouts + which ones are expanded
        internal List<CombatEntry> _myCombat = new List<CombatEntry>();
        internal List<SkillEntry> _mySkill = new List<SkillEntry>();
        internal readonly HashSet<string> _open = new HashSet<string>();

        // Popup (null text = hidden). With a confirm action it shows Import / Cancel instead of OK.
        internal string _popupText;
        internal string _popupTitle = "Missing items";
        internal Action _popupConfirm;
        private float _popupScrollHeight;
        private Vector2 _popupScroll;
        private const int PopupId = 7341;

        // "All my loadouts" sharing
        internal LoadoutBundle _sharedBundle;
        internal string _sharedSource = "";
        internal bool _allowPartial, _overwriteSkill;
        internal List<SkillImportJob> _pendingSkill;   // starts once the combat import (if any) has finished

        private readonly ClickBlocker _blocker = new ClickBlocker();

        // Native (game UI) version of the window; the IMGUI drawing below is the fallback.
        private LoadoutPanel _panel;
        private bool _nativeFailed;
        private bool _wasVisible;
        private bool UseNative => !_nativeFailed && LoadoutsFeature.NativeUi;

        // Palette sampled from the game's own UI.
        private static readonly Color PanelBg  = new Color32(18, 55, 74, 250);    // main panels
        private static readonly Color RowBg    = new Color32(11, 39, 47, 235);    // inset rows / text areas
        private static readonly Color Teal     = new Color32(33, 140, 116, 255);  // buttons
        private static readonly Color TealHot  = new Color32(42, 170, 141, 255);  // button hover
        private static readonly Color TealDown = new Color32(24, 108, 89, 255);   // button pressed
        private static readonly Color Accent   = new Color32(51, 217, 178, 255);  // bright teal accents
        private static readonly Color TextMain = new Color32(235, 243, 245, 255);

        private Texture2D _bgTex, _rowTex, _btnTex, _btnHotTex, _btnDownTex;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _windowStyle;
        private GUIStyle _popupStyle;
        private Texture2D _popupTex;
        private GUIStyle _buttonStyle;

        private static Texture2D Solid(Color c) => IdleX.Menu.GameSkin.Rounded(c);

        private void EnsureStyles()
        {
            if (_bgTex != null) return;

            _bgTex = Solid(PanelBg);
            _rowTex = Solid(RowBg);
            _btnTex = Solid(Teal);
            _btnHotTex = Solid(TealHot);
            _btnDownTex = Solid(TealDown);

            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(14, 14, 36, 14)
            };
            foreach (var st in new[] { _windowStyle.normal, _windowStyle.onNormal, _windowStyle.focused, _windowStyle.onFocused })
            {
                st.background = _bgTex;
                st.textColor = TextMain;
            }

            _popupTex = Solid(new Color32(26, 78, 100, 255));
            _popupStyle = new GUIStyle(_windowStyle);
            foreach (var st in new[] { _popupStyle.normal, _popupStyle.onNormal, _popupStyle.focused, _popupStyle.onFocused })
            {
                st.background = _popupTex;
                st.textColor = Accent;
            }

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 21,
                padding = new RectOffset(4, 4, 6, 4)
            };
            _headerStyle.normal.textColor = TextMain;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true,
                padding = new RectOffset(12, 12, 8, 8)
            };
            _bodyStyle.normal.textColor = TextMain;
            _bodyStyle.normal.background = _rowTex;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(10, 10, 10, 10),
                border = new RectOffset(0, 0, 0, 0)
            };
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

            _foldStyle = new GUIStyle(_tabStyle) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 10, 8, 8) };

            _missingStyle = new GUIStyle(_bodyStyle);
            foreach (var st in new[] { _missingStyle.normal, _missingStyle.hover, _missingStyle.active, _missingStyle.focused })
                st.textColor = new Color(1f, 0.72f, 0.3f);

            _toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 16, wordWrap = true, padding = new RectOffset(26, 4, 4, 4) };
            foreach (var st in new[] { _toggleStyle.normal, _toggleStyle.onNormal, _toggleStyle.hover, _toggleStyle.onHover,
                                       _toggleStyle.active, _toggleStyle.onActive, _toggleStyle.focused, _toggleStyle.onFocused })
                st.textColor = TextMain;

            _sectionStyle = new GUIStyle(_tabActiveStyle) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 10, 8, 8) };

            IdleX.Menu.GameSkin.Finish(this);
        }

        internal static LoadoutWindow Instance;

        internal static void OpenPanel()
        {
            if (Instance != null && LoadoutsFeature.Enabled) Instance._visible = true;
        }

        internal static void TogglePanel()
        {
            if (Instance != null && LoadoutsFeature.Enabled) Instance._visible = !Instance._visible;
        }

        private void Update()
        {
            if (Instance == null) Instance = this;

            if (!LoadoutsFeature.Enabled)
            {

                _visible = false;
                if (_popupText != null) ClosePopup();
                CombatImporter.Tick();
                SkillLoadoutCapture.Tick();
                SkillLoadoutImporter.Tick();
                _blocker.Update(false, _windowRect);
                if (_panel != null) _panel.SetVisible(false);
                return;
            }

            if (_visible != _wasVisible)
            {
                _wasVisible = _visible;
                if (_visible) LoadoutsFeature.Logger.LogInfo("[Loadouts] Opening the " + (UseNative ? "game-style" : _nativeFailed ? "simple (the game-style window failed - see the earlier warning)" : "simple (NativeUi = false in the config)") + " window.");
            }

            if (_popupText != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ClosePopup();
                else if (_popupConfirm == null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) ClosePopup();   // Enter never confirms an import
            }

            SkillLoadoutCapture.EnsureAccount();
            if (SkillLoadoutCapture.AccountVersion != _seenAccountVersion) OnAccountChanged();

            CombatImporter.Tick();
            SkillLoadoutCapture.Tick();
            SkillLoadoutImporter.Tick();
            if (_pendingSkill != null && !CombatImporter.Busy)
            {
                var jobs = _pendingSkill;
                _pendingSkill = null;
                SkillLoadoutImporter.Start(jobs, Log);
            }


            _blocker.Update(_visible && !UseNative, _windowRect);
            UpdateNativePanel();

            if (!_visible) return;

            if (Time.unscaledTime >= _nextAutoRefresh)
            {
                _nextAutoRefresh = Time.unscaledTime + 2f;
                if (_tab == TabCurrent) { RefreshMyLoadout(silent: true); RefreshViewedLoadout(silent: true); }
                else if (_tab == TabMine) RefreshMyLoadouts(quiet: true);
            }
        }

        private void OnDestroy()
        {
            _blocker.Destroy();
            if (_panel != null) _panel.Destroy();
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
                if (_panel == null) _panel = new LoadoutPanel(this);
                _panel.SetVisible(_visible);
                if (_visible) _panel.Tick();
            }
            catch (Exception e)
            {
                _nativeFailed = true;
                LoadoutsFeature.Logger.LogWarning("[Loadouts] The native window failed (" + e + "); using the simple window instead.");
                if (_panel != null) { try { _panel.Destroy(); } catch (Exception) { } _panel = null; }
            }
        }

        private void OnGUI() => IdleX.Menu.GameSkin.Run(DrawGui);

        private void DrawGui()
        {
            if (!_visible || !LoadoutsFeature.Enabled || UseNative) return;
            EnsureStyles();
            _windowRect = GUI.Window(GetInstanceID(), _windowRect, (GUI.WindowFunction)(Action<int>)DrawWindow, "Loadouts", _windowStyle);

            if (_popupText != null)
            {
                var w = Mathf.Min(480f, _windowRect.width - 40f);
                var textH = _bodyStyle.CalcHeight(new GUIContent(_popupText), w - 28f - 20f);
                var chrome = 36f + 14f + 10f + 40f + 12f;                 // title + padding + gap + OK button + gap
                var h = Mathf.Clamp(textH + chrome, 170f, _windowRect.height - 80f);
                _popupScrollHeight = h - chrome;
                var r = new Rect(_windowRect.x + (_windowRect.width - w) / 2f, _windowRect.y + 50f, w, h);
                GUI.ModalWindow(PopupId, r, (GUI.WindowFunction)(Action<int>)DrawPopup, _popupTitle, _popupStyle);
            }
        }

        private void DrawPopup(int id)
        {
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
                if (GUILayout.Button("Import", _buttonStyle, GUILayout.Height(40)))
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
        internal void ShowPopup(string title, string text, Action onConfirm = null)
        {
            Version++;
            _popupTitle = title;
            _popupText = text;
            _popupConfirm = onConfirm;
            _popupScroll = Vector2.zero;
        }

        internal void ClosePopup()
        {
            Version++;
            _popupText = null;
            _popupConfirm = null;
        }

        private void DrawWindow(int id)
        {
            if (GUI.Button(new Rect(_windowRect.width - 42f, 5f, 32f, 30f), "X", _buttonStyle)) _visible = false;

            DrawTabBar();

            var running = ImportStatusText();
            if (running != null) GUILayout.Label(running, _bodyStyle);

            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.BeginVertical();

            switch (_tab)
            {
                case TabCurrent: DrawTabCurrent(); break;
                case TabMine: DrawTabMine(); break;
                case TabImport: DrawTabImport(); break;
                case TabLog: DrawTabLog(); break;
            }

            GUILayout.EndVertical();
            GUILayout.EndScrollView();

            GUI.DragWindow(new Rect(0, 0, 10000, 32));
        }

        private void DrawTabBar()
        {
            GUILayout.BeginHorizontal();
            for (var i = 0; i < TabNames.Length; i++)
            {
                var label = i == TabLog && _log.Count > 0 ? $"Log ({_log.Count})" : TabNames[i];
                if (GUILayout.Button(label, i == _tab ? _tabActiveStyle : _tabStyle, GUILayout.Height(38)))
                    SelectTab(i);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        internal void SelectTab(int tab)
        {
            Version++;
            if (tab == _tab) return;
            _tab = tab;
            _scroll = Vector2.zero;
            if (tab == TabMine) RefreshMyLoadouts();
            else if (tab == TabCurrent) { RefreshMyLoadout(silent: true); RefreshViewedLoadout(silent: true); }
        }

        internal string ImportStatusText()
        {
            if (CombatImporter.Busy) return "Importing combat loadouts: " + CombatImporter.Progress;
            if (SkillLoadoutImporter.Busy) return "Importing skill loadouts: " + SkillLoadoutImporter.Progress;
            if (_pendingSkill != null) return "Skill loadouts are queued behind the combat import.";
            if (SkillLoadoutCapture.Sweeping) return "Scanning skill slots " + SkillLoadoutCapture.SweepProgress + "...";
            return null;
        }

        private void DrawTabCurrent()
        {
            GUILayout.Label("Your equipped loadout", _headerStyle);
            GUILayout.Label(_myLoadoutText, _bodyStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", _buttonStyle, GUILayout.Height(40))) RefreshMyLoadout(silent: false);
            if (GUILayout.Button("Copy to clipboard", _buttonStyle, GUILayout.Height(40))) CopyMyLoadout();
            GUILayout.EndHorizontal();

            GUILayout.Space(16);
            GUILayout.Label(string.IsNullOrEmpty(_viewedOwner)
                ? "Viewed profile: none open"
                : $"Viewed profile: {_viewedOwner}", _headerStyle);
            GUILayout.Label(_viewedLoadoutText, _bodyStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", _buttonStyle, GUILayout.Height(40))) RefreshViewedLoadout(silent: false);
            if (GUILayout.Button("Copy to clipboard", _buttonStyle, GUILayout.Height(40))) CopyViewedLoadout();
            GUILayout.EndHorizontal();

            var hasViewed = !string.IsNullOrEmpty(_viewedOwner);
            GUI.enabled = hasViewed;
            if (GUILayout.Button(hasViewed ? $"Equip {_viewedOwner}'s loadout" : "Equip this loadout (open a profile first)", _buttonStyle, GUILayout.Height(44)))
                EquipViewed();
            GUI.enabled = true;
        }


        private void DrawTabMine()
        {
            if (!LoadoutsFeature.EnableSharing)
            {
                GUILayout.Label("Sharing is switched off (EnableSharing in Plugin.cs).", _bodyStyle);
                return;
            }

            GUILayout.Label("My Loadouts", _headerStyle);
            GUILayout.Label(SharingStatus(), _bodyStyle);

            GUILayout.BeginHorizontal();
            if (SkillLoadoutCapture.Sweeping)
            {
                if (GUILayout.Button("Stop scanning", _buttonStyle, GUILayout.Height(40))) SkillLoadoutCapture.StopSweep();
            }
            else
            {
                if (GUILayout.Button("Scan my skill slots", _buttonStyle, GUILayout.Height(40)))
                {
                    if (SkillLoadoutCapture.StartSweep(out var msg)) Log("Scanning your skill slots - it flips through the Loadouts page dropdown, then goes back to the one you had open.");
                    else Log(msg);
                }
                if (GUILayout.Button("Refresh", _buttonStyle, GUILayout.Height(40))) RefreshMyLoadouts();
            }
            GUILayout.EndHorizontal();

            var nc = SelectedCombatCount();
            var ns = SelectedSkillCount();
            GUI.enabled = nc + ns > 0;
            if (GUILayout.Button($"Copy selected loadouts  ({nc} combat, {ns} skill)", _buttonStyle, GUILayout.Height(44))) CopySelectedLoadouts();
            GUI.enabled = true;

            GUILayout.Space(10);
            _combatSectionOpen = DrawSectionHeader(_combatSectionOpen, $"Combat loadouts  ({nc} of {_myCombat.Count} selected)");
            if (_combatSectionOpen)
            {
                if (_myCombat.Count == 0) GUILayout.Label("(none read yet - open the Combat loadouts screen once)", _bodyStyle);
                else
                {
                    DrawSelectButtons(combat: true);
                    for (var i = 0; i < _myCombat.Count; i++)
                    {
                        var e = _myCombat[i];
                        DrawLoadoutRow(CombatKey(e), string.IsNullOrWhiteSpace(e.name) ? "(unnamed)" : e.name, e.items);
                    }
                }
            }

            GUILayout.Space(8);
            _skillSectionOpen = DrawSectionHeader(_skillSectionOpen, $"Skill loadouts  ({ns} of {_mySkill.Count(x => x.items.Count > 0)} selected)");
            if (_skillSectionOpen)
            {
                if (_mySkill.Count == 0) GUILayout.Label("(none scanned yet - open the Loadouts page and press Scan my skill slots)", _bodyStyle);
                else
                {
                    DrawSelectButtons(combat: false);
                    for (var i = 0; i < _mySkill.Count; i++)
                    {
                        var e = _mySkill[i];
                        DrawLoadoutRow(SkillKey(e), $"{e.slot + 1}. {e.name}", e.items);
                    }
                }
            }
        }

        private bool DrawSectionHeader(bool open, string title)
        {
            if (GUILayout.Button($"{(open ? "v" : ">")}  {title}", _sectionStyle, GUILayout.Height(40))) open = !open;
            return open;
        }

        private void DrawSelectButtons(bool combat)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all", _buttonStyle, GUILayout.Width(130), GUILayout.Height(32))) SetAll(combat, true);
            if (GUILayout.Button("Select none", _buttonStyle, GUILayout.Width(130), GUILayout.Height(32))) SetAll(combat, false);
            GUILayout.EndHorizontal();
        }

        [HideFromIl2Cpp]
        private void DrawLoadoutRow(string key, string title, List<BundleItem> items)
            => DrawPickRow(_unselected, _open, key, title, items, 0, null);

        [HideFromIl2Cpp]
        private void DrawPickRow(HashSet<string> unselected, HashSet<string> open, string key, string title, List<BundleItem> items, int missing, Dictionary<int, string> reasons)
        {
            if (items.Count == 0)
            {
                GUILayout.Label($"{title}  (empty)", _bodyStyle);   // nothing to share / import
                return;
            }

            GUILayout.BeginHorizontal();
            var selected = !unselected.Contains(key);
            var ticked = GUILayout.Toggle(selected, "", _toggleStyle, GUILayout.Width(30), GUILayout.Height(38));
            if (ticked != selected)
            {
                if (ticked) unselected.Remove(key); else unselected.Add(key);
            }

            var isOpen = open.Contains(key);
            var tag = missing > 0 ? $"   [missing {missing}]" : "";
            if (GUILayout.Button($"{(isOpen ? "v" : ">")}  {title}   ({items.Count} items){tag}", _foldStyle, GUILayout.Height(38)))
            {
                if (isOpen) open.Remove(key); else open.Add(key);
            }
            GUILayout.EndHorizontal();

            if (isOpen)
            {
                foreach (var it in items)
                {
                    var name = NiceNames.Item(Gear.NameOf(it.id));
                    if (reasons != null && reasons.TryGetValue(it.id, out var why))
                        GUILayout.Label($"{name}   ({why})", _missingStyle);
                    else
                        GUILayout.Label(name, _bodyStyle);
                }
            }
        }

        [HideFromIl2Cpp]
        internal static string CombatKey(CombatEntry e) => "c:" + (e.name ?? "");

        [HideFromIl2Cpp]
        internal static string SkillKey(SkillEntry e) => "s:" + e.slot;

        private bool IsSelected(string key) => !_unselected.Contains(key);

        private void SetSelected(string key, bool on)
        {
            if (on) _unselected.Remove(key); else _unselected.Add(key);
        }

        internal void SetAll(bool combat, bool on)
        {
            Version++;
            if (combat) foreach (var e in _myCombat) SetSelected(CombatKey(e), on);
            else foreach (var e in _mySkill) if (e.items.Count > 0) SetSelected(SkillKey(e), on);
        }

        internal int SelectedCombatCount()
        {
            var n = 0;
            foreach (var e in _myCombat) if (IsSelected(CombatKey(e))) n++;
            return n;
        }

        internal int SelectedSkillCount()
        {
            var n = 0;
            foreach (var e in _mySkill) if (e.items.Count > 0 && IsSelected(SkillKey(e))) n++;
            return n;
        }

        private void OnAccountChanged()
        {
            Version++;
            _seenAccountVersion = SkillLoadoutCapture.AccountVersion;

            _myCombat = new List<CombatEntry>();
            _mySkill = new List<SkillEntry>();
            _unselected.Clear();
            _open.Clear();
            _pendingSkill = null;

            if (_sharedBundle != null) ComputeImportAvailability();
            if (_tab == TabMine) RefreshMyLoadouts();

            var n = SkillLoadoutCapture.Slots.Count;
            Log(n > 0
                ? $"Account: {SkillLoadoutCapture.CurrentAccount} - loaded {n} saved skill slot(s) for this account."
                : $"Account: {SkillLoadoutCapture.CurrentAccount} - no skill slots scanned yet for this account (open the Loadouts page and scan).");
        }

        internal void RefreshMyLoadouts(bool quiet = false)
        {
            if (!quiet) Version++;
            var combat = CombatLoadoutIO.ExportOwn(includeAssignments: false, out _);
            if (combat != null) _myCombat = combat;
            _mySkill = SkillLoadoutCapture.Slots.Values.ToList();
        }

        internal void CopySelectedLoadouts()
        {
            try
            {
                RefreshMyLoadouts();

                var bundle = new LoadoutBundle { exportedUtc = DateTime.UtcNow.ToString("O") };
                bundle.combat = new List<CombatEntry>();
                foreach (var e in _myCombat) if (IsSelected(CombatKey(e))) bundle.combat.Add(e);
                bundle.skill = new List<SkillEntry>();
                foreach (var e in _mySkill) if (e.items.Count > 0 && IsSelected(SkillKey(e))) bundle.skill.Add(e);

                if (bundle.combat.Count == 0 && bundle.skill.Count == 0)
                {
                    Log("Nothing selected to copy.");
                    return;
                }

                var code = BundleStore.ToShareCode(bundle, stripNames: true);
                GUIUtility.systemCopyBuffer = code;

                Log($"Copied {bundle.combat.Count} combat + {bundle.skill.Count} skill loadout(s) ({code.Length} chars).");
                if (code.Length > 1900) Log("  That's too long for one Discord message - send it as a text file or paste site, or share fewer loadouts.");
            }
            catch (Exception ex)
            {
                Log("Copy failed: " + ex.Message);
                LoadoutsFeature.Logger.LogError(ex);
            }
        }

        private void DrawTabImport()
        {
            GUILayout.Label("Import a single loadout", _headerStyle);
            GUILayout.Label(string.IsNullOrEmpty(_importCode) ? "(nothing pasted yet)" : _importCode, _bodyStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Paste from clipboard", _buttonStyle, GUILayout.Height(40))) PasteSingleCode();
            if (GUILayout.Button("Equip this code", _buttonStyle, GUILayout.Height(40))) EquipCode(_importCode);
            GUILayout.EndHorizontal();

            if (!LoadoutsFeature.EnableSharing) return;

            GUILayout.Space(20);
            GUILayout.Label("Import a set of loadouts", _headerStyle);
            if (GUILayout.Button("Paste share code", _buttonStyle, GUILayout.Height(40))) PasteSharedCode();

            if (_sharedBundle == null)
            {
                GUILayout.Label("Copy a share code made with \"Copy selected loadouts\", then press Paste share code.", _bodyStyle);
                return;
            }

            GUILayout.Label($"Loaded from {_sharedSource}. Tick the loadouts you want:", _bodyStyle);

            var nc = SelectedImportCount(true);
            var ns = SelectedImportCount(false);

            _impCombatOpen = DrawSectionHeader(_impCombatOpen, $"Combat loadouts  ({nc} of {_sharedBundle.combat.Count} selected)");
            if (_impCombatOpen)
            {
                if (_sharedBundle.combat.Count == 0) GUILayout.Label("(none in this code)", _bodyStyle);
                else
                {
                    DrawImportSelectButtons(combat: true);
                    for (var i = 0; i < _sharedBundle.combat.Count; i++)
                    {
                        var e = _sharedBundle.combat[i];
                        var key = "c" + i;
                        DrawPickRow(_impUnselected, _impOpen, key, string.IsNullOrWhiteSpace(e.name) ? "(unnamed)" : e.name, e.items, MissingFor(key), ReasonsFor(key));
                    }
                }
            }

            GUILayout.Space(8);
            _impSkillOpen = DrawSectionHeader(_impSkillOpen, $"Skill loadouts  ({ns} of {_sharedBundle.skill.Count} selected)");
            if (_impSkillOpen)
            {
                if (_sharedBundle.skill.Count == 0) GUILayout.Label("(none in this code)", _bodyStyle);
                else
                {
                    DrawImportSelectButtons(combat: false);
                    for (var i = 0; i < _sharedBundle.skill.Count; i++)
                    {
                        var e = _sharedBundle.skill[i];
                        var key = "s" + i;
                        DrawPickRow(_impUnselected, _impOpen, key, string.IsNullOrWhiteSpace(e.name) ? $"Loadout {e.slot + 1}" : e.name, e.items, MissingFor(key), ReasonsFor(key));
                    }
                }
            }

            GUILayout.Space(10);
            _allowPartial = GUILayout.Toggle(_allowPartial, "Also import loadouts that are missing items (default: skip them)", _toggleStyle);
            _overwriteSkill = GUILayout.Toggle(_overwriteSkill, "Overwrite skill slots that already hold items if there aren't enough free ones", _toggleStyle);

            GUI.enabled = nc + ns > 0;
            if (GUILayout.Button($"Import selected  ({nc} combat, {ns} skill)", _buttonStyle, GUILayout.Height(44))) ImportSelected();
            GUI.enabled = true;

            if (CombatImporter.Busy)
            {
                if (GUILayout.Button("Cancel combat import", _buttonStyle, GUILayout.Height(34))) { _pendingSkill = null; CombatImporter.Cancel(); }
            }
            else if (SkillLoadoutImporter.Busy)
            {
                if (GUILayout.Button("Cancel skill import", _buttonStyle, GUILayout.Height(34))) SkillLoadoutImporter.Cancel();
            }
        }

        private void DrawImportSelectButtons(bool combat)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Select all", _buttonStyle, GUILayout.Width(130), GUILayout.Height(32))) SetImportAll(combat, true);
            if (GUILayout.Button("Select none", _buttonStyle, GUILayout.Width(130), GUILayout.Height(32))) SetImportAll(combat, false);
            GUILayout.EndHorizontal();
        }

        internal void SetImportAll(bool combat, bool on)
        {
            Version++;
            var count = combat ? _sharedBundle.combat.Count : _sharedBundle.skill.Count;
            for (var i = 0; i < count; i++)
            {
                var key = (combat ? "c" : "s") + i;
                if (on) _impUnselected.Remove(key); else _impUnselected.Add(key);
            }
        }

        internal int SelectedImportCount(bool combat)
        {
            if (_sharedBundle == null) return 0;
            var count = combat ? _sharedBundle.combat.Count : _sharedBundle.skill.Count;
            var n = 0;
            for (var i = 0; i < count; i++)
                if (!_impUnselected.Contains((combat ? "c" : "s") + i)) n++;
            return n;
        }

        internal int MissingFor(string key) => _impMissing.TryGetValue(key, out var n) ? n : 0;

        [HideFromIl2Cpp]
        internal Dictionary<int, string> ReasonsFor(string key) => _impReasons.TryGetValue(key, out var r) ? r : null;

        [HideFromIl2Cpp]
        private void RecordAvailability(string key, List<BundleItem> items)
        {
            var report = Gear.Check(items.Select(x => x.id));
            var reasons = new Dictionary<int, string>();
            foreach (var id in report.Missing) reasons[id] = "not owned";
            foreach (var id in report.Invalid) reasons[id] = "can't equip";
            _impReasons[key] = reasons;
            _impMissing[key] = reasons.Count;
        }

        private void ComputeImportAvailability()
        {
            _impMissing.Clear();
            _impReasons.Clear();
            try
            {
                for (var i = 0; i < _sharedBundle.combat.Count; i++)
                    RecordAvailability("c" + i, _sharedBundle.combat[i].items);
                for (var i = 0; i < _sharedBundle.skill.Count; i++)
                    RecordAvailability("s" + i, _sharedBundle.skill[i].items);
            }
            catch (Exception ex)
            {
                _impMissing.Clear();
                _impReasons.Clear();
                LoadoutsFeature.Logger.LogWarning($"[Loadouts] Couldn't check item availability: {ex.Message}");
            }
        }


        private void DrawTabLog()
        {
            GUILayout.Label("Log", _headerStyle);
            if (_log.Count == 0)
            {
                GUILayout.Label("(nothing yet)", _bodyStyle);
                return;
            }

            if (GUILayout.Button("Clear log", _buttonStyle, GUILayout.Height(34))) _log.Clear();
            for (var i = _log.Count - 1; i >= 0; i--)   // newest first
                GUILayout.Label(_log[i], _bodyStyle);
        }

        internal void RefreshMyLoadout(bool silent)
        {
            if (EquipmentLoadouts.TryGetOwnLoadout(out var map))
            {
                _myLoadoutText = EquipmentLoadouts.Describe("you", map);
            }
            else if (!silent)
            {
                Log("Couldn't read your loadout - are you in-game?");
            }
        }

        internal void RefreshViewedLoadout(bool silent)
        {
            if (EquipmentLoadouts.TryGetViewedProfileLoadout(out var username, out var map))
            {
                _viewedOwner = username;
                _viewedLoadoutText = EquipmentLoadouts.Describe(username, map);
            }
            else
            {
                _viewedOwner = "";
                _viewedLoadoutText = "(no profile popup open)";
                if (!silent) Log("No player profile popup is currently open.");
            }
        }

        internal void CopyMyLoadout()
        {
            if (!EquipmentLoadouts.TryGetOwnLoadout(out var map))
            {
                Log("Couldn't read your loadout.");
                return;
            }

            GUIUtility.systemCopyBuffer = LoadoutCode.Encode("me", map);
            Log("Copied your loadout to clipboard.");
        }

        internal void CopyViewedLoadout()
        {
            if (!EquipmentLoadouts.TryGetViewedProfileLoadout(out var username, out var map))
            {
                Log("No profile popup is currently open.");
                return;
            }

            GUIUtility.systemCopyBuffer = LoadoutCode.Encode(username, map);
            Log($"Copied {username}'s loadout to clipboard.");
        }

        internal void EquipCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) { Log("Nothing pasted yet - press \"Paste from clipboard\" first."); return; }
            if (!LoadoutCode.TryDecode(code, out var owner, out var map))
            {
                Log("That doesn't look like a valid loadout code.");
                return;
            }
            ApplyLoadout(owner, map);
        }

        internal void EquipViewed()
        {
            if (!EquipmentLoadouts.TryGetViewedProfileLoadout(out var username, out var map))
            {
                Log("No profile popup is currently open.");
                return;
            }
            ApplyLoadout(username, map);
        }

        [HideFromIl2Cpp]
        private void ApplyLoadout(string owner, Dictionary<string, int> map)
        {
            var notOwned = new List<string>();
            var cantEquip = new List<string>();
            try
            {
                var report = Gear.Check(map.Values);
                foreach (var kv in map)
                {
                    var label = $"{NiceNames.Slot(kv.Key)}: {NiceNames.Item(Gear.NameOf(kv.Value))}";
                    if (report.Missing.Contains(kv.Value)) notOwned.Add(label);
                    else if (report.Invalid.Contains(kv.Value)) cantEquip.Add(label);
                }
            }
            catch (Exception ex)
            {
                LoadoutsFeature.Logger.LogWarning($"[Loadouts] Couldn't check items before equipping: {ex.Message}");
            }

            if (!EquipmentLoadouts.EquipLoadout(map)) return;

            var problems = notOwned.Count + cantEquip.Count;
            if (problems == 0)
            {
                Log($"Equipped loadout from {owner}.");
                return;
            }

            Log($"Equipped loadout from {owner}, but {problems} item(s) were skipped.");
            foreach (var x in notOwned) Log($"  Not owned - {x}");
            foreach (var x in cantEquip) Log($"  Can't equip - {x}");

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"The loadout from {owner} was equipped, but these items were skipped:");
            if (notOwned.Count > 0)
            {
                sb.AppendLine().AppendLine("You don't have:");
                foreach (var x in notOwned) sb.AppendLine("  " + x);
            }
            if (cantEquip.Count > 0)
            {
                sb.AppendLine().AppendLine("You can't equip:");
                foreach (var x in cantEquip) sb.AppendLine("  " + x);
            }
            ShowPopup("Missing items", sb.ToString().TrimEnd());
        }


        internal static string SharingStatus()
        {
            var account = string.IsNullOrEmpty(SkillLoadoutCapture.CurrentAccount) ? "not logged in" : SkillLoadoutCapture.CurrentAccount;
            var combat = CombatLoadoutIO.Own()?.Loadouts;
            var combatText = combat == null ? "Combat: not loaded yet (open the Combat loadouts screen once)" : $"Combat: {combat.Count} loadout(s)";

            var unlocked = SkillLoadoutCapture.UnlockedSlotCount();
            var withItems = SkillLoadoutCapture.Slots.Values.Count(e => e.items.Count > 0);
            var skillText = unlocked <= 0
                ? "Skill: unknown (open the Loadouts page once)"
                : $"Skill: {SkillLoadoutCapture.Slots.Count} of {unlocked} slot(s) scanned, {withItems} with items";

            var hint = unlocked > 0 && SkillLoadoutCapture.Slots.Count < unlocked
                ? "\nOpen the Loadouts page and press 'Scan my skill slots' so every slot is included."
                : "";
            return "Account: " + account + "\n" + combatText + "\n" + skillText + hint;
        }

        internal void PasteSingleCode()
        {
            Version++;
            var text = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(text)) { Log("The clipboard is empty - copy a loadout code first."); return; }

            _importCode = text;
            if (LoadoutCode.TryDecode(text, out var owner, out var map))
                Log($"Pasted a loadout code from {owner} ({map.Count} slots). Press \"Equip this code\" to use it.");
            else if (text.TrimStart().StartsWith(BundleStore.ShareCodePrefix, StringComparison.Ordinal))
                Log("That is a share code for a set of loadouts - use \"Paste share code\" below.");
            else
                Log("That doesn't look like a valid loadout code.");
        }

        internal void PasteSharedCode()
        {
            Version++;
            var clip = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrWhiteSpace(clip)) { Log("The clipboard is empty - copy a share code first."); return; }
            if (!clip.TrimStart().StartsWith(BundleStore.ShareCodePrefix, StringComparison.Ordinal) && LoadoutCode.TryDecode(clip, out _, out _))
            {
                Log("That is a single loadout code - use \"Paste from clipboard\" above, then \"Equip this code\".");
                return;
            }
            if (BundleStore.TryFromShareCode(GUIUtility.systemCopyBuffer, out var bundle, out var error))
            {
                _sharedBundle = bundle;
                _sharedSource = "share code";
                _impUnselected.Clear();
                _impOpen.Clear();
                ComputeImportAvailability();
                Log($"Loaded {bundle.combat.Count} combat + {bundle.skill.Count} skill loadout(s) from the clipboard.");
            }
            else Log(error);
        }

        internal void ImportSelected()
        {
            if (_sharedBundle == null) { Log("Paste a share code first."); return; }
            if (CombatImporter.Busy || SkillLoadoutImporter.Busy || _pendingSkill != null) { Log("An import is already running."); return; }

            var chosen = new LoadoutBundle { exportedUtc = _sharedBundle.exportedUtc, note = _sharedBundle.note };
            for (var i = 0; i < _sharedBundle.combat.Count; i++)
                if (!_impUnselected.Contains("c" + i)) chosen.combat.Add(_sharedBundle.combat[i]);
            for (var i = 0; i < _sharedBundle.skill.Count; i++)
                if (!_impUnselected.Contains("s" + i)) chosen.skill.Add(_sharedBundle.skill[i]);
            if (chosen.combat.Count == 0 && chosen.skill.Count == 0) { Log("Nothing ticked to import."); return; }

            ImportPlan plan;
            try { plan = ImportPlan.Build(chosen, _allowPartial, _overwriteSkill); }
            catch (Exception ex) { Log("Couldn't check your inventory: " + ex.Message); return; }

            if (!plan.HasWork)
            {
                ShowPopup("Nothing to import", plan.Describe(forConfirm: false));
                return;
            }
            if (plan.NeedsLoadoutsPage)
            {
                ShowPopup("Open the Loadouts page", "Skill loadouts are written through the game's Loadouts page.\n\nOpen it (the page with the Melee dropdown), then press Import selected again.");
                return;
            }

            ShowPopup("Import loadouts", plan.Describe(forConfirm: true), () => StartImport(plan));
        }

        [HideFromIl2Cpp]
        private void StartImport(ImportPlan plan)
        {
            if (plan.Combat.Count > 0)
                CombatImporter.Start(plan.Combat, new CombatImportOptions { AllowPartial = _allowPartial, AssignEnemies = false }, Log);
            if (plan.Skill.Count > 0)
                _pendingSkill = plan.Skill;
        }

        internal void Log(string message)
        {
            LoadoutsFeature.Logger.LogInfo($"[Loadouts] {message}");

            _log.Add(message);
            while (_log.Count > MaxLogLines)
                _log.RemoveAt(0);
            _lastLogAt = Time.unscaledTime;
            Version++;
        }

        private float _lastLogAt = -100f;

        internal string RecentNotice()
        {
            if (_log.Count == 0 || Time.unscaledTime - _lastLogAt > 10f) return null;
            return _log[_log.Count - 1];
        }
    }
}
