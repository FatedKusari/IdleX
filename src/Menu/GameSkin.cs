using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    internal static class GameSkin
    {
        public const int Radius = 8;
        private const string TexName = "ip_rounded";

        private static Font _font;
        private static bool _fontLooked;
        private static bool _fontLogged;

        public static Texture2D Rounded(Color color) => Rounded(color, Radius);

        public static Texture2D Rounded(Color color, int radius)
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = TexName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var cx = x < radius ? radius - x - 0.5f : (x >= size - radius ? x - (size - radius) + 0.5f : 0f);
                    var cy = y < radius ? radius - y - 0.5f : (y >= size - radius ? y - (size - radius) + 0.5f : 0f);
                    var dist = Mathf.Sqrt(cx * cx + cy * cy);
                    var alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static GUISkin _skin;

        public static GUISkin Skin
        {
            get
            {
                if (_skin != null) return _skin;
                try
                {
                    var skin = Object.Instantiate(GUI.skin);
                    skin.hideFlags = HideFlags.HideAndDontSave;

                    var track = Rounded(new Color(0.02f, 0.09f, 0.12f, 0.85f), 5);
                    var thumb = Rounded(new Color(0.18f, 0.83f, 0.67f, 1f), 5);
                    var thumbHot = Rounded(new Color(0.30f, 0.92f, 0.76f, 1f), 5);

                    StyleScrollbar(skin.verticalScrollbar, skin.verticalScrollbarThumb, track, thumb, thumbHot, true);
                    StyleScrollbar(skin.horizontalScrollbar, skin.horizontalScrollbarThumb, track, thumb, thumbHot, false);
                    HideButton(skin.verticalScrollbarUpButton);
                    HideButton(skin.verticalScrollbarDownButton);
                    HideButton(skin.horizontalScrollbarLeftButton);
                    HideButton(skin.horizontalScrollbarRightButton);

                    _skin = skin;
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("[Skin] Couldn't build the scrollbar skin: " + e.Message);
                }
                return _skin;
            }
        }

        private static void StyleScrollbar(GUIStyle bar, GUIStyle thumb, Texture2D track, Texture2D thumbTex, Texture2D thumbHot, bool vertical)
        {
            var edge = new RectOffset(5, 5, 5, 5);

            bar.normal.background = track;
            bar.hover.background = track;
            bar.active.background = track;
            bar.focused.background = track;
            bar.border = edge;
            bar.margin = new RectOffset(4, 0, 0, 0);
            bar.padding = new RectOffset(0, 0, 0, 0);
            if (vertical) { bar.fixedWidth = 10f; bar.stretchWidth = false; }
            else { bar.fixedHeight = 10f; bar.stretchHeight = false; }

            thumb.normal.background = thumbTex;
            thumb.hover.background = thumbHot;
            thumb.active.background = thumbHot;
            thumb.focused.background = thumbTex;
            thumb.border = edge;
            thumb.margin = new RectOffset(0, 0, 0, 0);
            thumb.padding = new RectOffset(0, 0, 0, 0);
            if (vertical) { thumb.fixedWidth = 10f; thumb.stretchWidth = false; }
            else { thumb.fixedHeight = 10f; thumb.stretchHeight = false; }
        }

        private static void HideButton(GUIStyle button)
        {
            button.normal.background = null;
            button.hover.background = null;
            button.active.background = null;
            button.focused.background = null;
            button.fixedWidth = 0f;
            button.fixedHeight = 0f;
        }

        public static void Run(Action draw)
        {
            var previous = GUI.skin;
            var skin = Skin;
            try
            {
                if (skin != null) GUI.skin = skin;
                draw();
            }
            finally
            {
                GUI.skin = previous;
            }
        }

        public static Font GameFont
        {
            get
            {
                if (_fontLooked) return _font;
                _fontLooked = true;
                try
                {
                    TMP_FontAsset asset = TMP_Settings.defaultFontAsset;
                    if (asset == null)
                    {
                        var any = Object.FindObjectOfType<TextMeshProUGUI>();
                        if (any != null) asset = any.font;
                    }

                    if (asset != null) _font = asset.sourceFontFile;
                    if (!_fontLogged)
                    {
                        _fontLogged = true;
                        Plugin.Logger.LogInfo(_font != null
                            ? $"[Skin] Using the game's font '{_font.name}' for the mod windows."
                            : $"[Skin] The game's font ('{(asset != null ? asset.name : "none")}') has no source font file, so the mod windows keep Unity's default font.");
                    }
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogWarning("[Skin] Couldn't look up the game font: " + e.Message);
                }
                return _font;
            }
        }

        public static void Finish(object window)
        {
            try { FinishInner(window); }
            catch (Exception e) { Plugin.Logger.LogWarning("[Skin] Couldn't finish window styles: " + e.Message); }
        }

        private static void FinishInner(object window)
        {
            var font = GameFont;
            foreach (var field in window.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.FieldType != typeof(GUIStyle)) continue;
                var style = field.GetValue(window) as GUIStyle;
                if (style == null) continue;

                if (font != null) style.font = font;

                var bg = style.normal.background;
                if (bg != null && bg.name == TexName)
                    style.border = new RectOffset(Radius, Radius, Radius, Radius);
            }
        }
    }
}
