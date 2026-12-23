using System;
using System.IO;
using System.Text;
using IdleX.Menu;
using Player;
using Popups;
using Profile;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Features
{
    /// <summary>Profile Search and Own Button.</summary>
    internal static class ProfileSearch
    {
        private const string MeName = "IdleX_ProfileMeButton";
        private const string BoxName = "IdleX_ProfileSearchBox";
        private const float Gap = 6f;

        private static TextMeshProUGUI _header;
        private static ProfilePanel _panel;
        private static UiButton _me;
        private static GameObject _box;
        private static TMP_InputField _input;
        private static float _nextFit, _nextFind;
        private static int _findAttempts;
        private static bool _reportedMissing;

        public static void Attach(ProfilePanel panel)
        {
            if (panel == null) return;
            _panel = panel;
            _nextFind = 0f;
            _nextFit = 0f;
            _findAttempts = 0;
            Tick();
        }

        public static void Tick()
        {
            if (_header == null || _me == null || _me.Button == null || _box == null)
            {
                TryAttachToTitle();
                return;
            }
            if (Time.unscaledTime < _nextFit) return;
            _nextFit = Time.unscaledTime + 0.25f;

            if (!Plugin.ProfileSearchEnabled.Value)
            {
                _me.SetActive(false);
                if (_box.activeSelf) _box.SetActive(false);
                return;
            }
            if (!_header.gameObject.activeInHierarchy) return;

            try
            {
                var bubble = _panel != null && _panel._boostsAvailableAnimation != null ? _panel._boostsAvailableAnimation.transform : null;
                if (bubble != null) DrawOver(bubble, _header.transform);
                var room = ProfileButtonFit.Measure(_header, "Profile search", bubble);
                _me.Label.fontSize = room.Size * 0.75f;
                var meWidth = _me.Label.GetPreferredValues("Profile").x + 16f;
                var available = room.Limit - room.Left;

                var showMe = available >= meWidth;
                var boxWidth = Mathf.Min(room.Size * 11f, available - meWidth - Gap);
                var showBox = showMe && boxWidth >= room.Size * 4f;

                PlaceRect(_me.Go.GetComponent<RectTransform>(), room.Left, meWidth, room.Height);
                _me.SetActive(showMe);

                PlaceRect(_box.GetComponent<RectTransform>(), room.Left + meWidth + Gap, Mathf.Max(0f, boxWidth), room.Height);
                if (_box.activeSelf != showBox) _box.SetActive(showBox);
                if (showBox)
                {
                    SetBoxFont(room.Size * 0.75f);
                    SetHint(boxWidth - 16f);
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[ProfileSearch] couldn't place the controls: " + e.Message);
            }
        }

        private static void DrawOver(Transform bubble, Transform header)
        {
            for (var over = bubble; over.parent != null; over = over.parent)
            {
                for (var under = header; under.parent != null; under = under.parent)
                {
                    if (under.parent != over.parent || under == over) continue;
                    var index = under.GetSiblingIndex();
                    if (over.GetSiblingIndex() < index && over.parent.GetComponent<LayoutGroup>() == null) over.SetSiblingIndex(index);
                    return;
                }
            }
        }

        private static void SetHint(float width)
        {
            var hint = _input != null && _input.placeholder != null ? _input.placeholder.GetComponent<TextMeshProUGUI>() : null;
            if (hint == null) return;
            var wanted = hint.GetPreferredValues("Search player...").x <= width ? "Search player..." : "Search...";
            if (hint.text != wanted) hint.text = wanted;
        }

        // opening a profile 

        public static void OpenProfile(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return;

            try
            {
                var popup = PopupManager.Instance.SetupHardPopup(HardPopup.PlayerProfilePopup);
                var profile = popup != null ? popup.TryCast<PlayerProfilePopup>() : null;
                if (profile == null) { Plugin.Logger.LogWarning("[ProfileSearch] The game's profile window wasn't available."); return; }
                profile.Setup(name);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[ProfileSearch] Couldn't open the profile of \"{name}\": {e.Message}");
            }
        }

        private static void OpenOwn()
        {
            string name = null;
            try { name = PlayerData.Instance?.Username; } catch { }
            OpenProfile(name);
        }

        private static void Submit(string value)
        {
            OpenProfile(value);
            if (_input != null) _input.text = "";
        }

        // building

        private static void Build(TextMeshProUGUI header)
        {
            var size = Mathf.Max(14f, header.fontSize);

            var me = NativeUi.Button(header.transform, "Profile", () => OpenOwn(), size * 1.4f, size * 4f);
            me.Go.name = MeName;
            me.Label.fontSize = size * 0.75f;
            Anchor(me.Go.GetComponent<RectTransform>());
            _me = me;

            try
            {
                _box = BuildBox(header.transform, size);
            }
            catch (Exception e)
            {
                _box = null;
                Plugin.Logger.LogWarning("[ProfileSearch] The search box could not be built: " + e);
            }
        }

        private static GameObject BuildBox(Transform parent, float size)
        {
            var row = NativeUi.New(BoxName, parent);
            row.SetActive(false);
            Anchor(row.GetComponent<RectTransform>());
            var background = NativeUi.Rounded(row, NativeUi.RowBg, 6f);
            background.raycastTarget = true;

            var area = NativeUi.New("TextArea", row.transform);
            var areaRect = area.GetComponent<RectTransform>();
            NativeUi.Stretch(areaRect);
            areaRect.offsetMin = new Vector2(8f, 2f);
            areaRect.offsetMax = new Vector2(-8f, -2f);
            area.AddComponent<RectMask2D>();

            var text = NativeUi.Text(area.transform, "", size * 0.75f, NativeUi.TextMain, TextAlignmentOptions.MidlineLeft);
            text.enableWordWrapping = false;
            NativeUi.Stretch(text.rectTransform);

            var hint = NativeUi.Text(area.transform, "Search player...", size * 0.75f, NativeUi.Muted, TextAlignmentOptions.MidlineLeft);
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
            input.onSubmit.AddListener((UnityAction<string>)(value => Submit(value)));
            _input = input;
            return row;
        }

        private static void SetBoxFont(float fontSize)
        {
            if (_input == null) return;
            var text = _input.textComponent;
            if (text != null && Mathf.Abs(text.fontSize - fontSize) > 0.05f) text.fontSize = fontSize;
            var hint = _input.placeholder != null ? _input.placeholder.GetComponent<TextMeshProUGUI>() : null;
            if (hint != null && Mathf.Abs(hint.fontSize - fontSize) > 0.05f) hint.fontSize = fontSize;
        }

        private static void Anchor(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
        }

        private static void PlaceRect(RectTransform rect, float x, float width, float height)
        {
            if (Mathf.Abs(rect.sizeDelta.x - width) > 0.3f || Mathf.Abs(rect.sizeDelta.y - height) > 0.3f) rect.sizeDelta = new Vector2(width, height);
            var wanted = new Vector2(x, 0f);
            if (Mathf.Abs(rect.anchoredPosition.x - wanted.x) > 0.3f || Mathf.Abs(rect.anchoredPosition.y) > 0.01f) rect.anchoredPosition = wanted;
        }

        private static void Remove(Transform header)
        {
            foreach (var name in new[] { MeName, BoxName })
            {
                var stale = header.Find(name);
                if (stale != null) Object.DestroyImmediate(stale.gameObject);
            }
            _me = null; _box = null; _input = null;
        }


        private static void TryAttachToTitle()
        {
            if (!Plugin.ProfileSearchEnabled.Value) return;
            var user = _panel != null ? _panel._usernameText : null;
            if (user == null || !user.gameObject.activeInHierarchy) return;
            if (_findAttempts >= 10 || Time.unscaledTime < _nextFind) return;
            _nextFind = Time.unscaledTime + 0.5f;

            var header = FindHeader(user);
            if (header == null)
            {
                if (++_findAttempts >= 6 && !_reportedMissing)
                {
                    _reportedMissing = true;
                    var file = DumpHierarchy(user);
                    Plugin.Logger.LogWarning("[ProfileSearch] Couldn't find the \"User info\" title on the profile page; the search box is not added." +
                                             (file != null ? " What is on the page was saved to " + file : ""));
                }
                return;
            }

            _findAttempts = 0;
            if (_header != header || _me == null || _me.Button == null || _box == null)
            {
                Remove(header.transform);
                _header = header;
                Build(header);
            }
            _nextFit = 0f;
            Tick();
        }

        private static TextMeshProUGUI FindHeader(TextMeshProUGUI user)
        {
            var userRect = user.rectTransform;
            var userBox = userRect.rect;
            if (userBox.width < 1f || userBox.height < 1f) return null;   // not laid out yet

            var canvas = user.GetComponentInParent<Canvas>();
            var scope = canvas != null ? canvas.transform : user.transform.root;

            TextMeshProUGUI best = null;
            var bestScore = float.MaxValue;
            foreach (var text in scope.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (text == null || text == user || !text.gameObject.activeInHierarchy) continue;
                if (IsOurs(text.transform)) continue;
                var content = text.text;
                if (string.IsNullOrWhiteSpace(content) || content.Length > 28) continue;

                if (string.Equals(content.Trim(), "User info", StringComparison.OrdinalIgnoreCase))
                {
                    if (Above(userRect, text, out var d) && d < 400f) return text;
                }

                if (!Above(userRect, text, out var above, out var leftEdge)) continue;
                if (above > 320f) continue;                                                       // too far up
                if (leftEdge >= userBox.xMax - 1f || leftEdge < userBox.xMin - 160f) continue;     // another column

                var score = above;
                if (content.IndexOf(':') >= 0) score += 400f;
                foreach (var c in content) if (char.IsDigit(c)) { score += 200f; break; }
                if (text.fontSize < user.fontSize * 0.9f) score += 150f;
                if (score < bestScore) { bestScore = score; best = text; }
            }
            return bestScore < 330f ? best : null;
        }

        private static bool Above(RectTransform user, TextMeshProUGUI text, out float above) => Above(user, text, out above, out _);

        private static bool Above(RectTransform user, TextMeshProUGUI text, out float above, out float leftEdge)
        {
            var rect = text.rectTransform;
            var center = user.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            leftEdge = user.InverseTransformPoint(rect.TransformPoint(new Vector3(rect.rect.xMin, 0f, 0f))).x;
            above = center.y - user.rect.center.y;
            return above > 1f;
        }

        private static bool IsOurs(Transform t)
        {
            for (var i = 0; t != null && i < 4; i++, t = t.parent)
                if (t.name.StartsWith("IdleX_", StringComparison.Ordinal)) return true;
            return false;
        }

        private static string DumpHierarchy(TextMeshProUGUI user)
        {
            try
            {
                var userRect = user.rectTransform;
                var canvas = user.GetComponentInParent<Canvas>();
                var scope = canvas != null ? canvas.transform : user.transform.root;

                var sb = new StringBuilder();
                sb.AppendLine($"username text: \"{user.text}\"  size {user.fontSize:0.#}  box {userRect.rect.width:0}x{userRect.rect.height:0}  path {PathOf(user.transform)}");
                sb.AppendLine("texts near it (dx, dy in the username text's units; dy > 0 is above):");
                foreach (var text in scope.GetComponentsInChildren<TextMeshProUGUI>(false))
                {
                    if (text == null || !text.gameObject.activeInHierarchy) continue;
                    var rect = text.rectTransform;
                    var center = userRect.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                    var dx = center.x - userRect.rect.center.x;
                    var dy = center.y - userRect.rect.center.y;
                    if (Mathf.Abs(dy) > 500f || Mathf.Abs(dx) > 900f) continue;
                    var content = (text.text ?? "").Replace("\n", " ");
                    if (content.Length > 40) content = content.Substring(0, 40);
                    sb.AppendLine($"  dx {dx,6:0} dy {dy,6:0}  size {text.fontSize,5:0.#}  \"{content}\"  {PathOf(text.transform)}");
                }

                var path = Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "profile-search-debug.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, sb.ToString());
                return path;
            }
            catch { return null; }
        }

        private static string PathOf(Transform t)
        {
            var sb = new StringBuilder();
            for (var i = 0; t != null && i < 6; i++, t = t.parent) sb.Insert(0, "/" + t.name);
            return sb.ToString();
        }
    }
}
