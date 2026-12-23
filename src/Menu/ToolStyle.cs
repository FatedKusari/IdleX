using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Menu
{
    internal sealed class HeaderCard
    {
        public GameObject Right;
        public TextMeshProUGUI Title, Sub, Top, Bottom;

        public void Set(string title, string subtitle, string rightTop, string rightBottom)
        {
            Title.text = title ?? "";
            Sub.text = subtitle ?? "";

            var hasTop = !string.IsNullOrEmpty(rightTop);
            var hasBottom = !string.IsNullOrEmpty(rightBottom);
            Top.gameObject.SetActive(hasTop);
            Bottom.gameObject.SetActive(hasBottom);
            Right.SetActive(hasTop || hasBottom);
            if (hasTop) Top.text = rightTop;
            if (hasBottom) Bottom.text = rightBottom;
        }
    }

    internal sealed class GameSection
    {
        public GameObject Box;
        public TextMeshProUGUI Title;
        public UiButton Action;      // null when the section has no button next to its title
        public Transform Content => Box.transform;
    }


    internal static class ToolStyle
    {
        public static readonly Color HeaderBg = new Color32(20, 68, 80, 255);
        public static readonly Color BlockBg = new Color32(16, 52, 62, 255);
        public static readonly Color DarkText = new Color32(8, 38, 46, 255);
        public static readonly Color CloseRed = new Color32(196, 62, 55, 255);

        public static HeaderCard AddHeaderCardLive(Transform parent)
        {
            var card = NativeUi.New("Header", parent);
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

            var result = new HeaderCard();
            result.Title = NativeUi.Text(left.transform, "", 23f, NativeUi.TextMain, TextAlignmentOptions.TopLeft);
            result.Title.fontStyle = FontStyles.Bold;
            result.Title.enableWordWrapping = false;
            result.Title.overflowMode = TextOverflowModes.Ellipsis;
            result.Sub = NativeUi.Text(left.transform, "", 15f, NativeUi.Muted, TextAlignmentOptions.TopLeft);
            result.Sub.enableWordWrapping = false;
            result.Sub.overflowMode = TextOverflowModes.Ellipsis;

            result.Right = NativeUi.New("Totals", card.transform);
            var rightLayout = NativeUi.Vertical(result.Right, 1f);
            rightLayout.childAlignment = TextAnchor.UpperRight;
            rightLayout.childForceExpandHeight = false;
            NativeUi.GetOrAdd<LayoutElement>(result.Right).flexibleWidth = 0f;

            result.Top = NativeUi.Text(result.Right.transform, "", 22f, NativeUi.Accent, TextAlignmentOptions.TopRight);
            result.Top.fontStyle = FontStyles.Bold;
            result.Top.enableWordWrapping = false;
            result.Bottom = NativeUi.Text(result.Right.transform, "", 15f, NativeUi.Muted, TextAlignmentOptions.TopRight);
            result.Bottom.enableWordWrapping = false;
            return result;
        }

        public static void AddHeaderCard(Transform parent, string title, string subtitle, string rightTop, string rightBottom)
        {
            AddHeaderCardLive(parent).Set(title, subtitle, rightTop, rightBottom);
        }


        public static readonly Color GameBg = new Color(0.046f, 0.1575f, 0.2075f, 1f);
        public static readonly Color GameBand = new Color(1f, 1f, 1f, 0.06f);

        public static GameSection AddGameSection(Transform parent, string title, string actionLabel = null, Action onAction = null)
        {
            var section = new GameSection { Box = NativeUi.New("Section", parent) };
            NativeUi.Rounded(section.Box, GameBg, 6f);
            var layout = NativeUi.Vertical(section.Box, 8f);
            layout.padding = new RectOffset(16, 16, 10, 14);

            var header = NativeUi.New("Heading", section.Box.transform);
            NativeUi.Height(header, 42f);
            var row = NativeUi.Horizontal(header, 10f);
            row.childForceExpandWidth = false;

            section.Title = NativeUi.Text(header.transform, title, 24f, Color.white, TextAlignmentOptions.MidlineLeft);
            section.Title.characterSpacing = 4f;
            section.Title.enableWordWrapping = false;
            section.Title.overflowMode = TextOverflowModes.Ellipsis;
            var titleElement = NativeUi.GetOrAdd<LayoutElement>(section.Title.gameObject);
            titleElement.flexibleWidth = 1f;
            titleElement.minWidth = 0f;

            if (actionLabel != null) section.Action = NativeUi.Button(header.transform, actionLabel, onAction, 36f, 150f);
            return section;
        }

        public static TextMeshProUGUI AddGameHeading(Transform parent, string title)
        {
            var heading = NativeUi.Text(parent, title, 24f, Color.white, TextAlignmentOptions.MidlineLeft);
            heading.characterSpacing = 4f;
            heading.enableWordWrapping = false;
            NativeUi.GetOrAdd<LayoutElement>(heading.gameObject).minHeight = 38f;
            return heading;
        }

        public static TextMeshProUGUI AddGameText(Transform parent, string text, Color? color = null, float size = 18f)
        {
            return NativeUi.Text(parent, text, size, color ?? NativeUi.Muted, TextAlignmentOptions.TopLeft);
        }

        public static TextMeshProUGUI AddStatRow(Transform parent, string label)
        {
            var row = NativeUi.New("Row", parent);
            NativeUi.Rounded(row, GameBand, 5f);
            NativeUi.Height(row, 42f);
            var layout = NativeUi.Horizontal(row, 10f);
            layout.padding = new RectOffset(14, 14, 4, 4);
            layout.childForceExpandWidth = false;

            var name = NativeUi.Text(row.transform, label, 20f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            name.enableWordWrapping = false;
            var nameElement = NativeUi.GetOrAdd<LayoutElement>(name.gameObject);
            nameElement.flexibleWidth = 1f;
            nameElement.minWidth = 0f;

            var value = NativeUi.Text(row.transform, "", 22f, NativeUi.TextMain, TextAlignmentOptions.MidlineRight);
            value.fontStyle = FontStyles.Bold;
            value.enableWordWrapping = false;
            return value;
        }

        public static GameObject AddCard(Transform parent)
        {
            var box = NativeUi.New("Card", parent);
            NativeUi.Rounded(box, BlockBg, 10f);
            var layout = NativeUi.Vertical(box, 6f);
            layout.padding = new RectOffset(14, 14, 12, 12);
            return box;
        }

        public static TextMeshProUGUI AddSectionLabel(Transform parent, string text)
        {
            var label = NativeUi.Text(parent, text, 14f, NativeUi.Muted, TextAlignmentOptions.BottomLeft);
            label.fontStyle = FontStyles.Bold;
            NativeUi.GetOrAdd<LayoutElement>(label.gameObject).minHeight = 20f;
            return label;
        }

        public static void AddPill(Transform parent, string label, Color color)
        {
            var pill = NativeUi.New("Pill", parent);
            NativeUi.Rounded(pill, color, 7f);
            var layout = NativeUi.Vertical(pill, 0f);
            layout.padding = new RectOffset(10, 10, 3, 3);
            layout.childForceExpandWidth = false;
            NativeUi.GetOrAdd<LayoutElement>(pill).flexibleWidth = 0f;

            var text = NativeUi.Text(pill.transform, label.ToUpperInvariant(), 13f, DarkText, TextAlignmentOptions.Center);
            text.fontStyle = FontStyles.Bold;
            text.enableWordWrapping = false;
        }
    }
}
