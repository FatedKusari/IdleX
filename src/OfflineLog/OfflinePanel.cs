using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using IdleX.Loadouts;
using IdleX.Menu;
using Scripts.Shared.Data.Content.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IdleX.OfflineLog
{
    internal sealed class OfflinePanel
    {
        private static readonly string[] TabNames = { "All", "Skilling", "Combat", "Pets" };
        private static readonly string[] TabKinds = { null, "Skilling", "Combat", "Pet" };
        private static readonly string[] KindOrder = { "Skilling", "Combat", "Pet" };
        private const string KillsPrefix = "Defeated: ";

        private const float CellW = 64f, CellH = 74f;
        private const float PetColumnW = 340f;
        private const int MaxTotalSessions = 40;

        private static readonly Color HeaderBg = new Color32(20, 68, 80, 255);
        private static readonly Color BlockBg = new Color32(16, 52, 62, 255);
        private static readonly Color TableBg = new Color32(12, 42, 51, 255);
        private static readonly Color GainedBg = new Color32(22, 78, 88, 255);
        private static readonly Color SpentBg = new Color32(72, 46, 52, 255);
        private static readonly Color PetBlue = new Color32(130, 190, 240, 255);
        private static readonly Color DarkText = new Color32(8, 38, 46, 255);
        private static readonly Color SessionRow = new Color32(16, 58, 68, 255);
        private static readonly Color SessionPicked = new Color32(30, 104, 112, 255);
        private static readonly Color TipOuter = new Color32(34, 126, 112, 250);
        private static readonly Color TipInner = new Color32(22, 100, 90, 255);

        private static readonly Regex NameCount = new Regex(@"^(.*?)(?: x([\d,]+))?$", RegexOptions.Compiled);
        private static readonly Regex NoteTotal = new Regex(@"^(.*?): ([\d,]+)$", RegexOptions.Compiled);

        private sealed class HoverTarget { public RectTransform Rect; public int ItemId; public string Title; public string Amount; }
        private sealed class Clickable { public RectTransform Rect; public Action Action; }
        private sealed class PendingIcon { public int Id; public Image Icon; public GameObject Fallback; }

        private sealed class Tally
        {
            public readonly List<string> Keys = new List<string>();
            private readonly Dictionary<string, long> _values = new Dictionary<string, long>();

            public int Count => Keys.Count;
            public long Get(string key) => _values[key];

            public void Add(string key, long amount)
            {
                if (!_values.ContainsKey(key)) { _values[key] = 0; Keys.Add(key); }
                _values[key] += amount;
            }

            public List<string> ByAmount()
            {
                var list = new List<string>(Keys);
                list.Sort((a, b) => _values[b].CompareTo(_values[a]));
                return list;
            }
        }

        private static readonly Dictionary<string, Sprite> SkillSprites = new Dictionary<string, Sprite>();
        private static bool _skillIconsBroken;

        private readonly OfflineWindow _owner;
        private readonly List<HoverTarget> _hover = new List<HoverTarget>();
        private readonly List<PendingIcon> _pending = new List<PendingIcon>();
        private readonly List<int> _days = new List<int>();
        private NativeWindow _win;
        private UiButton _totalButton, _prevButton, _nextButton;
        private TextMeshProUGUI _scopeLabel;
        private int _tab;
        private bool _total;
        private int _day;
        private long _sig;
        private int _lastTab = -1;
        private bool _wasVisible;
        private RectTransform _canvasRect, _tipRect;
        private Image _tipIcon;
        private TextMeshProUGUI _tipAmount, _tipTitle, _tipSub;
        private GameObject _tipLeft, _tipSubBox;
        private HoverTarget _tipFor;
        private bool _sessionsOpen;
        private long _selected;
        private readonly List<Clickable> _clickables = new List<Clickable>();
        private Clickable _pressedClick;
        private Vector2 _pressAt;
        private float _lastClick;

        public OfflinePanel(OfflineWindow owner) { _owner = owner; }

        public void SetVisible(bool visible)
        {
            if (_win == null)
            {
                if (!visible) return;
                _win = new NativeWindow("Offline History", TabNames, 306, new Vector2(940f, 860f), new Vector2(520f, 440f),
                    () => { _owner.Visible = false; }, index => { _tab = index; _sig = 0; });
                _win.Build();
                BuildScopeBar();
                BuildTooltip();
            }
            _win.SetVisible(visible);
            if (!visible) HideTip();

            if (visible && !_wasVisible) _sig = 0;
            _wasVisible = visible;
        }

        public void Destroy()
        {
            if (_win != null) _win.Destroy();
            _win = null;
            _hover.Clear();
            _pending.Clear();
        }

        public void Tick()
        {
            _win.KeepOnScreen();

            var sig = Signature();
            if (sig != _sig)
            {
                _sig = sig;
                Refresh();
            }

            FillIcons();
            UpdateHover();
            HandleClicks();
        }

        private long Signature()
        {
            unchecked
            {
                OfflineStore.Current();
                long h = 17;
                h = h * 31 + _tab;
                h = h * 31 + OfflineStore.Version;
                h = h * 31 + (_total ? 1 : 0);
                h = h * 31 + _day;
                return h;
            }
        }

        private void Refresh()
        {
            _win.SetTab(_tab, i => TabNames[i]);
            if (_lastTab != _tab) { _lastTab = _tab; _win.ResetScroll(); }

            BuildPage(_win.Page(_tab), _tab);
        }


        private void BuildScopeBar()
        {
            var row = NativeUi.New("Scope", _win.Window);
            var layout = NativeUi.Horizontal(row, 6f);
            layout.childForceExpandWidth = false;
            NativeUi.Height(row, 40f);

            _totalButton = NativeUi.Button(row.transform, "Total", () => { _total = !_total; _selected = 0; _sig = 0; }, 40f, 120f);
            _prevButton = NativeUi.Button(row.transform, "<", () => StepDay(1), 40f, 52f);

            var label = NativeUi.New("Day", row.transform);
            NativeUi.Rounded(label, NativeUi.RowBg, 6f);
            NativeUi.GetOrAdd<LayoutElement>(label).flexibleWidth = 1f;
            _scopeLabel = NativeUi.Text(label.transform, "", 19f, NativeUi.TextMain, TextAlignmentOptions.Center);
            _scopeLabel.fontStyle = FontStyles.Bold;
            _scopeLabel.enableWordWrapping = false;
            NativeUi.Stretch(_scopeLabel.rectTransform);

            _nextButton = NativeUi.Button(row.transform, ">", () => StepDay(-1), 40f, 52f);
            row.transform.SetSiblingIndex(2);
        }

        private void StepDay(int older)
        {
            if (_total || _days.Count == 0) return;
            var index = _days.IndexOf(_day);
            if (index < 0) index = 0;
            index = Mathf.Clamp(index + older, 0, _days.Count - 1);
            _day = _days[index];
            _selected = 0;
            _sig = 0;
        }

        private void UpdateScopeBar(string text)
        {
            if (_scopeLabel == null) return;
            if (_scopeLabel.text != text) _scopeLabel.text = text;

            _totalButton.Image.color = _total ? NativeUi.Accent : NativeUi.ButtonBg;
            _totalButton.Label.color = _total ? DarkText : Color.white;

            var index = _days.IndexOf(_day);
            _prevButton.SetInteractable(!_total && index >= 0 && index < _days.Count - 1);
            _nextButton.SetInteractable(!_total && index > 0);
        }

        private void UpdateHover()
        {
            if (_tipRect == null) return;

            var mouse = (Vector2)Input.mousePosition;
            HoverTarget hit = null;
            if (RectTransformUtility.RectangleContainsScreenPoint(_win.Viewport, mouse, null))
            {
                foreach (var target in _hover)
                {
                    if (target.Rect == null || !RectTransformUtility.RectangleContainsScreenPoint(target.Rect, mouse, null)) continue;
                    hit = target;
                    break;
                }
            }

            if (hit == null) { HideTip(); return; }

            if (hit != _tipFor)
            {
                _tipFor = hit;
                FillTip(hit);
                _tipRect.gameObject.SetActive(true);
                _tipRect.SetAsLastSibling();
                LayoutRebuilder.ForceRebuildLayoutImmediate(_tipRect);
            }
            PositionTip(mouse);
        }

        private void AddClickable(GameObject go, Graphic background, Action action)
        {
            var button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            button.onClick.AddListener((UnityAction)(() => Activate(action)));

            _clickables.Add(new Clickable { Rect = go.GetComponent<RectTransform>(), Action = action });
        }

        private void Activate(Action action)
        {
            if (Time.unscaledTime - _lastClick < 0.3f) return;
            _lastClick = Time.unscaledTime;
            action();
        }

        private void HandleClicks()
        {
            var mouse = (Vector2)Input.mousePosition;
            Clickable over = null;
            if (_clickables.Count > 0 && RectTransformUtility.RectangleContainsScreenPoint(_win.Viewport, mouse, null))
            {
                foreach (var click in _clickables)
                {
                    if (click.Rect == null || !RectTransformUtility.RectangleContainsScreenPoint(click.Rect, mouse, null)) continue;
                    over = click;
                    break;
                }
            }

            if (Input.GetMouseButtonDown(0))
            {
                _pressedClick = over;
                _pressAt = mouse;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                if (_pressedClick != null && _pressedClick == over && (mouse - _pressAt).sqrMagnitude < 400f) Activate(over.Action);
                _pressedClick = null;
            }
        }

        private void BuildTooltip()
        {
            _canvasRect = _win.Root.GetComponent<RectTransform>();

            var go = NativeUi.New("Tooltip", _win.Root.transform);
            _tipRect = go.GetComponent<RectTransform>();
            _tipRect.anchorMin = new Vector2(0.5f, 0.5f);
            _tipRect.anchorMax = new Vector2(0.5f, 0.5f);
            _tipRect.pivot = new Vector2(0f, 1f);

            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            NativeUi.Rounded(go, TipOuter, 10f);
            var layout = NativeUi.Horizontal(go, 10f);
            layout.padding = new RectOffset(10, 12, 10, 10);
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.UpperLeft;
            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tipLeft = NativeUi.New("Left", go.transform);
            var left = NativeUi.Vertical(_tipLeft, 2f);
            left.childAlignment = TextAnchor.UpperCenter;
            left.childForceExpandHeight = false;
            var iconGo = NativeUi.New("Icon", _tipLeft.transform);
            NativeUi.Width(iconGo, 54f);
            NativeUi.Height(iconGo, 54f);
            _tipIcon = iconGo.AddComponent<Image>();
            _tipIcon.preserveAspect = true;
            _tipIcon.raycastTarget = false;
            _tipAmount = NativeUi.Text(_tipLeft.transform, "", 19f, Color.white, TextAlignmentOptions.Center);
            _tipAmount.fontStyle = FontStyles.Bold;
            _tipAmount.enableWordWrapping = false;

            var right = NativeUi.New("Right", go.transform);
            var rightLayout = NativeUi.Vertical(right, 4f);
            rightLayout.childForceExpandHeight = false;

            var nameBox = NativeUi.New("Name", right.transform);
            NativeUi.Rounded(nameBox, TipInner, 8f);
            var nameLayout = NativeUi.Vertical(nameBox, 0f);
            nameLayout.padding = new RectOffset(14, 14, 8, 8);
            _tipTitle = NativeUi.Text(nameBox.transform, "", 22f, Color.white, TextAlignmentOptions.MidlineLeft);
            _tipTitle.fontStyle = FontStyles.Bold;
            _tipTitle.enableWordWrapping = false;

            _tipSubBox = NativeUi.New("Detail", right.transform);
            NativeUi.Rounded(_tipSubBox, TipInner, 8f);
            var subLayout = NativeUi.Vertical(_tipSubBox, 0f);
            subLayout.padding = new RectOffset(14, 14, 6, 6);
            _tipSub = NativeUi.Text(_tipSubBox.transform, "", 18f, new Color(0.86f, 0.96f, 0.93f, 1f), TextAlignmentOptions.MidlineLeft);
            _tipSub.enableWordWrapping = false;

            go.SetActive(false);
        }

        private void FillTip(HoverTarget target)
        {
            Sprite sprite = null;
            try
            {
                if (target.ItemId > 0) sprite = InventoryLayout.Icons.Get(target.ItemId);
            }
            catch (Exception) { }

            _tipIcon.sprite = sprite;
            _tipIcon.gameObject.SetActive(sprite != null);

            var hasAmount = !string.IsNullOrEmpty(target.Amount);
            _tipAmount.gameObject.SetActive(hasAmount);
            _tipAmount.text = hasAmount ? target.Amount : "";
            _tipLeft.SetActive(sprite != null || hasAmount);

            _tipTitle.text = target.Title ?? "";
            _tipSubBox.SetActive(false);
        }

        private void PositionTip(Vector2 mouse)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, mouse, null, out var local)) return;

            var rect = _canvasRect.rect;
            var at = local - rect.center;
            var size = _tipRect.rect.size;
            var half = rect.size / 2f;

            var pos = at + new Vector2(18f, -22f);
            if (pos.x + size.x > half.x - 6f) pos.x = at.x - 18f - size.x;
            if (pos.y - size.y < -half.y + 6f) pos.y = at.y + 22f + size.y;
            pos.x = Mathf.Max(pos.x, -half.x + 6f);
            pos.y = Mathf.Min(pos.y, half.y - 6f);
            _tipRect.anchoredPosition = pos;
        }

        private void HideTip()
        {
            _tipFor = null;
            if (_tipRect != null && _tipRect.gameObject.activeSelf) _tipRect.gameObject.SetActive(false);
        }

        private void FillIcons()
        {
            if (_pending.Count == 0) return;
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                var item = _pending[i];
                if (item.Icon == null) { _pending.RemoveAt(i); continue; }

                var sprite = InventoryLayout.Icons.Get(item.Id);
                if (sprite != null)
                {
                    item.Icon.sprite = sprite;
                    item.Icon.enabled = true;
                    _pending.RemoveAt(i);
                }
                else if (!InventoryLayout.Icons.IsPending(item.Id))
                {
                    if (item.Fallback != null) item.Fallback.SetActive(true);
                    _pending.RemoveAt(i);
                }
            }
        }

        private void BuildPage(Transform page, int tab)
        {
            NativeUi.Clear(page);
            _hover.Clear();
            _pending.Clear();
            _clickables.Clear();
            _pressedClick = null;
            HideTip();

            var data = OfflineStore.Current();
            var kind = TabKinds[tab];

            var relevant = new List<OfflineSession>();
            foreach (var session in data.Sessions)
                if (kind == null || HasKind(session, kind)) relevant.Add(session);

            _days.Clear();
            for (var i = relevant.Count - 1; i >= 0; i--)
            {
                var key = DayKey(relevant[i].T);
                if (!_days.Contains(key)) _days.Add(key);
            }
            if (!_total && (_day == 0 || !_days.Contains(_day))) _day = _days.Count > 0 ? _days[0] : 0;

            if (relevant.Count == 0)
            {
                UpdateScopeBar("Nothing logged yet");
                NativeUi.Body(page, data.Sessions.Count == 0
                    ? "Nothing logged yet. The next time you log in after being away, what the offline progress popup reports is saved here."
                    : "Nothing of this kind has been logged.");
                return;
            }

            var scope = new List<OfflineSession>();
            foreach (var session in relevant)
                if (_total || DayKey(session.T) == _day) scope.Add(session);

            OfflineSession selected = null;
            if (_selected != 0)
            {
                foreach (var session in scope)
                {
                    if (session.T != _selected) continue;
                    selected = session;
                    break;
                }
            }
            if (selected == null) _selected = 0;

            var blocks = Merge(selected != null ? new List<OfflineSession> { selected } : scope, kind);

            string title, subtitle, barText;
            if (_total)
            {
                title = "All time";
                subtitle = $"{scope.Count} offline session{(scope.Count == 1 ? "" : "s")} on {_days.Count} day{(_days.Count == 1 ? "" : "s")}   -   " +
                           DayText(_days[_days.Count - 1], false) + " to " + DayText(_days[0], false);
                barText = "All time  -  " + scope.Count + " session" + (scope.Count == 1 ? "" : "s");
            }
            else
            {
                title = DayText(_day, true);
                subtitle = $"{scope.Count} offline session{(scope.Count == 1 ? "" : "s")}   -   away {Duration(AwayTotal(scope))} in total";
                barText = title;
            }
            UpdateScopeBar(barText);

            if (selected != null)
            {
                var at = DateTimeOffset.FromUnixTimeSeconds(selected.T).ToLocalTime();
                title = at.ToString("HH:mm") + "  -  " + at.ToString("ddd d MMM yyyy");
                subtitle = (selected.AwaySeconds > 0 ? "Away for " + Duration(selected.AwaySeconds) : "Offline progress")
                           + "   -   one session";
            }

            AddScopeHeader(page, title, subtitle, blocks, kind);
            AddSessionList(page, scope, kind);

            var main = new List<OfflineBlock>();
            var pets = new List<OfflineBlock>();
            foreach (var block in blocks) (block.Kind == "Pet" ? pets : main).Add(block);

            if (main.Count == 0 || pets.Count == 0)
            {
                foreach (var block in blocks) AddBlock(page, block);
                return;
            }

            var columns = NativeUi.New("Columns", page);
            var columnsLayout = NativeUi.Horizontal(columns, 10f);
            columnsLayout.childForceExpandWidth = false;
            columnsLayout.childForceExpandHeight = false;
            columnsLayout.childAlignment = TextAnchor.UpperLeft;

            var left = NativeUi.New("Main", columns.transform);
            var leftLayout = NativeUi.Vertical(left, 10f);
            leftLayout.childForceExpandHeight = false;
            var leftElement = NativeUi.GetOrAdd<LayoutElement>(left);
            leftElement.minWidth = 240f;
            leftElement.preferredWidth = 240f;
            leftElement.flexibleWidth = 1f;

            var right = NativeUi.New("Pets", columns.transform);
            var rightLayout = NativeUi.Vertical(right, 10f);
            rightLayout.childForceExpandHeight = false;
            var rightElement = NativeUi.GetOrAdd<LayoutElement>(right);
            rightElement.minWidth = PetColumnW;
            rightElement.preferredWidth = PetColumnW;
            rightElement.flexibleWidth = 0f;

            foreach (var block in main) AddBlock(left.transform, block);
            foreach (var block in pets) AddBlock(right.transform, block);
        }

        private static bool HasKind(OfflineSession session, string kind)
        {
            foreach (var block in session.Blocks)
                if (block.Kind == kind) return true;
            return false;
        }

        private static int DayKey(long unixSeconds)
        {
            var local = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToLocalTime();
            return local.Year * 10000 + local.Month * 100 + local.Day;
        }

        private static string DayText(int key, bool relative)
        {
            var date = new DateTime(key / 10000, key / 100 % 100, key % 100);
            var text = date.ToString("ddd d MMM yyyy");
            if (!relative) return text;
            if (date == DateTime.Today) return "Today  -  " + text;
            if (date == DateTime.Today.AddDays(-1)) return "Yesterday  -  " + text;
            return text;
        }

        private static int AwayTotal(List<OfflineSession> sessions)
        {
            long total = 0;
            foreach (var session in sessions) total += session.AwaySeconds;
            return (int)Math.Min(int.MaxValue, total);
        }

        private static List<OfflineBlock> Merge(List<OfflineSession> sessions, string kind)
        {
            var result = new List<OfflineBlock>();
            foreach (var k in KindOrder)
            {
                if (kind != null && kind != k) continue;

                OfflineBlock total = null;
                var tasks = new Tally();
                var whats = new List<string>();
                var kills = new Tally();
                var sums = new Tally();
                var texts = new Tally();
                var unknownLevels = new HashSet<string>();

                foreach (var session in sessions)
                {
                    foreach (var block in session.Blocks)
                    {
                        if (block.Kind != k) continue;
                        if (total == null) total = new OfflineBlock { Kind = k };

                        foreach (var gain in block.Skills)
                        {
                            OfflineSkillGain mine = null;
                            foreach (var existing in total.Skills)
                                if (existing.Skill == gain.Skill) { mine = existing; break; }
                            if (mine == null) { mine = new OfflineSkillGain { Skill = gain.Skill }; total.Skills.Add(mine); }

                            mine.Xp += gain.Xp;
                            if (gain.From <= 0 || gain.To <= 0) unknownLevels.Add(gain.Skill);
                            if (mine.From == 0 && gain.From > 0) mine.From = gain.From;   // where the first known session started
                            if (gain.To > 0) mine.To = gain.To;                           // and where the latest one ended
                        }

                        foreach (var kv in block.Gained) AddTo(total.Gained, kv.Key, kv.Value);
                        foreach (var kv in block.Spent) AddTo(total.Spent, kv.Key, kv.Value);

                        if (!string.IsNullOrEmpty(block.What))
                        {
                            if (k == "Skilling")
                            {
                                foreach (var part in block.What.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    var match = NameCount.Match(part.Trim());
                                    tasks.Add(match.Groups[1].Value, ParseCount(match.Groups[2]));
                                }
                            }
                            else if (!whats.Contains(block.What)) whats.Add(block.What);
                        }

                        foreach (var note in block.Notes)
                        {
                            if (note.StartsWith(KillsPrefix, StringComparison.Ordinal))
                            {
                                foreach (var part in note.Substring(KillsPrefix.Length).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    var match = NameCount.Match(part.Trim());
                                    kills.Add(match.Groups[1].Value, ParseCount(match.Groups[2]));
                                }
                                continue;
                            }

                            var numbered = NoteTotal.Match(note);
                            if (numbered.Success) sums.Add(numbered.Groups[1].Value, ParseCount(numbered.Groups[2]));
                            else texts.Add(note, 1);
                        }
                    }
                }

                if (total == null) continue;

                foreach (var gain in total.Skills)
                    if (unknownLevels.Contains(gain.Skill) && k != "Pet") { gain.From = 0; gain.To = 0; }
                if (k != "Pet") total.Skills.Sort((a, b) => b.Xp.CompareTo(a.Xp));

                if (k == "Skilling")
                {
                    var parts = new List<string>();
                    foreach (var name in tasks.ByAmount())
                    {
                        var count = tasks.Get(name);
                        parts.Add(count > 0 ? name + " x" + count.ToString("N0") : name);
                    }
                    total.What = string.Join(", ", parts);
                }
                else total.What = string.Join(", ", whats);

                if (kills.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var name in kills.ByAmount()) parts.Add(name + " x" + kills.Get(name).ToString("N0"));
                    total.Notes.Add(KillsPrefix + string.Join(", ", parts));
                }
                foreach (var label in sums.Keys) total.Notes.Add(label + ": " + sums.Get(label).ToString("N0"));
                foreach (var text in texts.Keys) total.Notes.Add(texts.Get(text) > 1 ? text + " (x" + texts.Get(text) + ")" : text);

                result.Add(total);
            }
            return result;
        }

        private static long ParseCount(Group group)
        {
            if (!group.Success) return 0;
            long.TryParse(group.Value.Replace(",", ""), out var value);
            return value;
        }

        private static void AddTo(Dictionary<int, int> map, int id, int amount)
        {
            map.TryGetValue(id, out var have);
            var sum = (long)have + amount;
            map[id] = (int)Math.Min(int.MaxValue, sum);
        }


        private void AddScopeHeader(Transform page, string title, string subtitle, List<OfflineBlock> blocks, string kind)
        {
            var card = NativeUi.New("Scope", page);
            NativeUi.Rounded(card, HeaderBg, 10f);
            NativeUi.Height(card, 72f);
            var row = NativeUi.Horizontal(card, 12f);
            row.padding = new RectOffset(18, 18, 8, 8);
            row.childForceExpandWidth = false;

            var left = NativeUi.New("Title", card.transform);
            var leftLayout = NativeUi.Vertical(left, 1f);
            leftLayout.childForceExpandHeight = false;
            var leftElement = NativeUi.GetOrAdd<LayoutElement>(left);
            leftElement.flexibleWidth = 1f;
            leftElement.minWidth = 0f;
            var heading = NativeUi.Text(left.transform, title, 23f, NativeUi.TextMain, TextAlignmentOptions.TopLeft);
            heading.fontStyle = FontStyles.Bold;
            heading.enableWordWrapping = false;
            var sub = NativeUi.Text(left.transform, subtitle, 15f, NativeUi.Muted, TextAlignmentOptions.TopLeft);
            sub.enableWordWrapping = false;
            sub.overflowMode = TextOverflowModes.Ellipsis;

            Totals(blocks, kind, out var xp, out var itemTypes);
            var right = NativeUi.New("Totals", card.transform);
            var rightLayout = NativeUi.Vertical(right, 1f);
            rightLayout.childAlignment = TextAnchor.UpperRight;
            rightLayout.childForceExpandHeight = false;
            NativeUi.GetOrAdd<LayoutElement>(right).flexibleWidth = 0f;
            if (xp > 0d)
            {
                var xpText = NativeUi.Text(right.transform, "+" + Supplies.Icons.Short((long)xp) + (kind == "Pet" ? " pet XP" : " XP"),
                    22f, NativeUi.Accent, TextAlignmentOptions.TopRight);
                xpText.fontStyle = FontStyles.Bold;
                xpText.enableWordWrapping = false;
            }
            if (itemTypes > 0)
            {
                var items = NativeUi.Text(right.transform, $"{itemTypes} item type{(itemTypes == 1 ? "" : "s")} received",
                    15f, NativeUi.Muted, TextAlignmentOptions.TopRight);
                items.enableWordWrapping = false;
            }
        }

        private static void Totals(List<OfflineBlock> blocks, string kind, out double xp, out int itemTypes)
        {
            xp = 0d;
            var types = new HashSet<int>();
            foreach (var block in blocks)
            {
                if (kind == "Pet" || block.Kind != "Pet")   // pet XP is the pet's, not yours: only counted on the Pets tab
                    foreach (var gain in block.Skills) xp += gain.Xp;
                foreach (var id in block.Gained.Keys) types.Add(id);
            }
            itemTypes = types.Count;
        }

        private void AddSessionList(Transform page, List<OfflineSession> sessions, string kind)
        {
            var open = _sessionsOpen;

            var box = NativeUi.New("Sessions", page);
            NativeUi.Rounded(box, TableBg, 8f);
            var layout = NativeUi.Vertical(box, 3f);
            layout.padding = new RectOffset(6, 6, 6, open ? 10 : 6);

            var header = NativeUi.New("SessionsHeader", box.transform);
            var background = NativeUi.Rounded(header, HeaderBg, 6f);
            background.raycastTarget = true;
            NativeUi.Height(header, 40f);
            var row = NativeUi.Horizontal(header, 10f);
            row.padding = new RectOffset(12, 12, 3, 3);
            row.childForceExpandWidth = false;

            string barText;
            if (_selected != 0)
            {
                var at = DateTimeOffset.FromUnixTimeSeconds(_selected).ToLocalTime();
                barText = "SESSION   -   " + at.ToString(_total ? "ddd d MMM, HH:mm" : "HH:mm");
            }
            else barText = "SESSIONS   -   " + sessions.Count + "   (click one to see just its gains)";

            var title = NativeUi.Text(header.transform, barText, 15f, _selected != 0 ? NativeUi.Accent : NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
            title.fontStyle = FontStyles.Bold;
            title.enableWordWrapping = false;
            var titleElement = NativeUi.GetOrAdd<LayoutElement>(title.gameObject);
            titleElement.flexibleWidth = 1f;
            titleElement.minWidth = 0f;

            if (_selected != 0)
            {
                Action showAll = () => { _selected = 0; _sig = 0; };
                var back = NativeUi.Button(header.transform, "Show all", () => Activate(showAll), 30f, 100f);
                _clickables.Add(new Clickable { Rect = back.Go.GetComponent<RectTransform>(), Action = showAll });
            }

            var chevron = NativeUi.Text(header.transform, open ? "-" : "+", 24f, NativeUi.Accent, TextAlignmentOptions.MidlineRight);
            chevron.fontStyle = FontStyles.Bold;
            chevron.enableWordWrapping = false;
            NativeUi.Width(chevron.gameObject, 26f);

            AddClickable(header, background, () => { _sessionsOpen = !_sessionsOpen; _sig = 0; });

            if (!open) return;

            var shown = 0;
            for (var i = sessions.Count - 1; i >= 0; i--)   // latest first
            {
                if (shown++ >= MaxTotalSessions) break;
                var session = sessions[i];
                var chosen = session.T == _selected;
                var key = session.T;

                var line = NativeUi.New("Session", box.transform);
                var lineBackground = NativeUi.Rounded(line, chosen ? SessionPicked : SessionRow, 6f);
                lineBackground.raycastTarget = true;
                NativeUi.Height(line, 36f);
                var lineLayout = NativeUi.Horizontal(line, 10f);
                lineLayout.padding = new RectOffset(14, 14, 2, 2);
                lineLayout.childForceExpandWidth = false;
                AddClickable(line, lineBackground, () =>
                {
                    if (_selected == key) _selected = 0;
                    else { _selected = key; _sessionsOpen = false; } 
                    _sig = 0;
                });

                var when = DateTimeOffset.FromUnixTimeSeconds(session.T).ToLocalTime().ToString(_total ? "ddd d MMM, HH:mm" : "HH:mm");
                var text = session.AwaySeconds > 0 ? $"{when}   -   away for {Duration(session.AwaySeconds)}" : when;
                var label = NativeUi.Text(line.transform, text, 17f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
                label.enableWordWrapping = false;
                var labelElement = NativeUi.GetOrAdd<LayoutElement>(label.gameObject);
                labelElement.flexibleWidth = 1f;
                labelElement.minWidth = 0f;

                var xp = SessionXp(session, kind);
                if (xp > 0d)
                {
                    var gained = NativeUi.Text(line.transform, "+" + Supplies.Icons.Short((long)xp) + (kind == "Pet" ? " pet XP" : " XP"),
                        16f, NativeUi.Accent, TextAlignmentOptions.MidlineRight);
                    gained.fontStyle = FontStyles.Bold;
                    gained.enableWordWrapping = false;
                }
            }
            if (sessions.Count > MaxTotalSessions)
            {
                var more = NativeUi.Text(box.transform, $"...and {sessions.Count - MaxTotalSessions} older session(s)", 15f, NativeUi.Muted, TextAlignmentOptions.TopLeft);
                more.margin = new Vector4(12f, 0f, 0f, 0f);
            }
        }

        private static double SessionXp(OfflineSession session, string kind)
        {
            double xp = 0d;
            foreach (var block in session.Blocks)
            {
                if (kind != null && block.Kind != kind) continue;
                if (kind == "Pet" || block.Kind != "Pet")
                    foreach (var gain in block.Skills) xp += gain.Xp;
            }
            return xp;
        }

        private void AddBlock(Transform parent, OfflineBlock block)
        {
            var box = NativeUi.New("Block", parent);
            NativeUi.Rounded(box, BlockBg, 10f);
            var layout = NativeUi.Vertical(box, 8f);
            layout.padding = new RectOffset(14, 14, 12, 14);

            var title = NativeUi.New("Title", box.transform);
            var titleLayout = NativeUi.Horizontal(title, 10f);
            titleLayout.childForceExpandWidth = false;
            AddPill(title.transform, block.Kind);
            var heading = TitleText(block);
            if (!string.IsNullOrEmpty(heading))
            {
                var text = NativeUi.Text(title.transform, heading, 20f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
                text.fontStyle = FontStyles.Bold;
                NativeUi.GetOrAdd<LayoutElement>(text.gameObject).flexibleWidth = 1f;
            }

            if (block.Gained.Count > 0)
            {
                AddSection(box.transform, "RECEIVED", Count(block.Gained.Count));
                AddItemGrid(box.transform, block.Gained, GainedBg);
            }
            if (block.Spent.Count > 0)
            {
                AddSection(box.transform, "USED / LOST", Count(block.Spent.Count));
                AddItemGrid(box.transform, block.Spent, SpentBg);
            }
            if (block.Skills.Count > 0) AddXpLines(box.transform, block);

            foreach (var note in block.Notes)
            {
                var color = note.StartsWith("You died", StringComparison.Ordinal) ? NativeUi.Warn : NativeUi.Muted;
                NativeUi.Text(box.transform, FormatNote(note), 15f, color, TextAlignmentOptions.TopLeft);
            }
        }

        private static string CountFirst(string part)
        {
            part = part.Trim();
            var match = NameCount.Match(part);
            return match.Groups[2].Success ? "x" + match.Groups[2].Value + " " + match.Groups[1].Value : part;
        }

        private static string FormatNote(string note)
        {
            if (note.StartsWith(KillsPrefix, StringComparison.Ordinal))
            {
                var parts = new List<string>();
                foreach (var part in note.Substring(KillsPrefix.Length).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                    parts.Add(CountFirst(part));
                return KillsPrefix + string.Join(", ", parts);
            }
            if (note.StartsWith("Auto-", StringComparison.Ordinal))
                return Regex.Replace(note, @"(\d[\d,]*)x (?=\S)", "x$1 ");
            return note;
        }

        private static string Count(int n) => n + " item type" + (n == 1 ? "" : "s");

        private static string TitleText(OfflineBlock block)
        {
            switch (block.Kind)
            {
                case "Skilling":
                    return "";
                case "Combat":
                    return string.IsNullOrEmpty(block.What) ? "" : "Fighting " + block.What;
                default:
                    return block.What ?? "";
            }
        }

        private static Color KindColor(string kind) =>
            kind == "Combat" ? NativeUi.Warn : kind == "Pet" ? PetBlue : NativeUi.Accent;

        private static void AddPill(Transform parent, string kind)
        {
            var pill = NativeUi.New("Pill", parent);
            NativeUi.Rounded(pill, KindColor(kind), 7f);
            var layout = NativeUi.Vertical(pill, 0f);
            layout.padding = new RectOffset(10, 10, 3, 3);
            layout.childForceExpandWidth = false;
            NativeUi.GetOrAdd<LayoutElement>(pill).flexibleWidth = 0f;

            var label = NativeUi.Text(pill.transform, kind.ToUpperInvariant(), 13f, DarkText, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.enableWordWrapping = false;
        }

        private static void AddSection(Transform parent, string title, string extra)
        {
            var label = NativeUi.Text(parent, extra == null ? title : title + "   -   " + extra, 14f, NativeUi.Muted, TextAlignmentOptions.BottomLeft);
            label.fontStyle = FontStyles.Bold;
            NativeUi.GetOrAdd<LayoutElement>(label.gameObject).minHeight = 20f;
        }

        private void AddXpLines(Transform parent, OfflineBlock block)
        {
            var levelWord = block.Kind == "Pet" ? "Pet lvl" : "Lvl";
            var anyLevels = false;
            foreach (var gain in block.Skills)
                if (gain.From > 0 && gain.To > gain.From) anyLevels = true;

            var table = NativeUi.New("Xp", parent);
            var grid = table.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(anyLevels ? 300f : 214f, 38f);
            grid.spacing = new Vector2(8f, 2f);
            grid.padding = new RectOffset(4, 4, 2, 0);
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
            table.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (var gain in block.Skills)
            {
                var levels = gain.From > 0 && gain.To > gain.From ? $"{levelWord} {gain.From} -> {gain.To}" : "";
                AddXpLine(table.transform, gain, levels);
            }
        }

        private void AddXpLine(Transform parent, OfflineSkillGain gain, string levels)
        {
            var row = NativeUi.New("Xp", parent);
            var layout = NativeUi.Horizontal(row, 10f);
            layout.childForceExpandWidth = false;

            var icon = SkillSprite(gain.Skill);
            if (icon != null)
            {
                var iconGo = NativeUi.New("Icon", row.transform);
                NativeUi.Width(iconGo, 32f);
                NativeUi.Height(iconGo, 32f);
                var image = iconGo.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.sprite = icon;
            }
            else
            {
                var name = NativeUi.Text(row.transform, gain.Skill, 16f, NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
                name.enableWordWrapping = false;
                name.overflowMode = TextOverflowModes.Ellipsis;
                NativeUi.Width(name.gameObject, 90f);
            }

            var amount = NativeUi.Text(row.transform, $"{gain.Xp:N0} XP", 22f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            amount.enableWordWrapping = false;

            if (levels.Length == 0) return;
            var level = NativeUi.Text(row.transform, levels, 15f, NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
            level.enableWordWrapping = false;
            var levelElement = NativeUi.GetOrAdd<LayoutElement>(level.gameObject);
            levelElement.flexibleWidth = 1f;
            levelElement.minWidth = 0f;
        }

        private static Sprite SkillSprite(string skillName)
        {
            if (_skillIconsBroken) return null;
            if (SkillSprites.TryGetValue(skillName, out var cached) && cached != null) return cached;

            try
            {
                if (!Enum.TryParse(skillName, out Skill skill)) return null;
                var sprite = Popups.TaskQueuePopup.GetSkillIcon(skill);
                if (sprite != null) SkillSprites[skillName] = sprite;
                return sprite;
            }
            catch (Exception)
            {
                _skillIconsBroken = true;
                return null;
            }
        }

        private void AddItemGrid(Transform parent, Dictionary<int, int> items, Color panelColor)
        {
            var panel = NativeUi.New("Items", parent);
            NativeUi.Rounded(panel, panelColor, 8f);
            var grid = panel.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellW, CellH);
            grid.spacing = new Vector2(6f, 6f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var list = new List<KeyValuePair<int, int>>(items);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var entry in list) AddItemCell(panel.transform, entry.Key, entry.Value);
        }

        private void AddItemCell(Transform grid, int itemId, int amount)
        {
            var name = NiceNames.Item(Gear.NameOf(itemId));

            var cell = NativeUi.New("Item", grid);
            var background = NativeUi.Rounded(cell, NativeUi.ButtonBg, 8f);
            background.raycastTarget = true;

            // icon
            var iconGo = NativeUi.New("Icon", cell.transform);
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0f);
            iconRect.anchorMax = new Vector2(1f, 1f);
            iconRect.offsetMin = new Vector2(6f, 26f);
            iconRect.offsetMax = new Vector2(-6f, -5f);
            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;

            var fallback = NativeUi.Text(cell.transform, name, 11f, NativeUi.TextMain, TextAlignmentOptions.Center);
            fallback.overflowMode = TextOverflowModes.Ellipsis;
            NativeUi.Stretch(fallback.rectTransform);
            fallback.rectTransform.offsetMin = new Vector2(3f, 26f);
            fallback.rectTransform.offsetMax = new Vector2(-3f, -3f);
            fallback.gameObject.SetActive(false);

            // amount badge
            var badge = NativeUi.New("Amount", cell.transform);
            var badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0.06f, 0f);
            badgeRect.anchorMax = new Vector2(0.94f, 0f);
            badgeRect.pivot = new Vector2(0.5f, 0f);
            badgeRect.anchoredPosition = new Vector2(0f, 4f);
            badgeRect.sizeDelta = new Vector2(0f, 21f);
            NativeUi.Rounded(badge, NativeUi.Amber, 6f);
            var amountText = NativeUi.Text(badge.transform, Supplies.Icons.Short(amount), 14f, Color.white, TextAlignmentOptions.Center);
            amountText.fontStyle = FontStyles.Bold;
            amountText.enableWordWrapping = false;
            NativeUi.Stretch(amountText.rectTransform);

            _pending.Add(new PendingIcon { Id = itemId, Icon = icon, Fallback = fallback.gameObject });
            _hover.Add(new HoverTarget { Rect = cell.GetComponent<RectTransform>(), ItemId = itemId, Title = name, Amount = "x" + amount.ToString("N0") });
        }

        private static string Duration(int seconds)
        {
            var span = TimeSpan.FromSeconds(seconds);
            if (span.TotalDays >= 1d) return $"{(int)span.TotalDays}d {span.Hours}h";
            if (span.TotalHours >= 1d) return $"{(int)span.TotalHours}h {span.Minutes}m";
            if (span.TotalMinutes >= 1d) return $"{(int)span.TotalMinutes}m {span.Seconds}s";
            return $"{seconds}s";
        }
    }
}
