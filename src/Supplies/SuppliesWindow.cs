using System;
using Databases;
using IdleMMOServer.Scripts.Shared.Data.Items;
using IdleX.Loadouts;
using UnityEngine;

namespace IdleX.Supplies
{
    /// <summary>The panel: food in inventory + all potions owned + potions currently running. Built to screenshot.</summary>
    public class SuppliesWindow : MonoBehaviour
    {
        public SuppliesWindow(IntPtr ptr) : base(ptr) { }

        private static readonly Color PanelBg  = new Color32(18, 55, 74, 250);
        private static readonly Color RowBg    = new Color32(11, 39, 47, 235);
        private static readonly Color Teal     = new Color32(33, 140, 116, 255);
        private static readonly Color TealHot  = new Color32(42, 170, 141, 255);
        private static readonly Color TealDown = new Color32(24, 108, 89, 255);
        private static readonly Color Accent   = new Color32(51, 217, 178, 255);
        private static readonly Color TextMain = new Color32(235, 243, 245, 255);

        private const float RefreshSeconds = 1f;

        private bool _visible;
        private Rect _windowRect = new Rect(60, 60, 640, 100);
        private Vector2 _scroll;
        private float _contentH = 300f;
        private float _scrollH = 300f;
        private string _hover = "";
        private const float CellW = 88f, CellH = 84f, IconSize = 52f;
        private float _nextRefresh;
        private SupplySnapshot _snap = new SupplySnapshot { Error = "Reading..." };

        private readonly ClickBlocker _blocker = new ClickBlocker();

        private SuppliesPanel _panel;
        private bool _nativeFailed;
        private bool _snapDirty;

        private bool _menuOpen, _menuSeen;
        private float _menuStart;
        private bool UseNative => !_nativeFailed && SuppliesFeature.NativeUiEntry != null && SuppliesFeature.NativeUiEntry.Value;

        private Texture2D _bgTex, _rowTex, _btnTex, _btnHotTex, _btnDownTex;
        private GUIStyle _windowStyle, _headerStyle, _rowStyle, _cellStyle, _cellRightStyle, _totalStyle, _totalRightStyle, _buttonStyle, _mutedStyle, _cellCenterStyle;

        private static Texture2D Solid(Color c) => IdleX.Menu.GameSkin.Rounded(c);

        internal static SuppliesWindow Instance;

        internal static void Toggle()
        {
            if (Instance == null || !SuppliesFeature.Enabled) return;
            Instance._visible = !Instance._visible;
            Instance._menuOpen = false;
            if (Instance._visible) { Instance._nextRefresh = 0f; SupplyReader.LogNextRead = true; }
        }

        private void Update()
        {
            if (Instance == null) Instance = this;

            if (!SuppliesFeature.Enabled)
            {
                _visible = false;
                _blocker.Update(false, _windowRect);
                if (_panel != null) _panel.SetVisible(false);
                return;
            }

            var native = UseNative;
            _blocker.Update(_visible && !native, _windowRect);
            if (!native && _panel != null) _panel.SetVisible(false);
            if (!_visible)
            {
                if (_panel != null) _panel.SetVisible(false);
                return;
            }

            if (_menuOpen)
            {
                var open = ItemMenu.IsOpen();
                if (open) _menuSeen = true;
                if (open || (!_menuSeen && Time.unscaledTime - _menuStart < 2f)) return;

                _menuOpen = false;
                _nextRefresh = 0f;
                _snapDirty = true;
            }

            if (Time.unscaledTime >= _nextRefresh)
            {
                _snap = SupplyReader.Read();
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                _snapDirty = true;
            }

            if (native) UpdateNativePanel();
        }

        private void OnDestroy()
        {
            _blocker.Destroy();
            if (_panel != null) _panel.Destroy();
        }

        private void UpdateNativePanel()
        {
            try
            {
                if (_panel == null)
                {
                    _panel = SuppliesPanel.Create(() => _visible = false, () => _nextRefresh = 0f, OpenItemMenu);
                    _snapDirty = true;
                }

                _panel.SetVisible(true);
                _panel.Tick();
                if (_snapDirty)
                {
                    _panel.Show(_snap);
                    _snapDirty = false;
                }
            }
            catch (Exception e)
            {
                _nativeFailed = true;
                Plugin.Logger.LogWarning("[Supplies] The native panel failed (" + e.Message + "); using the simple window instead.");
                if (_panel != null) { try { _panel.Destroy(); } catch (Exception) { } _panel = null; }
            }
        }

