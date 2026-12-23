using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleX.InventoryLayout
{
    /// <summary>Iffy game sprite usage</summary>
    internal static class Icons
    {
        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>();
        private const int MaxLoadsPerFrame = 6;
        private static int _loadFrame = -1;
        private static int _loadsThisFrame;
        private static int _traceLeft = 4;

        private static void Trace(string step)
        {
            if (_traceLeft > 0) Plugin.Logger.LogInfo($"[Layout][icons] {step}");
        }

        public static void Clear() => Cache.Clear();

        public static bool IsPending(int itemId) => !Cache.ContainsKey(itemId);

        public static Sprite Get(int itemId)
        {
            if (Cache.TryGetValue(itemId, out var cached)) return cached;   // null results are cached too: never retried every frame

            if (_loadFrame != Time.frameCount) { _loadFrame = Time.frameCount; _loadsThisFrame = 0; }
            if (_loadsThisFrame >= MaxLoadsPerFrame) return null;   // not cached, so it is tried again next frame
            _loadsThisFrame++;

            Sprite sprite = null;
            try
            {
                var item = LayoutOps.GetItem(itemId);
                if (item != null)
                {
                    Trace($"LoadSpriteFromResources {item.Name}");
                    sprite = item.LoadSpriteFromResources();
                    Trace("sprite " + (sprite != null ? "ok" : "null"));
                }
            }
            catch (Exception ex) { Plugin.Logger.LogWarning($"[Layout] no icon for item {itemId}: {ex.Message}"); }

            Cache[itemId] = sprite;
            return sprite;
        }

        public static void Draw(Rect rect, Sprite sprite)
        {
            if (sprite == null) return;
            Trace("get sprite.texture");
            var tex = sprite.texture;
            if (tex == null) return;

            var r = sprite.textureRect;
            if (r.width <= 0f || r.height <= 0f) return;

            var scale = Mathf.Min(rect.width / r.width, rect.height / r.height);
            var w = r.width * scale;
            var h = r.height * scale;
            var dst = new Rect(rect.x + (rect.width - w) / 2f, rect.y + (rect.height - h) / 2f, w, h);

            var atlas = new Rect(-r.x * scale, -(tex.height - r.yMax) * scale, tex.width * scale, tex.height * scale);

            Trace($"BeginGroup {dst}");
            GUI.BeginGroup(dst);
            Trace($"DrawTexture {atlas}");
            GUI.DrawTexture(atlas, tex);
            GUI.EndGroup();
            Trace("draw done");
            if (_traceLeft > 0) _traceLeft--;
        }
    }
}
