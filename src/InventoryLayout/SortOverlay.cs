using IdleX.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.InventoryLayout
{
    /// <summary>Sort Overlay</summary>
    internal sealed class SortOverlay
    {
        private const float Linger = 1.5f;

        private GameObject _root;
        private RectTransform _fill;
        private TextMeshProUGUI _text;
        private UiButton _cancel;
        private float _hideAt;

        public void Tick(LayoutWindow window)
        {
            if (window.Busy)
            {
                if (_root == null) Build(window);
                if (!_root.activeSelf) _root.SetActive(true);
                _hideAt = Time.unscaledTime + Linger;

                var done = window._total - window._queue.Count;
                Show(window._total > 0 ? (float)done / window._total : 0f,
                    LayoutFeature.OneMessage ? $"Sending {window._total} moves..." : $"{done} of {window._total} moves  -  about {Mathf.CeilToInt(window._queue.Count * LayoutFeature.StepDelay)}s left", true);
                if (Input.GetKeyDown(KeyCode.Escape)) Cancel(window);
            }
            else if (_root != null && _root.activeSelf)
            {
                if (Time.unscaledTime >= _hideAt) _root.SetActive(false);
                else Show(-1f, "Finishing...", false);
            }
        }

        private void Show(float progress, string text, bool canCancel)
        {
            if (progress >= 0f) _fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            if (_text.text != text) _text.text = text;
            if (_cancel.Go.activeSelf != canCancel) _cancel.Go.SetActive(canCancel);
        }

        private static void Cancel(LayoutWindow window)
        {
            if (!window.Busy) return;
            window._queue.Clear();
            window.FinishApply(true);
        }

        private void Build(LayoutWindow window)
        {
            _root = new GameObject("IdleX_SortOverlay");
            Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            UiScale.Setup(_root.AddComponent<CanvasScaler>());
            _root.AddComponent<GraphicRaycaster>();

            var shade = NativeUi.New("Shade", _root.transform);
            NativeUi.Stretch(shade.GetComponent<RectTransform>());
            var image = shade.AddComponent<Image>();
            image.color = new Color32(9, 28, 38, 255);
            image.raycastTarget = true;

            var box = NativeUi.New("Box", shade.transform);
            var rect = box.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(460f, 160f);
            NativeUi.Vertical(box, 12f);

            var title = NativeUi.Text(box.transform, "Sorting inventory...", 24f, Color.white, TextAlignmentOptions.Center);
            NativeUi.Height(title.gameObject, 34f);

            var track = NativeUi.New("Track", box.transform);
            NativeUi.Rounded(track, NativeUi.RowBg, 6f);
            NativeUi.Height(track, 18f);
            var fill = NativeUi.New("Fill", track.transform);
            _fill = fill.GetComponent<RectTransform>();
            _fill.anchorMin = Vector2.zero;
            _fill.anchorMax = new Vector2(0f, 1f);
            _fill.offsetMin = _fill.offsetMax = Vector2.zero;
            NativeUi.Rounded(fill, NativeUi.Accent, 6f);

            _text = NativeUi.Text(box.transform, "", 16f, Color.white, TextAlignmentOptions.Center);
            NativeUi.Height(_text.gameObject, 24f);

            _cancel = NativeUi.Button(box.transform, "Cancel", () => Cancel(window), 40f);
        }
    }
}
