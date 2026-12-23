using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Loadouts
{
    internal sealed class ClickBlocker
    {
        private GameObject _root;
        private RectTransform _rect;

        public void Update(bool active, Rect guiRect)
        {
            if (!active)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }

            if (_root == null && !Build()) return;
            if (!_root.activeSelf) _root.SetActive(true);

            _rect.anchoredPosition = new Vector2(guiRect.x, Screen.height - guiRect.yMax);
            _rect.sizeDelta = new Vector2(guiRect.width, guiRect.height);
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _rect = null;
        }

        private bool Build()
        {
            try
            {
                _root = new GameObject("SentinelLoadouts_ClickBlocker");
                Object.DontDestroyOnLoad(_root);

                var canvas = _root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                canvas.sortingOrder = short.MaxValue;
                _root.AddComponent<GraphicRaycaster>();

                var child = new GameObject("Block");
                child.transform.SetParent(_root.transform, false);

                var img = child.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = true;

                _rect = child.GetComponent<RectTransform>();
                _rect.anchorMin = Vector2.zero;
                _rect.anchorMax = Vector2.zero;
                _rect.pivot = Vector2.zero;
                return true;
            }
            catch (System.Exception ex)
            {
                LoadoutsFeature.Logger.LogError($"[Loadouts] Couldn't create click blocker: {ex}");
                if (_root != null) Object.Destroy(_root);
                _root = null;
                return false;
            }
        }
    }
}