        private void OpenItemMenu(Item item, bool alternate, Vector3 position)
        {
            if (!ItemMenu.Open(item, alternate, position)) return;

            _menuOpen = true;
            _menuSeen = false;
            _menuStart = Time.unscaledTime;
            if (_panel != null) _panel.SetVisible(false);
        }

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
            { st.background = _bgTex; st.textColor = TextMain; }

            _headerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 21, padding = new RectOffset(4, 4, 8, 4) };
            _headerStyle.normal.textColor = TextMain;

            _rowStyle = new GUIStyle { padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 1, 1) };
            _rowStyle.normal.background = _rowTex;

            _cellStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, padding = new RectOffset(12, 4, 6, 6) };
            _cellStyle.normal.textColor = TextMain;

            _cellRightStyle = new GUIStyle(_cellStyle) { alignment = TextAnchor.MiddleRight, padding = new RectOffset(4, 12, 6, 6) };

            _mutedStyle = new GUIStyle(_cellStyle);
            _mutedStyle.normal.textColor = new Color(0.62f, 0.75f, 0.78f, 1f);

            _totalStyle = new GUIStyle(_cellStyle) { fontStyle = FontStyle.Bold };
            _totalStyle.normal.textColor = Accent;

            _totalRightStyle = new GUIStyle(_totalStyle) { alignment = TextAnchor.MiddleRight, padding = new RectOffset(4, 12, 6, 6) };

            _cellCenterStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Overflow };
            _cellCenterStyle.normal.textColor = TextMain;

            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(10, 10, 10, 10), border = new RectOffset(8, 8, 8, 8) };
            foreach (var st in new[] { _buttonStyle.normal, _buttonStyle.onNormal, _buttonStyle.focused, _buttonStyle.onFocused })
            { st.background = _btnTex; st.textColor = Color.white; }
            foreach (var st in new[] { _buttonStyle.hover, _buttonStyle.onHover })
            { st.background = _btnHotTex; st.textColor = Color.white; }
            foreach (var st in new[] { _buttonStyle.active, _buttonStyle.onActive })
            { st.background = _btnDownTex; st.textColor = Color.white; }

            IdleX.Menu.GameSkin.Finish(this);
        }

        private void OnGUI() => IdleX.Menu.GameSkin.Run(DrawGui);

        private void DrawGui()
        {
            if (!_visible || !SuppliesFeature.Enabled || UseNative) return;
            EnsureStyles();

            var maxScroll = Mathf.Max(200f, Screen.height - 240f);
            _scrollH = Mathf.Clamp(_contentH + 4f, 80f, maxScroll);
            _windowRect.width = 640f;
            _windowRect.height = _scrollH + 140f;

            _windowRect = GUI.Window(GetInstanceID(), _windowRect, (GUI.WindowFunction)(Action<int>)DrawWindow,
                "Supplies", _windowStyle);
        }

        private void DrawWindow(int id)
        {
            if (_snap.Error != null)
            {
                GUILayout.Label(_snap.Error, _cellStyle);
                GUI.DragWindow(new Rect(0, 0, 10000, 30));
                return;
            }

            _hover = "";
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(_scrollH));

            GUILayout.Label("Food", _headerStyle);
            if (_snap.Food.Count == 0)
            {
                BeginRow();
                GUILayout.Label("No food found.", _mutedStyle);
                EndRow();
            }
            else
            {
                BeginRow();
                GUILayout.Label("Total food", _totalStyle, GUILayout.ExpandWidth(true));
                GUILayout.Label($"Bag {Icons.Short(_snap.TotalInInventory)}   Chest {Icons.Short(_snap.TotalInStorage)}", _mutedStyle, GUILayout.Width(260));
                GUILayout.Label(_snap.TotalFood.ToString("N0"), _totalRightStyle, GUILayout.Width(110));
                EndRow();
                BeginRow();
                GUILayout.Label("Total healing", _totalStyle, GUILayout.ExpandWidth(true));
                GUILayout.Label(_snap.TotalHeal.ToString("N0") + " HP", _totalRightStyle, GUILayout.Width(200));
                EndRow();
                GUILayout.Space(6);

                DrawFoodGrid();
            }

            GUILayout.Space(10);
            GUILayout.Label("Potions in stock", _headerStyle);
            if (_snap.PotionStock.Count == 0)
            {
                BeginRow();
                GUILayout.Label("No potions found.", _mutedStyle);
                EndRow();
            }
            else
            {
                BeginRow();
                GUILayout.Label("Total potions", _totalStyle, GUILayout.ExpandWidth(true));
                GUILayout.Label($"Bag {Icons.Short(_snap.TotalPotionsInInventory)}   Chest {Icons.Short(_snap.TotalPotionsInStorage)}", _mutedStyle, GUILayout.Width(260));
                GUILayout.Label(_snap.TotalPotions.ToString("N0"), _totalRightStyle, GUILayout.Width(110));
                EndRow();
                GUILayout.Space(6);

                DrawPotionStockGrid();
            }

            GUILayout.Space(10);
            GUILayout.Label("Active potions", _headerStyle);
            if (_snap.Potions.Count == 0)
            {
                BeginRow();
                GUILayout.Label("No potions active.", _mutedStyle);
                EndRow();
            }
            else DrawPotionGrid();

            var end = GUILayoutUtility.GetRect(1f, 1f);
            if (Event.current.type == EventType.Repaint) _contentH = end.yMax;

            GUILayout.EndScrollView();

            GUILayout.Label(_hover.Length > 0 ? _hover : "Hover an icon for its name and amounts.", _mutedStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh now", _buttonStyle, GUILayout.Height(38))) _nextRefresh = 0f;
            if (GUILayout.Button("Close", _buttonStyle, GUILayout.Height(38))) _visible = false;
            GUILayout.EndHorizontal();

            GUI.DragWindow(new Rect(0, 0, 10000, 30));
        }


        private int Columns() => Mathf.Max(1, (int)((620f - 30f) / (CellW + 4f)));

        private void DrawFoodGrid()
        {
            var cols = Columns();
            for (var i = 0; i < _snap.Food.Count; i++)
            {
                if (i % cols == 0) GUILayout.BeginHorizontal();
                var f = _snap.Food[i];
                DrawCell(f.Icon, f.Name, Icons.Short(f.Amount),
                    $"{f.Name}  -  heals {f.HealPerItem:N0}  -  Bag {f.InInventory:N0}  /  Chest {f.InStorage:N0}  =  {f.Amount:N0}");
                if (i % cols == cols - 1 || i == _snap.Food.Count - 1) GUILayout.EndHorizontal();
            }
        }

        private void DrawPotionStockGrid()
        {
            var cols = Columns();
            for (var i = 0; i < _snap.PotionStock.Count; i++)
            {
                if (i % cols == 0) GUILayout.BeginHorizontal();
                var p = _snap.PotionStock[i];
                DrawCell(p.Icon, p.Name, Icons.Short(p.Amount),
                    $"{p.Name}  -  Bag {p.InInventory:N0}  /  Chest {p.InStorage:N0}  =  {p.Amount:N0}");
                if (i % cols == cols - 1 || i == _snap.PotionStock.Count - 1) GUILayout.EndHorizontal();
            }
        }

        private void DrawPotionGrid()
        {
            var cols = Columns();
            for (var i = 0; i < _snap.Potions.Count; i++)
            {
                if (i % cols == 0) GUILayout.BeginHorizontal();
                var p = _snap.Potions[i];
                var time = p.Permanent ? "Permanent" : SupplyReader.Duration(p.SecondsLeft);
                var strength = p.StrengthPercent > 0 ? $"  -  strength {p.StrengthPercent}%" : "";
                DrawCell(p.Icon, p.Name, time, $"{p.Name}  -  {time}{strength}");
                if (i % cols == cols - 1 || i == _snap.Potions.Count - 1) GUILayout.EndHorizontal();
            }
        }

        private void DrawCell(Sprite icon, string name, string label, string detail)
        {
            var rect = GUILayoutUtility.GetRect(CellW, CellH, GUILayout.Width(CellW), GUILayout.Height(CellH));
            GUILayout.Space(4);

            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(rect, _rowTex);

                var iconRect = new Rect(rect.x + (rect.width - IconSize) / 2f, rect.y + 5f, IconSize, IconSize);
                if (icon != null) Icons.Draw(iconRect, icon);
                else GUI.Label(iconRect, name, _cellCenterStyle);

                GUI.Label(new Rect(rect.x, rect.y + IconSize + 8f, rect.width, CellH - IconSize - 10f), label, _cellCenterStyle);
            }

            if (rect.Contains(Event.current.mousePosition)) _hover = detail;
        }

        private void BeginRow() => GUILayout.BeginHorizontal(_rowStyle);

        private void EndRow() => GUILayout.EndHorizontal();
    }
}
