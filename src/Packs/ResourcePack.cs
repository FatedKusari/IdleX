using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleX.Packs
{
    internal sealed class ResourcePack
    {
        public readonly string Path;
        public readonly PackMeta Meta;

        private readonly Func<IPackSource> _open;
        private IPackSource _source;

        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        private readonly HashSet<string> _missing = new HashSet<string>();

        private Dictionary<string, string> _combatIndex;
        private Dictionary<string, string> _backgroundIndex;
        private Dictionary<string, string> _uiIndex;

        public ResourcePack(string path, PackMeta meta, Func<IPackSource> open)
        {
            Path = path;
            Meta = meta;
            _open = open;
        }

        public void Activate()
        {
            if (_source != null) return;
            _source = _open();
            _missing.Clear();
            _combatIndex = null;
            _backgroundIndex = null;
            _uiIndex = null;
        }

        public void Deactivate()
        {
            _source?.Dispose();
            _source = null;
        }

        public Sprite GetItemSprite(string itemName) => Get("items", itemName);

        public Sprite GetWardrobeSprite(string itemName) => Get("wardrobe", itemName) ?? Get("items", itemName);
        public Sprite GetCombatSprite(string category, string name) => Get("tasks/combat/" + category, name);
        public Sprite GetMiscSprite(string name) => Get("misc", name);

        public Sprite GetCombatSpriteByName(string name)
        {
            if (_source == null || string.IsNullOrEmpty(name)) return null;
            if (_combatIndex == null) BuildCombatIndex();
            return _combatIndex.TryGetValue(NormalizeName(name), out var path) ? GetPath(path) : null;
        }

        public Sprite GetBackgroundSprite(string name)
        {
            if (_source == null || string.IsNullOrEmpty(name)) return null;

            var exact = GetMiscSprite("background/" + name);
            if (exact != null) return exact;

            if (_backgroundIndex == null) BuildBackgroundIndex();
            return _backgroundIndex.TryGetValue(NormalizeName(name), out var path) ? GetPath(path) : null;
        }

        public bool HasUiSprites
        {
            get
            {
                if (_source == null) return false;
                if (_uiIndex == null) BuildUiIndex();
                return _uiIndex.Count > 0;
            }
        }

        public Sprite GetUiSprite(string spriteName)
        {
            if (_source == null || string.IsNullOrEmpty(spriteName)) return null;
            if (_uiIndex == null) BuildUiIndex();
            if (_uiIndex.Count == 0) return null;

            var name = spriteName;
            if (name.EndsWith("(Clone)", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 7);
            return _uiIndex.TryGetValue(NormalizeName(name), out var path) ? GetPath(path) : null;
        }

        private void BuildUiIndex()
        {
            _uiIndex = new Dictionary<string, string>();
            const string prefix = "ui/";
            try
            {
                foreach (var path in _source.List())
                {
                    if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                        !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                    var file = path.Substring(path.LastIndexOf('/') + 1);
                    var name = NormalizeName(file.Substring(0, file.Length - 4));
                    if (name.Length > 0 && !_uiIndex.ContainsKey(name)) _uiIndex[name] = path;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[{Meta.Name}] Couldn't index ui sprites: {e.Message}");
            }
        }

        private void BuildBackgroundIndex()
        {
            _backgroundIndex = new Dictionary<string, string>();
            const string prefix = "misc/background/";
            try
            {
                foreach (var path in _source.List())
                {
                    if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                        !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                    var file = path.Substring(prefix.Length);
                    if (file.IndexOf('/') >= 0) continue; // only directly inside misc/background

                    var name = NormalizeName(file.Substring(0, file.Length - 4));
                    if (!_backgroundIndex.ContainsKey(name)) _backgroundIndex[name] = path;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[{Meta.Name}] Couldn't index backgrounds: {e.Message}");
            }
        }

        private static string NormalizeName(string name) =>
            name.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_');

        private void BuildCombatIndex()
        {
            _combatIndex = new Dictionary<string, string>();
            const string prefix = "tasks/combat/";
            try
            {
                foreach (var path in _source.List())
                {
                    if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                        !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;

                    var rest = path.Substring(prefix.Length);
                    var slash = rest.LastIndexOf('/');
                    if (slash < 0) continue;

                    var file = rest.Substring(slash + 1);
                    var name = NormalizeName(file.Substring(0, file.Length - 4));
                    if (!_combatIndex.ContainsKey(name)) _combatIndex[name] = path;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[{Meta.Name}] Couldn't index combat icons: {e.Message}");
            }
        }

        private Sprite Get(string folder, string name)
        {
            if (_source == null || string.IsNullOrEmpty(name)) return null;
            return GetPath(folder + "/" + name + ".png");
        }

        private Sprite GetPath(string path)
        {
            var key = path.ToLowerInvariant();

            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;
            if (_missing.Contains(key)) return null;

            var sprite = Load(path, key);
            if (sprite == null) _missing.Add(key);
            else _cache[key] = sprite;
            return sprite;
        }

        private Sprite Load(string path, string key)
        {
            byte[] bytes;
            try { bytes = _source.Read(path); }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[{Meta.Name}] Failed to read {path}: {e.Message}");
                return null;
            }
            if (bytes == null) return null;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                Plugin.Logger.LogWarning($"[{Meta.Name}] {path} is not a valid PNG.");
                Object.Destroy(tex);
                return null;
            }

            tex.filterMode = Meta.Smooth ? FilterMode.Bilinear : FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 1;
            Object.DontDestroyOnLoad(tex);
            tex.hideFlags = HideFlags.HideAndDontSave;

            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            Object.DontDestroyOnLoad(sprite);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            sprite.name = key;
            return sprite;
        }
    }
}
