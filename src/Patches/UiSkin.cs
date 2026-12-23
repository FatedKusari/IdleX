using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using IdleX.Packs;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Patches
{
    internal static class UiSkin
    {
        private const float SweepEvery = 5f;

        private sealed class SkinnedImage { public Image Image; public Sprite Original; }
        private sealed class SkinnedRenderer { public SpriteRenderer Renderer; public Sprite Original; }

        private static readonly Dictionary<int, SkinnedImage> Images = new Dictionary<int, SkinnedImage>();
        private static readonly Dictionary<int, SkinnedRenderer> Renderers = new Dictionary<int, SkinnedRenderer>();

        private static bool _busy;                // our own sprite changes must not trigger the hooks again
        private static ResourcePack _lastPack;
        private static float _nextSweep;

        public static void Tick()
        {
            try
            {
                var pack = PackManager.Current;
                if (!ReferenceEquals(pack, _lastPack))
                {
                    RevertAll();
                    _lastPack = pack;
                    Sweep(true);
                    _nextSweep = Time.unscaledTime + SweepEvery;
                    return;
                }

                if (pack == null || Time.unscaledTime < _nextSweep) return;
                _nextSweep = Time.unscaledTime + SweepEvery;
                Sweep(false);
            }
            catch (Exception e) { PatchUtil.Error("UiSkin", e); }
        }

        public static void Skin(Image image)
        {
            if (_busy || image == null) return;

            var pack = PackManager.Current;
            if (pack == null || !pack.HasUiSprites) return;

            var current = image.sprite;
            if (current == null) return;

            var sprite = Lookup(pack, current);
            if (sprite == null) return;

            _busy = true;
            try
            {
                Images[image.GetInstanceID()] = new SkinnedImage { Image = image, Original = current };
                image.sprite = sprite;
            }
            finally { _busy = false; }
        }

        private static void Skin(SpriteRenderer renderer)
        {
            if (_busy || renderer == null) return;

            var pack = PackManager.Current;
            if (pack == null || !pack.HasUiSprites) return;

            var current = renderer.sprite;
            if (current == null) return;

            var sprite = Lookup(pack, current);
            if (sprite == null) return;

            _busy = true;
            try
            {
                Renderers[renderer.GetInstanceID()] = new SkinnedRenderer { Renderer = renderer, Original = current };
                renderer.sprite = sprite;
            }
            finally { _busy = false; }
        }

        public static Sprite Lookup(ResourcePack pack, Sprite current)
        {
            if (pack == null || current == null) return null;
            var name = current.name;
            if (string.IsNullOrEmpty(name) || name.IndexOf('/') >= 0) return null;
            return pack.GetUiSprite(name);
        }

        private static void Sweep(bool everything)
        {
            var pack = PackManager.Current;
            if (pack == null || !pack.HasUiSprites) return;

            if (everything)
            {
                foreach (var image in Resources.FindObjectsOfTypeAll<Image>()) Skin(image);
                foreach (var renderer in Resources.FindObjectsOfTypeAll<SpriteRenderer>()) Skin(renderer);
            }
            else
            {
                foreach (var image in UnityEngine.Object.FindObjectsOfType<Image>()) Skin(image);
                foreach (var renderer in UnityEngine.Object.FindObjectsOfType<SpriteRenderer>()) Skin(renderer);
            }

            Prune();
        }

        private static void Prune()
        {
            List<int> dead = null;
            foreach (var pair in Images)
                if (pair.Value.Image == null) (dead ?? (dead = new List<int>())).Add(pair.Key);
            if (dead != null) foreach (var id in dead) Images.Remove(id);

            dead = null;
            foreach (var pair in Renderers)
                if (pair.Value.Renderer == null) (dead ?? (dead = new List<int>())).Add(pair.Key);
            if (dead != null) foreach (var id in dead) Renderers.Remove(id);
        }

        private static void RevertAll()
        {
            _busy = true;
            try
            {
                foreach (var entry in Images.Values)
                    if (entry.Image != null && entry.Original != null) entry.Image.sprite = entry.Original;
                foreach (var entry in Renderers.Values)
                    if (entry.Renderer != null && entry.Original != null) entry.Renderer.sprite = entry.Original;
            }
            finally
            {
                _busy = false;
                Images.Clear();
                Renderers.Clear();
            }
        }
    }

    [HarmonyPatch]
    internal static class ImageEnableSkinPatch
    {
        private static MethodBase _target;

        private static bool Prepare()
        {
            _target = AccessTools.DeclaredMethod(typeof(Image), "OnEnable");
            if (_target == null)
                Plugin.Logger.LogWarning("[UiSkin] Image.OnEnable not found; ui/ sprites are only applied by the periodic sweep.");
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        [HarmonyPostfix]
        private static void Postfix(Image __instance)
        {
            try { UiSkin.Skin(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ImageEnableSkinPatch), e); }
        }
    }

    [HarmonyPatch]
    internal static class ImageSpriteSkinPatch
    {
        private static MethodBase _target;

        private static bool Prepare()
        {
            _target = AccessTools.DeclaredPropertySetter(typeof(Image), "sprite");
            if (_target == null)
                Plugin.Logger.LogWarning("[UiSkin] Image.sprite setter not found; ui/ sprites are only applied by the periodic sweep.");
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        [HarmonyPostfix]
        private static void Postfix(Image __instance)
        {
            try { UiSkin.Skin(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ImageSpriteSkinPatch), e); }
        }
    }

    [HarmonyPatch(typeof(IconLibrary), nameof(IconLibrary.Load))]
    internal static class IconLibraryLoadSkinPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref Sprite __result)
        {
            try
            {
                var pack = PackManager.Current;
                if (pack == null || __result == null || !pack.HasUiSprites) return;

                var sprite = UiSkin.Lookup(pack, __result);
                if (sprite != null) __result = sprite;
            }
            catch (Exception e) { PatchUtil.Error(nameof(IconLibraryLoadSkinPatch), e); }
        }
    }
}
