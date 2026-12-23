using System;
using UnityEngine;

namespace IdleX.OfflineLog
{
    public class OfflineWindow : MonoBehaviour
    {
        internal static OfflineWindow Instance;

        internal bool Visible;
        private OfflinePanel _panel;
        private bool _failed;
        private float _nextButtonTick;

        internal static void Toggle()
        {
            if (Instance != null && OfflineTracker.Enabled) Instance.Visible = !Instance.Visible;
        }

        private void Update()
        {
            if (Instance == null) Instance = this;

            OfflineStore.Tick();

            if (Time.unscaledTime >= _nextButtonTick)
            {
                _nextButtonTick = Time.unscaledTime + 0.5f;
                OfflineProfileButton.Tick();
            }

            if (!OfflineTracker.Enabled)
            {
                Visible = false;
                if (_panel != null) _panel.SetVisible(false);
                return;
            }

            if (_failed) return;

            try
            {
                if (_panel == null) _panel = new OfflinePanel(this);
                _panel.SetVisible(Visible);
                if (Visible) _panel.Tick();
            }
            catch (Exception e)
            {
                _failed = true;
                Plugin.Logger.LogWarning("[Offline] The window failed to build: " + e);
                if (_panel != null) { try { _panel.Destroy(); } catch (Exception) { } _panel = null; }
            }
        }

        private void OnDestroy()
        {
            if (_panel != null) _panel.Destroy();
        }
    }
}
