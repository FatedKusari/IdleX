using System;
using System.Collections.Generic;
using System.Text;
using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Loadouts
{
    internal sealed class LoadoutPanel
    {
        private static readonly string[] TabNames = { "Current", "My Loadouts", "Import", "Log" };

        private readonly LoadoutWindow _w;
        private NativeWindow _win;

        private TextMeshProUGUI _cMine, _cViewedHead, _cViewed;
        private UiButton _cEquip;

        private long _sig;
        private float _nextPoll;
        private int _lastTab = -1;

        public LoadoutPanel(LoadoutWindow w) { _w = w; }

        public void SetVisible(bool visible)
        {
            if (_win == null)
            {
                if (!visible) return;
                Build();
            }
            _win.SetVisible(visible);
            if (visible) { _sig = 0; _nextPoll = 0f; }
        }

        public void Destroy()
        {
            if (_win != null) _win.Destroy();
            _win = null;
        }

        private void Build()
        {
            _win = new NativeWindow("Loadouts", TabNames, 305, new Vector2(700f, 760f), new Vector2(480f, 420f),
                () => { _w._visible = false; }, SelectTab);
            _win.Build();
            BuildCurrentPage(_win.Page(0));
        }

        private void SelectTab(int tab)
        {
            _w.SelectTab(tab);
            _w.Version++;
        }


        public void Tick()
        {
            if (_win == null) Build();
            _win.KeepOnScreen();

            var clickInProgress = Input.GetMouseButton(0) || Input.GetMouseButtonUp(0);

            var sig = Signature();
            var changed = sig != _sig;
            if (!clickInProgress && (changed || Time.unscaledTime >= _nextPoll))
            {
                _sig = sig;
                _nextPoll = Time.unscaledTime + 1f;
                Refresh(changed);
            }

            _win.SetStatus(_w.ImportStatusText() ?? _w.RecentNotice());
            ClickFallback();
        }

        private int _rebuilds;
        private int _fallbackLogged;
        private Vector2 _downPos;
        private bool _downInside;
        private int _upFrame = -1;
        private Vector2 _upPos;

        private void ClickFallback()
        {
            try
            {
                if (_w._popupText != null) { _upFrame = -1; _downInside = false; return; }   // the popup has its own buttons

                if (Input.GetMouseButtonDown(0))
                {
                    _downPos = Input.mousePosition;
                    _downInside = _win.Viewport != null && RectTransformUtility.RectangleContainsScreenPoint(_win.Viewport, _downPos, null);
                }
                if (Input.GetMouseButtonUp(0) && _downInside)
                {
                    _downInside = false;
                    var up = (Vector2)Input.mousePosition;
                    if ((up - _downPos).sqrMagnitude <= 144f) { _upFrame = Time.frameCount; _upPos = up; }   // a click, not a drag / scroll
                }

                if (_upFrame < 0 || Time.frameCount <= _upFrame) return;
                var frame = _upFrame;
                _upFrame = -1;
                if (NativeUi.LastClickFrame >= frame) return;                                    // the game delivered it
                if (!RectTransformUtility.RectangleContainsScreenPoint(_win.Viewport, _upPos, null)) return;

                var buttons = _win.Content.GetComponentsInChildren<Button>(false);
                for (var i = buttons.Length - 1; i >= 0; i--)                                    // later = drawn on top
                {
                    var button = buttons[i];
                    if (button == null || !button.isActiveAndEnabled || !button.interactable) continue;
                    var rect = button.GetComponent<RectTransform>();
                    if (rect == null || !RectTransformUtility.RectangleContainsScreenPoint(rect, _upPos, null)) continue;

                    if (_fallbackLogged++ < 6)
                    {
                        var label = button.GetComponentInChildren<TextMeshProUGUI>();
                        LoadoutsFeature.Logger.LogInfo("[Loadouts] the game didn't deliver the click; pressing '" + (label != null ? label.text : button.name) + "' directly.");
                    }
                    button.onClick.Invoke();
                    return;
                }
            }
            catch (Exception e)
            {
                if (_fallbackLogged++ < 6) LoadoutsFeature.Logger.LogWarning("[Loadouts] click fallback failed: " + e.Message);
            }
        }

        private long Signature()
        {
            unchecked
            {
                long h = 17;
                h = h * 31 + _w._tab;
                h = h * 31 + _w.Version;
                h = h * 31 + (_w._popupText != null ? _w._popupText.GetHashCode() : 0);
                h = h * 31 + (CombatImporter.Busy ? 1 : 0) + (SkillLoadoutImporter.Busy ? 2 : 0) + (SkillLoadoutCapture.Sweeping ? 4 : 0);
                h = h * 31 + (_w._pendingSkill != null ? 1 : 0);
                switch (_w._tab)
                {
                    case 1:   // My Loadouts
                        h = h * 31 + _w._myCombat.Count * 1000 + _w._mySkill.Count;
                        h = h * 31 + _w._unselected.Count * 1000 + _w._open.Count;
                        h = h * 31 + ((_w._combatSectionOpen ? 1 : 0) | (_w._skillSectionOpen ? 2 : 0));
                        break;
                    case 2:   // Import
                        h = h * 31 + (_w._importCode != null ? _w._importCode.GetHashCode() : 0);
                        h = h * 31 + (_w._sharedBundle != null ? _w._sharedBundle.GetHashCode() : 0);
                        h = h * 31 + _w._impUnselected.Count * 1000 + _w._impOpen.Count;
                        h = h * 31 + _w._impMissing.Count;
                        h = h * 31 + ((_w._impCombatOpen ? 4 : 0) | (_w._impSkillOpen ? 8 : 0) | (_w._allowPartial ? 16 : 0) | (_w._overwriteSkill ? 32 : 0));
                        break;
                    case 3:   // Log
                        h = h * 31 + _w._log.Count;
                        h = h * 31 + (_w._log.Count > 0 ? _w._log[_w._log.Count - 1].GetHashCode() : 0);
                        break;
                }
                return h;
            }
        }

        private void Refresh(bool rebuild)
        {
            var tab = Mathf.Clamp(_w._tab, 0, 3);
            _win.SetTab(tab, i => i == 3 && _w._log.Count > 0 ? $"Log ({_w._log.Count})" : TabNames[i]);
            if (_lastTab != tab) { _lastTab = tab; _win.ResetScroll(); rebuild = true; }

            switch (tab)
            {
                case 0: RefreshCurrent(); break;
                case 1: if (rebuild) { _rebuilds++; BuildMine(_win.Page(1)); } break;
                case 2: if (rebuild) { _rebuilds++; BuildImport(_win.Page(2)); } break;
                default: if (rebuild) { _rebuilds++; BuildLog(_win.Page(3)); } break;
            }

            _win.SyncPopup(_w._popupTitle, _w._popupText, _w._popupConfirm != null, "Import",
                () => { var go = _w._popupConfirm; _w.ClosePopup(); go?.Invoke(); },
                () => _w.ClosePopup());
        }


        private static UiButton Left(UiButton button)
        {
            button.Label.alignment = TextAlignmentOptions.MidlineLeft;
            return button;
        }

        private void TickBox(Transform row, bool on, Action toggle)
        {
            var box = NativeUi.Button(row, on ? "x" : "", () => { toggle(); _w.Version++; }, 38f, 38f);
            box.Image.color = on ? NativeUi.Accent : NativeUi.RowBg;
            box.Label.color = ToolStyle.DarkText;
            box.Label.fontStyle = FontStyles.Bold;
        }

        private static void KeepFixedWidths(Transform row)
        {
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            if (layout != null) layout.childForceExpandWidth = false;
        }

        private UiButton Section(Transform parent, bool open, string title, Action toggle)
        {
            var button = Left(NativeUi.Button(parent, $"{(open ? "v" : ">")}  {title}", () => { toggle(); _w.Version++; }, 40f));
            button.Image.color = ToolStyle.HeaderBg;
            button.Label.color = NativeUi.Accent;
            button.Label.fontStyle = FontStyles.Bold;
            return button;
        }

        private void ToggleOption(Transform parent, string text, bool on, Action toggle)
        {
            var row = NativeUi.Row(parent, 38f);
            KeepFixedWidths(row);
            TickBox(row, on, toggle);
            var label = NativeUi.Text(row, text, 17f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            NativeUi.GetOrAdd<LayoutElement>(label.gameObject).flexibleWidth = 1f;
        }

        private void SelectButtons(Transform parent, Action<bool> setAll)
        {
            var row = NativeUi.Row(parent, 32f);
            KeepFixedWidths(row);
            NativeUi.Button(row, "Select all", () => { setAll(true); _w.Version++; }, 32f, 130f);
            NativeUi.Button(row, "Select none", () => { setAll(false); _w.Version++; }, 32f, 130f);
        }

        private void PickRow(Transform parent, HashSet<string> unselected, HashSet<string> open, string key, string title,
            List<BundleItem> items, int missing, Dictionary<int, string> reasons)
        {
            if (items.Count == 0)
            {
                NativeUi.Body(parent, $"{title}  (empty)");   // nothing to share / import
                return;
            }

            var row = NativeUi.Row(parent, 38f);
            KeepFixedWidths(row);
            var selected = !unselected.Contains(key);
            TickBox(row, selected, () => { if (selected) unselected.Add(key); else unselected.Remove(key); });

            var isOpen = open.Contains(key);
            var tag = missing > 0 ? $"   [missing {missing}]" : "";
            var nameButton = Left(NativeUi.Button(row, $"{(isOpen ? "v" : ">")}  {title}   ({items.Count} items){tag}", () =>
            {
                if (isOpen) open.Remove(key); else open.Add(key);
                _w.Version++;
            }, 38f));
            nameButton.Image.color = NativeUi.RowBg;
            nameButton.Label.color = missing > 0 ? NativeUi.Warn : NativeUi.TextMain;

            if (!isOpen) return;

            foreach (var it in items)
            {
                var name = NiceNames.Item(Gear.NameOf(it.id));
                string text;
                Color color;
                if (reasons != null && reasons.TryGetValue(it.id, out var why)) { text = $"{name}   ({why})"; color = NativeUi.Warn; }
                else { text = name; color = NativeUi.TextMain; }
                var line = NativeUi.Text(parent, text, 17f, color, TextAlignmentOptions.TopLeft);
                line.margin = new Vector4(46f, 0f, 0f, 0f);
            }
        }


        private void BuildCurrentPage(Transform p)
        {
            ToolStyle.AddHeaderCard(p, "Current loadout", "What you have equipped, and the profile you are viewing", "", "");

            var mine = ToolStyle.AddCard(p);
            ToolStyle.AddSectionLabel(mine.transform, "YOUR EQUIPPED LOADOUT");
            _cMine = NativeUi.Body(mine.transform, "", NativeUi.TextMain);
            var row = NativeUi.Row(mine.transform, 40f);
            NativeUi.Button(row, "Refresh", () => _w.RefreshMyLoadout(silent: false), 40f);
            NativeUi.Button(row, "Copy to clipboard", () => _w.CopyMyLoadout(), 40f);

            var viewed = ToolStyle.AddCard(p);
            _cViewedHead = ToolStyle.AddSectionLabel(viewed.transform, "VIEWED PROFILE");
            _cViewed = NativeUi.Body(viewed.transform, "", NativeUi.TextMain);
            var row2 = NativeUi.Row(viewed.transform, 40f);
            NativeUi.Button(row2, "Refresh", () => _w.RefreshViewedLoadout(silent: false), 40f);
            NativeUi.Button(row2, "Copy to clipboard", () => _w.CopyViewedLoadout(), 40f);

            _cEquip = NativeUi.Button(viewed.transform, "", () => _w.EquipViewed(), 44f);
        }

        private void RefreshCurrent()
        {
            var hasViewed = !string.IsNullOrEmpty(_w._viewedOwner);
            SetText(_cMine, _w._myLoadoutText);
            SetText(_cViewedHead, hasViewed ? "VIEWED PROFILE: " + _w._viewedOwner.ToUpperInvariant() : "VIEWED PROFILE: NONE OPEN");
            SetText(_cViewed, _w._viewedLoadoutText);
            _cEquip.SetLabel(hasViewed ? $"Equip {_w._viewedOwner}'s loadout" : "Equip this loadout (open a profile first)");
            _cEquip.SetInteractable(hasViewed);
        }

        private static void SetText(TextMeshProUGUI label, string text)
        {
            if (label != null && label.text != (text ?? "")) label.text = text ?? "";
        }


        private void BuildMine(Transform p)
        {
            NativeUi.Clear(p);
            if (!LoadoutsFeature.EnableSharing)
            {
                var off = ToolStyle.AddCard(p);
                NativeUi.Body(off.transform, "Sharing is switched off (EnableSharing in Plugin.cs).");
                return;
            }

            var nc = _w.SelectedCombatCount();
            var ns = _w.SelectedSkillCount();
            var account = string.IsNullOrEmpty(SkillLoadoutCapture.CurrentAccount) ? "not logged in" : SkillLoadoutCapture.CurrentAccount;
            ToolStyle.AddHeaderCard(p, "My Loadouts", "Account: " + account, (nc + ns).ToString(), "selected to copy");

            var top = ToolStyle.AddCard(p);
            ToolStyle.AddSectionLabel(top.transform, "STATUS");
            NativeUi.Body(top.transform, StatusLines(), NativeUi.TextMain);

            var row = NativeUi.Row(top.transform, 40f);
            if (SkillLoadoutCapture.Sweeping)
            {
                NativeUi.Button(row, "Stop scanning", () => SkillLoadoutCapture.StopSweep(), 40f);
            }
            else
            {
                NativeUi.Button(row, "Scan my skill slots", () =>
                {
                    if (SkillLoadoutCapture.StartSweep(out var msg)) _w.Log("Scanning your skill slots - it flips through the Loadouts page dropdown, then goes back to the one you had open.");
                    else _w.Log(msg);
                }, 40f);
                NativeUi.Button(row, "Refresh", () => _w.RefreshMyLoadouts(), 40f);
            }

            var copy = NativeUi.Button(top.transform, $"Copy selected loadouts  ({nc} combat, {ns} skill)", () => _w.CopySelectedLoadouts(), 44f);
            copy.SetInteractable(nc + ns > 0);

            // combat
            var combat = ToolStyle.AddCard(p);
            Section(combat.transform, _w._combatSectionOpen, $"Combat loadouts  ({nc} of {_w._myCombat.Count} selected)", () => _w._combatSectionOpen = !_w._combatSectionOpen);
            if (_w._combatSectionOpen)
            {
                if (_w._myCombat.Count == 0) NativeUi.Body(combat.transform, "(none read yet - open the Combat loadouts screen once)");
                else
                {
                    SelectButtons(combat.transform, on => _w.SetAll(true, on));
                    foreach (var e in _w._myCombat)
                        PickRow(combat.transform, _w._unselected, _w._open, LoadoutWindow.CombatKey(e), string.IsNullOrWhiteSpace(e.name) ? "(unnamed)" : e.name, e.items, 0, null);
                }
            }

            // skill
            var skillWithItems = 0;
            foreach (var e in _w._mySkill) if (e.items.Count > 0) skillWithItems++;
            var skill = ToolStyle.AddCard(p);
            Section(skill.transform, _w._skillSectionOpen, $"Skill loadouts  ({ns} of {skillWithItems} selected)", () => _w._skillSectionOpen = !_w._skillSectionOpen);
            if (_w._skillSectionOpen)
            {
                if (_w._mySkill.Count == 0) NativeUi.Body(skill.transform, "(none scanned yet - open the Loadouts page and press Scan my skill slots)");
                else
                {
                    SelectButtons(skill.transform, on => _w.SetAll(false, on));
                    foreach (var e in _w._mySkill)
                        PickRow(skill.transform, _w._unselected, _w._open, LoadoutWindow.SkillKey(e), $"{e.slot + 1}. {e.name}", e.items, 0, null);
                }
            }
        }

        private static string StatusLines()
        {
            var lines = LoadoutWindow.SharingStatus().Split('\n');
            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                if (line.StartsWith("Account:", StringComparison.Ordinal)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(line);
            }
            return sb.ToString();
        }


        private void BuildImport(Transform p)
        {
            NativeUi.Clear(p);

            var nc = 0;
            var ns = 0;
            var bundle = _w._sharedBundle;
            if (bundle != null && LoadoutsFeature.EnableSharing) { nc = _w.SelectedImportCount(true); ns = _w.SelectedImportCount(false); }
            ToolStyle.AddHeaderCard(p, "Import loadouts", "Paste a loadout code, or a set of loadouts someone shared",
                bundle != null ? (nc + ns).ToString() : "", bundle != null ? "selected to import" : "");

            var single = ToolStyle.AddCard(p);
            ToolStyle.AddSectionLabel(single.transform, "SINGLE LOADOUT");
            NativeUi.Body(single.transform, string.IsNullOrEmpty(_w._importCode) ? "(nothing pasted yet)" : Shorten(_w._importCode),
                string.IsNullOrEmpty(_w._importCode) ? NativeUi.Muted : NativeUi.TextMain);
            var row = NativeUi.Row(single.transform, 40f);
            NativeUi.Button(row, "Paste from clipboard", () => _w.PasteSingleCode(), 40f);
            NativeUi.Button(row, "Equip this code", () => _w.EquipCode(_w._importCode), 40f);

            if (!LoadoutsFeature.EnableSharing) return;

            var set = ToolStyle.AddCard(p);
            ToolStyle.AddSectionLabel(set.transform, "SET OF LOADOUTS");
            NativeUi.Button(set.transform, "Paste share code", () => _w.PasteSharedCode(), 40f);

            if (bundle == null)
            {
                NativeUi.Body(set.transform, "Copy a share code made with \"Copy selected loadouts\", then press Paste share code.");
                return;
            }

            NativeUi.Body(set.transform, $"Loaded from {_w._sharedSource}. Tick the loadouts you want:", NativeUi.TextMain);

            var combat = ToolStyle.AddCard(p);
            Section(combat.transform, _w._impCombatOpen, $"Combat loadouts  ({nc} of {bundle.combat.Count} selected)", () => _w._impCombatOpen = !_w._impCombatOpen);
            if (_w._impCombatOpen)
            {
                if (bundle.combat.Count == 0) NativeUi.Body(combat.transform, "(none in this code)");
                else
                {
                    SelectButtons(combat.transform, on => _w.SetImportAll(true, on));
                    for (var i = 0; i < bundle.combat.Count; i++)
                    {
                        var e = bundle.combat[i];
                        var key = "c" + i;
                        PickRow(combat.transform, _w._impUnselected, _w._impOpen, key, string.IsNullOrWhiteSpace(e.name) ? "(unnamed)" : e.name, e.items, _w.MissingFor(key), _w.ReasonsFor(key));
                    }
                }
            }

            var skill = ToolStyle.AddCard(p);
            Section(skill.transform, _w._impSkillOpen, $"Skill loadouts  ({ns} of {bundle.skill.Count} selected)", () => _w._impSkillOpen = !_w._impSkillOpen);
            if (_w._impSkillOpen)
            {
                if (bundle.skill.Count == 0) NativeUi.Body(skill.transform, "(none in this code)");
                else
                {
                    SelectButtons(skill.transform, on => _w.SetImportAll(false, on));
                    for (var i = 0; i < bundle.skill.Count; i++)
                    {
                        var e = bundle.skill[i];
                        var key = "s" + i;
                        PickRow(skill.transform, _w._impUnselected, _w._impOpen, key, string.IsNullOrWhiteSpace(e.name) ? $"Loadout {e.slot + 1}" : e.name, e.items, _w.MissingFor(key), _w.ReasonsFor(key));
                    }
                }
            }

            var go = ToolStyle.AddCard(p);
            ToolStyle.AddSectionLabel(go.transform, "OPTIONS");
            ToggleOption(go.transform, "Also import loadouts that are missing items (default: skip them)", _w._allowPartial, () => _w._allowPartial = !_w._allowPartial);
            ToggleOption(go.transform, "Overwrite skill slots that already hold items if there aren't enough free ones", _w._overwriteSkill, () => _w._overwriteSkill = !_w._overwriteSkill);

            var import = NativeUi.Button(go.transform, $"Import selected  ({nc} combat, {ns} skill)", () => _w.ImportSelected(), 44f);
            import.SetInteractable(nc + ns > 0);

            if (CombatImporter.Busy)
                NativeUi.Button(go.transform, "Cancel combat import", () => { _w._pendingSkill = null; CombatImporter.Cancel(); }, 36f);
            else if (SkillLoadoutImporter.Busy)
                NativeUi.Button(go.transform, "Cancel skill import", () => SkillLoadoutImporter.Cancel(), 36f);
        }

        private static string Shorten(string code)
        {
            return code.Length > 240 ? code.Substring(0, 240) + $"...  ({code.Length} characters)" : code;
        }


        private void BuildLog(Transform p)
        {
            NativeUi.Clear(p);
            ToolStyle.AddHeaderCard(p, "Log", _w._log.Count == 0 ? "Nothing yet" : $"{_w._log.Count} message(s), newest first", "", "");

            var card = ToolStyle.AddCard(p);
            if (_w._log.Count == 0)
            {
                NativeUi.Body(card.transform, "(nothing yet)");
                return;
            }

            NativeUi.Button(card.transform, "Clear log", () => { _w._log.Clear(); _w.Version++; }, 38f);
            var sb = new StringBuilder();
            for (var i = _w._log.Count - 1; i >= 0; i--) sb.Append(_w._log[i]).Append('\n');   // newest first
            NativeUi.Body(card.transform, sb.ToString().TrimEnd('\n'), NativeUi.TextMain);
        }
    }
}
