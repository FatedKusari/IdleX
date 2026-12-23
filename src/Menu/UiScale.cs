using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Menu
{
    internal static class UiScale
    {
        public static readonly Vector2 Reference = new Vector2(1920f, 1080f);

        /// <summary>Space kept free around a window that is sized to the screen.</summary>
        public const float Margin = 12f;

        public static void Setup(CanvasScaler scaler)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        public static Vector2 Fit(Vector2 wanted, Vector2 min, Vector2 canvas)
        {
            var maxW = Mathf.Max(100f, canvas.x - Margin * 2f);
            var maxH = Mathf.Max(100f, canvas.y - Margin * 2f);
            return new Vector2(
                Mathf.Clamp(wanted.x, Mathf.Min(min.x, maxW), maxW),
                Mathf.Clamp(wanted.y, Mathf.Min(min.y, maxH), maxH));
        }
    }
}
