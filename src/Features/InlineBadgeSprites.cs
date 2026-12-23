using System;
using System.Text;
using IdleX.Packs;
using TMPro;
using UnityEngine;
using Utils;
using Object = UnityEngine.Object;

namespace IdleX.Features
{
    /// <summary>Chat badges (ironman / premium / gilded ...).</summary>
    internal static class InlineBadgeSprites
    {
        private static TMP_SpriteAsset _asset;
        private static Texture _originalSheet;
        private static Texture2D _compositeSheet;
        private static string _appliedKey;
        private static bool _namesLogged;

        public static void Apply(bool force)
        {
            try
            {
                var asset = InlineSpriteBadges.Asset;
                if (asset == null) return;

                if (!ReferenceEquals(asset, _asset) && (_asset == null || asset != _asset))
                {
                    _asset = asset;
                    _originalSheet = asset.spriteSheet;
                    _compositeSheet = null;
                    _appliedKey = null;
                    _namesLogged = false;
                }

                if (!_namesLogged)
                {
                    _namesLogged = true;
                    LogSpriteNames(asset);
                }

                var pack = PackManager.Current;
                var key = pack == null ? "" : pack.Path;
                if (!force && key == _appliedKey) return;
                _appliedKey = key;

                if (pack == null)
                {
                    Show(asset, _originalSheet);
                    return;
                }

                var composite = BuildComposite(asset, pack);
                if (composite == null)
                {
                    Show(asset, _originalSheet);
                    return;
                }

                var old = _compositeSheet;
                _compositeSheet = composite;
                Show(asset, composite);
                if (old != null) Object.Destroy(old);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Badges] " + e);
            }
        }

        private static void Show(TMP_SpriteAsset asset, Texture sheet)
        {
            if (sheet == null) return;
            asset.spriteSheet = sheet;
            if (asset.material != null) asset.material.mainTexture = sheet;
        }

        private static Texture2D BuildComposite(TMP_SpriteAsset asset, ResourcePack pack)
        {
            var characters = asset.spriteCharacterTable;
            if (characters == null || characters.Count == 0)
            {
                Plugin.Logger.LogWarning("[Badges] The badge sprite asset has no sprite characters to replace.");
                return null;
            }

            var replacements = new System.Collections.Generic.List<(int x, int y, int w, int h, Texture2D art, string name)>();
            for (var i = 0; i < characters.Count; i++)
            {
                var character = characters[i];
                if (character == null) continue;

                var name = character.name;
                var sprite = pack.GetMiscSprite("badges/" + name) ?? pack.GetMiscSprite(PackNameFor(name));
                if (sprite == null) continue;

                var rect = character.glyph.glyphRect;
                if (rect.width <= 0 || rect.height <= 0) continue;
                replacements.Add((rect.x, rect.y, rect.width, rect.height, sprite.texture, name));
            }
            if (replacements.Count == 0) return null;

            var source = _originalSheet;
            var width = source.width;
            var height = source.height;

            var temp = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var composite = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, temp);
                RenderTexture.active = temp;
                composite.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                composite.Apply(false, false);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temp);
            }

            foreach (var r in replacements)
            {
                DrawFitted(composite, r.x, r.y, r.w, r.h, r.art);
                Plugin.Logger.LogInfo($"[Badges] Replaced '{r.name}' ({r.w}x{r.h}) with the pack's icon.");
            }

            composite.Apply(false, false);
            composite.filterMode = source.filterMode;
            composite.wrapMode = TextureWrapMode.Clamp;
            Object.DontDestroyOnLoad(composite);
            composite.hideFlags = HideFlags.HideAndDontSave;
            return composite;
        }

        private static void DrawFitted(Texture2D destination, int x, int y, int w, int h, Texture2D art)
        {
            var srcW = art.width;
            var srcH = art.height;
            if (srcW <= 0 || srcH <= 0 || w <= 0 || h <= 0) return;

            var scale = Math.Min((float)w / srcW, (float)h / srcH);
            var drawW = Math.Max(1, (int)Math.Round(srcW * scale));
            var drawH = Math.Max(1, (int)Math.Round(srcH * scale));
            var offX = (w - drawW) / 2;
            var offY = (h - drawH) / 2;

            for (var py = 0; py < h; py++)
            {
                for (var px = 0; px < w; px++)
                    destination.SetPixel(x + px, y + py, Color.clear);
            }

            for (var py = 0; py < drawH; py++)
            {
                var sy0 = (int)Math.Floor((double)py * srcH / drawH);
                var sy1 = Math.Max(sy0 + 1, (int)Math.Ceiling((double)(py + 1) * srcH / drawH));

                for (var px = 0; px < drawW; px++)
                {
                    var sx0 = (int)Math.Floor((double)px * srcW / drawW);
                    var sx1 = Math.Max(sx0 + 1, (int)Math.Ceiling((double)(px + 1) * srcW / drawW));

                    double sumA = 0, sumR = 0, sumG = 0, sumB = 0;
                    var count = 0;
                    for (var sy = sy0; sy < sy1 && sy < srcH; sy++)
                    {
                        for (var sx = sx0; sx < sx1 && sx < srcW; sx++)
                        {
                            var c = art.GetPixel(sx, sy);
                            sumA += c.a;
                            sumR += c.r * c.a;
                            sumG += c.g * c.a;
                            sumB += c.b * c.a;
                            count++;
                        }
                    }

                    if (count == 0 || sumA <= 0) continue;

                    var fitted = new Color(
                        (float)(sumR / sumA),
                        (float)(sumG / sumA),
                        (float)(sumB / sumA),
                        (float)(sumA / count));
                    destination.SetPixel(x + offX + px, y + offY + py, fitted);
                }
            }
        }

        private static string PackNameFor(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            var n = spriteName.ToLowerInvariant().Replace("_", "").Replace("-", "").Replace(" ", "");

            if (n.Contains("gilded") || n.Contains("prestige") || n.Contains("premiumplus")) return "gilded_icon";
            if (n.Contains("premium")) return "premium_icon";
            if (n.Contains("groupiron")) return "group_ironman_icon";
            if (n.Contains("ironman")) return "ironman_icon";
            return null;
        }

        private static void LogSpriteNames(TMP_SpriteAsset asset)
        {
            try
            {
                var characters = asset.spriteCharacterTable;
                var sb = new StringBuilder($"[Badges] Badge sprite asset '{asset.name}' has {characters?.Count ?? 0} sprite(s): ");
                for (var i = 0; characters != null && i < characters.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(characters[i]?.name);
                }
                Plugin.Logger.LogInfo(sb.ToString());
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Badges] Couldn't list badge sprites: " + e.Message);
            }
        }
    }
}
