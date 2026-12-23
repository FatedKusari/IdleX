using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace IdleX.Features
{
    /// <summary>Makes emoji in chat messages visible.</summary>
    internal static class ChatEmoji
    {
        private static readonly string[] DefaultFiles = { "seguiemj.ttf", "seguisym.ttf" };
        private static readonly string[] DefaultNames = { "Segoe UI Emoji", "Segoe UI Symbol" };

        private static readonly List<TMP_FontAsset> _emoji = new List<TMP_FontAsset>();
        private static bool _created;
        private static readonly HashSet<int> Patched = new HashSet<int>();
        private static int _logged;

        public static bool Enabled => Plugin.ChatEmojiEnabled != null && Plugin.ChatEmojiEnabled.Value;

        public static bool HasEmoji(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    var cp = char.ConvertToUtf32(c, text[i + 1]);
                    if (cp >= 0x1F000 && cp <= 0x1FAFF) return true;
                    i++;
                    continue;
                }
                if ((c >= 0x2190 && c <= 0x2BFF) || c == 0x203C || c == 0x2049 || c == 0x2122 || c == 0x2139 ||
                    c == 0x3030 || c == 0x303D || c == 0x3297 || c == 0x3299 || c == 0x00A9 || c == 0x00AE ||
                    c == 0xFE0F || c == 0x200D)
                    return true;
            }
            return false;
        }

        public static void Apply(TMP_Text label)
        {
            if (label == null) return;
            var font = label.font;
            if (font == null) return;

            if (!Patched.Contains(font.GetInstanceID()))
            {
                var fonts = GetEmojiFonts();
                if (fonts.Count == 0) return;

                var table = font.fallbackFontAssetTable;
                if (table == null) return;

                foreach (var emoji in fonts)
                {
                    var has = false;
                    for (var i = 0; i < table.Count; i++)
                        if (table[i] != null && table[i].GetInstanceID() == emoji.GetInstanceID()) { has = true; break; }
                    if (!has) table.Add(emoji);
                }

                Patched.Add(font.GetInstanceID());
                Plugin.Logger.LogInfo($"[ChatEmoji] Added {fonts.Count} emoji fallback font(s) to chat font '{font.name}' (it now has {table.Count} fallbacks).");
            }

            label.SetAllDirty();
        }

        private static List<TMP_FontAsset> GetEmojiFonts()
        {
            if (_created) return _emoji;
            _created = true;

            var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);

            var files = new List<string>();
            var configured = Plugin.ChatEmojiFont != null ? Plugin.ChatEmojiFont.Value : null;
            if (!string.IsNullOrWhiteSpace(configured) && configured.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
                files.Add(configured.Trim());
            foreach (var f in DefaultFiles) files.Add(System.IO.Path.Combine(fontsDir, f));

            foreach (var path in files)
            {
                try
                {
                    var full = System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(fontsDir, path);
                    if (!System.IO.File.Exists(full))
                    {
                        Plugin.Logger.LogInfo($"[ChatEmoji] Font file not found: {full}");
                        continue;
                    }

                    var asset = TMP_FontAsset.CreateFontAsset(full, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                    if (asset == null)
                    {
                        Plugin.Logger.LogWarning($"[ChatEmoji] TMP couldn't build a font asset from {full}");
                        continue;
                    }

                    asset.name = "IdleX_Emoji_" + System.IO.Path.GetFileNameWithoutExtension(full);
                    asset.hideFlags = HideFlags.HideAndDontSave;
                    _emoji.Add(asset);
                    Plugin.Logger.LogInfo($"[ChatEmoji] Built dynamic font asset from {full}");
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning($"[ChatEmoji] Font file '{path}' didn't work: {e.Message}");
                }
            }

            if (_emoji.Count == 0)
            {
                foreach (var name in DefaultNames)
                {
                    try
                    {
                        var source = Font.CreateDynamicFontFromOSFont(name, 32);
                        if (source == null) continue;
                        var asset = TMP_FontAsset.CreateFontAsset(source);
                        if (asset == null) continue;
                        asset.name = "IdleX_EmojiOS_" + name.Replace(' ', '_');
                        asset.hideFlags = HideFlags.HideAndDontSave;
                        _emoji.Add(asset);
                        Plugin.Logger.LogInfo($"[ChatEmoji] Built font asset from OS font '{name}'");
                    }
                    catch (Exception e)
                    {
                        Plugin.Logger.LogWarning($"[ChatEmoji] OS font '{name}' didn't work: {e.Message}");
                    }
                }
            }

            if (_emoji.Count == 0)
                Plugin.Logger.LogWarning("[ChatEmoji] No usable emoji font found - emoji will stay invisible.");
            return _emoji;
        }

        public static void LogSample(string raw, TMP_Text label)
        {
            if (_logged >= 6) return;
            _logged++;

            var codes = new StringBuilder();
            var text = raw ?? "";
            for (var i = 0; i < text.Length && codes.Length < 120; i++)
            {
                int cp = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                if (cp > 0x7F) codes.Append("U+").Append(cp.ToString("X4")).Append(' ');
            }

            var shown = label != null ? label.text : null;
            Plugin.Logger.LogInfo($"[ChatEmoji] message non-ASCII: {codes}| label keeps them: {HasEmoji(shown)} | font: {label?.font?.name}");
        }
    }
}
