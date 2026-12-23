using System;
using System.Collections.Generic;
using System.Text;
using IdleX.Loadouts;
using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IdleX.Trades
{
    internal sealed class TradesPanel
    {
        private static readonly string[] TabNames = { "All", "Sent", "Received" };
        private const int MaxShown = 150;

        private readonly GameObject _root;
        private readonly UiButton[] _tabs = new UiButton[3];
        private ScrollRect _scroll;
        private RectTransform _page;
        private int _tab;
        private string _filter = "";
        private TMP_InputField _search;
        private long _sig;
        private int _lastTab = -1;

        private static readonly bool ShowCopyButton = false;

        public TradesPanel(GameObject root)
        {
            _root = root;
            var layout = NativeUi.Vertical(root, 6f);
            layout.padding = new RectOffset(0, 0, 16, 0);

            var row = NativeUi.Row(root.transform, 40f, 6f);
            row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 16, 0, 0);
            for (var i = 0; i < TabNames.Length; i++)
            {
                var index = i;
                _tabs[i] = NativeUi.Button(row, TabNames[i], () => { _tab = index; _sig = 0; }, 40f);
            }

            BuildSearch();

            NativeUi.BuildScroll(root.transform, out _scroll, out _, out _page);
            var element = _scroll.gameObject.AddComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.flexibleWidth = 1f;
        }

        public void SetVisible(bool visible)
        {
            if (_root == null) return;
            if (visible && !_root.activeSelf) _sig = 0;
            else if (!visible && _search != null) _search.DeactivateInputField();
            _root.SetActive(visible);
        }

        private void BuildSearch()
        {
            try
            {
                var row = NativeUi.New("Search", _root.transform);
                row.SetActive(false);
                NativeUi.Height(row, 40f);
                var background = NativeUi.Rounded(row, NativeUi.RowBg, 6f);
                background.raycastTarget = true;

                var area = NativeUi.New("TextArea", row.transform);
                var areaRect = area.GetComponent<RectTransform>();
                NativeUi.Stretch(areaRect);
                areaRect.offsetMin = new Vector2(12f, 4f);
                areaRect.offsetMax = new Vector2(-12f, -4f);
                area.AddComponent<RectMask2D>();

                var text = NativeUi.Text(area.transform, "", 20f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
                text.enableWordWrapping = false;
                NativeUi.Stretch(text.rectTransform);

                var hint = NativeUi.Text(area.transform, "Search player name...", 20f, NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
                hint.enableWordWrapping = false;
                hint.fontStyle = FontStyles.Italic;
                NativeUi.Stretch(hint.rectTransform);

                var input = row.AddComponent<TMP_InputField>();
                input.textViewport = areaRect;
                input.textComponent = text;
                input.placeholder = hint;
                input.targetGraphic = background;
                input.lineType = TMP_InputField.LineType.SingleLine;
                input.characterLimit = 24;
                input.richText = false;
                input.customCaretColor = true;
                input.caretColor = NativeUi.Accent;
                input.selectionColor = new Color(NativeUi.Accent.r, NativeUi.Accent.g, NativeUi.Accent.b, 0.35f);
                input.onValueChanged.AddListener((UnityAction<string>)(value => { _filter = value ?? ""; _sig = 0; }));

                row.SetActive(true);
                _search = input;
            }
            catch (Exception e)
            {
                _search = null;
                Plugin.Logger.LogWarning("[Trades] The search box could not be built: " + e);
            }
        }

        public void Destroy()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        public void Tick()
        {
            var sig = Signature();
            if (sig != _sig)
            {
                _sig = sig;
                Refresh();
            }
        }

        private long Signature()
        {
            unchecked
            {
                TradeStore.Current();
                long h = 17;
                h = h * 31 + _tab;
                h = h * 31 + TradeStore.Version;
                h = h * 31 + _filter.GetHashCode();
                return h;
            }
        }

        private void Refresh()
        {
            for (var i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Image.color = i == _tab ? NativeUi.Accent : NativeUi.ButtonBg;
                _tabs[i].Label.color = i == _tab ? new Color32(8, 38, 46, 255) : Color.white;
            }
            if (_lastTab != _tab) { _lastTab = _tab; _scroll.verticalNormalizedPosition = 1f; }
            BuildPage(_page, _tab);
        }

        private void BuildPage(Transform page, int tab)
        {
            NativeUi.Clear(page);

            var data = TradeStore.Current();
            var wanted = new List<TradeEntry>();
            var filter = _filter.Trim();
            for (var i = data.Entries.Count - 1; i >= 0; i--)
            {
                var e = data.Entries[i];
                if (tab == 1 && !e.Sent) continue;
                if (tab == 2 && e.Sent) continue;
                if (filter.Length > 0 && e.Other.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                wanted.Add(e);
            }

            if (ShowCopyButton)
                NativeUi.Button(NativeUi.Row(page, 40f), "Copy as text", () => CopyText(wanted), 40f, 130f).SetInteractable(wanted.Count > 0);

            if (wanted.Count == 0)
            {
                NativeUi.Body(page, data.Entries.Count == 0
                    ? "Nothing logged yet. Items you send to or receive from other players show up here, with the time."
                    : "Nothing matches.", NativeUi.Muted);
                return;
            }

            long worth = 0;
            var sent = 0;
            foreach (var e in wanted)
            {
                worth += e.Value;
                if (e.Sent) sent++;
            }

            var count = $"{wanted.Count} trade{(wanted.Count == 1 ? "" : "s")}";
            var title = tab == 1 ? "Items you sent" : tab == 2 ? "Items you received" : "All trades";
            var subtitle = filter.Length > 0 ? $"{count} matching \"{filter}\"" : count;
            ToolStyle.AddHeaderCard(page, title, subtitle,
                worth > 0 ? "~" + Supplies.Icons.Short(worth) + " gold" : null,
                tab == 0 ? $"{sent} sent  -  {wanted.Count - sent} received" : null);

            var shown = Mathf.Min(MaxShown, wanted.Count);
            for (var i = 0; i < shown; i++) AddEntry(page, wanted[i]);
            if (wanted.Count > shown) NativeUi.Body(page, $"...and {wanted.Count - shown} older trade(s) not shown (they are still saved).");
        }

        private static void AddEntry(Transform page, TradeEntry e)
        {
            var box = ToolStyle.AddCard(page);

            var title = NativeUi.New("Title", box.transform);
            var titleLayout = NativeUi.Horizontal(title, 10f);
            titleLayout.childForceExpandWidth = false;
            ToolStyle.AddPill(title.transform, e.Sent ? "Sent" : "Received", e.Sent ? NativeUi.Warn : NativeUi.Accent);

            var who = NativeUi.Text(title.transform, e.Other, 20f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            who.fontStyle = FontStyles.Bold;
            who.enableWordWrapping = false;
            who.overflowMode = TextOverflowModes.Ellipsis;
            var whoElement = NativeUi.GetOrAdd<LayoutElement>(who.gameObject);
            whoElement.flexibleWidth = 1f;
            whoElement.minWidth = 0f;

            var when = DateTimeOffset.FromUnixTimeSeconds(e.T).ToLocalTime().ToString("ddd d MMM yyyy, HH:mm");
            var time = NativeUi.Text(title.transform, when, 15f, NativeUi.Muted, TextAlignmentOptions.MidlineRight);
            time.enableWordWrapping = false;

            NativeUi.Text(box.transform, ItemsText(e), 17f, NativeUi.TextMain, TextAlignmentOptions.TopLeft);

            var foot = e.Value > 0 ? $"Worth about {Supplies.Icons.Short(e.Value)} gold" : "";
            if (!string.IsNullOrEmpty(e.Note)) foot += (foot.Length > 0 ? "  -  " : "") + e.Note;
            if (foot.Length > 0) NativeUi.Text(box.transform, foot, 15f, NativeUi.Muted, TextAlignmentOptions.TopLeft);
        }

        private static string ItemsText(TradeEntry e)
        {
            var parts = new List<string>();
            foreach (var kv in e.Items) parts.Add($"x{kv.Value:N0} {NiceNames.Item(Gear.NameOf(kv.Key))}");
            return string.Join(",  ", parts);
        }

        private void CopyText(List<TradeEntry> entries)
        {
            var sb = new StringBuilder();
            foreach (var e in entries)
            {
                var when = DateTimeOffset.FromUnixTimeSeconds(e.T).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                sb.Append(when).Append("  ").Append(e.Sent ? "SENT to " : "RECEIVED from ").Append(e.Other).Append(": ").Append(ItemsText(e));
                if (e.Value > 0) sb.Append("  (worth about ").Append(Supplies.Icons.Short(e.Value)).Append(" gold)");
                sb.AppendLine();
            }
            GUIUtility.systemCopyBuffer = sb.ToString();
            Plugin.Logger.LogInfo($"[Trades] Copied {entries.Count} trade(s) to the clipboard.");
        }
    }
}
