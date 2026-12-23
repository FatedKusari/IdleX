using System;
using System.Text;
using ButtonAnimations;
using Buttons;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Lean.Gui;
using Popups;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace IdleX.Menu
{
    /// <summary>IdleX tab in settings</summary>
    internal static class SettingsTabInstaller
    {
        private const string TabName = "IdleXTab";
        private const string PanelName = "IdleXPanel";
        private const string TabLabel = "IdleX";

        private static bool _dumped;
        private static bool _failureLogged;
        private static bool _busy;
        private static int _stateLogs;

        public static bool Failed { get; set; }

        public static void OnPopupEvent(SettingsPopup popup, string source)
        {
            if (popup == null) return;
            Ensure(popup, source);
            PackMenuBehaviour.Defer(1, () => Ensure(popup, source + "+1f"));
            PackMenuBehaviour.Defer(20, () => Ensure(popup, source + "+20f"));
        }

        private static void Ensure(SettingsPopup popup, string source)
        {
            if (_busy || popup == null) return;
            _busy = true;
            try
            {
                var manager = popup._tabManager;
                var tabBar = popup._tabContainer;
                var panelArea = popup._panelContainer;
                if (manager == null || tabBar == null || panelArea == null)
                {
                    Fail("SettingsPopup is missing its tab manager/containers.");
                    return;
                }

                if (!_dumped)
                {
                    _dumped = true;
                    DumpHierarchy(manager, tabBar, panelArea);
                }

                var tabObj = Child(tabBar, TabName) ?? CreateTab(tabBar);
                if (tabObj == null) { Fail("No tab button to clone."); return; }

                var panelObj = Child(panelArea, PanelName);
                if (panelObj == null)
                {
                    panelObj = CreatePanel(panelArea);
                    IdleXPanel.Build(panelObj, tabObj.GetComponentInChildren<TextMeshProUGUI>(true)?.font,
                        FindToggleTemplate(panelArea, panelObj));
                }

                tabObj.SetActive(true);
                SetLabel(tabObj);

                var button = tabObj.GetComponent<GenericHoverEdgeButton>();
                if (button == null) { Fail("Cloned tab has no GenericHoverEdgeButton."); return; }

                var added = Register(manager, button, panelObj);
                IdleXPanel.Refresh();
                Failed = false;

                if (_stateLogs++ < 40)
                {
                    Plugin.Logger.LogInfo($"[SettingsTab] {source}: tab active={tabObj.activeInHierarchy}, " +
                                          $"registered now={added}, manager has {manager._buttons?.Length ?? 0} buttons/{manager._panels?.Length ?? 0} panels");
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
            finally
            {
                _busy = false;
            }
        }

        private static GameObject Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            return t != null ? t.gameObject : null;
        }

        private static GameObject FindToggleTemplate(Transform panelArea, GameObject ourPanel)
        {
            var toggles = panelArea.GetComponentsInChildren<LeanToggle>(true);
            for (var i = 0; i < toggles.Length; i++)
            {
                var toggle = toggles[i];
                if (toggle != null && !toggle.transform.IsChildOf(ourPanel.transform)) return toggle.gameObject;
            }
            Plugin.Logger.LogWarning("[SettingsTab] No game toggle found to clone; using a plain ON/OFF button.");
            return null;
        }

        private static GameObject CreateTab(Transform tabBar)
        {
            GameObject template = null;
            for (var i = 0; i < tabBar.childCount; i++)
            {
                var child = tabBar.GetChild(i);
                if (child.name != TabName && child.GetComponent<GenericHoverEdgeButton>() != null)
                    template = child.gameObject;
            }
            if (template == null) return null;

            var clone = Object.Instantiate(template, tabBar, false);
            clone.name = TabName;
            clone.SetActive(true);
            return clone;
        }

        private static void SetLabel(GameObject tab)
        {
            var text = tab.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text == null) return;

            var localization = text.GetComponent<LocalizationText>();
            if (localization != null) Object.DestroyImmediate(localization);

            if (text.text != TabLabel) text.text = TabLabel;
        }

        private static GameObject CreatePanel(Transform panelArea)
        {
            var go = new GameObject(PanelName);
            go.layer = panelArea.gameObject.layer;
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(panelArea, false);

            go.AddComponent<LayoutElement>().ignoreLayout = true;

            var area = panelArea.GetComponent<RectTransform>();
            var width = area != null ? area.rect.width : 0f;
            var height = area != null ? area.rect.height : 0f;
            Plugin.Logger.LogInfo($"[SettingsTab] panel area size: {width} x {height}");

            if (width >= 400f && height >= 250f)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
            else
            {
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(850f, 360f);
            }

            go.SetActive(false);
            return go;
        }

        private static bool Register(GenericPanelManager manager, GenericHoverEdgeButton button, GameObject panel)
        {
            var buttons = manager._buttons;
            var panels = manager._panels;
            var buttonCount = buttons != null ? buttons.Length : 0;
            var panelCount = panels != null ? panels.Length : 0;

            var hasButton = false;
            for (var i = 0; i < buttonCount; i++)
                if (buttons[i] == button) { hasButton = true; break; }
            var hasPanel = false;
            for (var i = 0; i < panelCount; i++)
                if (panels[i] == panel) { hasPanel = true; break; }
            if (hasButton && hasPanel) return false;

            var newButtons = new Il2CppReferenceArray<GenericHoverEdgeButton>(buttonCount + (hasButton ? 0 : 1));
            for (var i = 0; i < buttonCount; i++) newButtons[i] = buttons[i];
            if (!hasButton) newButtons[buttonCount] = button;

            var newPanels = new Il2CppReferenceArray<GameObject>(panelCount + (hasPanel ? 0 : 1));
            for (var i = 0; i < panelCount; i++) newPanels[i] = panels[i];
            if (!hasPanel) newPanels[panelCount] = panel;

            manager.SetupRuntimeContent(newButtons, newPanels);

            Action<GenericHoverEdgeButton> onSelect = b => manager.OnSelectButton(b);
            button.SetOnSelectAction((Il2CppSystem.Action<GenericHoverEdgeButton>)onSelect);

            Plugin.Logger.LogInfo($"[SettingsTab] Registered the IdleX tab ({newButtons.Length} tabs).");
            return true;
        }

        private static void Fail(string reason)
        {
            Failed = true;
            if (_failureLogged) return;
            _failureLogged = true;
            Plugin.Logger.LogError("Couldn't add the IdleX settings tab: " + reason);
            Plugin.Logger.LogError("The IdleX settings tab is unavailable: change settings in IdleX.cfg instead.");
        }

        private static void DumpHierarchy(GenericPanelManager manager, Transform tabBar, Transform panelArea)
        {
            try
            {
                var sb = new StringBuilder("Settings popup layout:\n");
                sb.AppendLine($"  tab manager: {manager._buttons?.Length ?? 0} buttons, {manager._panels?.Length ?? 0} panels");
                sb.AppendLine($"  tab bar '{tabBar.name}' {Size(tabBar)}:");
                for (var i = 0; i < tabBar.childCount; i++) AppendChild(sb, tabBar.GetChild(i));
                sb.AppendLine($"  panel area '{panelArea.name}' {Size(panelArea)} [{Components(panelArea)}]:");
                for (var i = 0; i < panelArea.childCount; i++) AppendChild(sb, panelArea.GetChild(i));
                Plugin.Logger.LogInfo(sb.ToString());
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("Couldn't dump settings popup layout: " + e.Message);
            }
        }

        private static string Size(Transform t)
        {
            var rt = t.GetComponent<RectTransform>();
            return rt == null ? "" : $"({rt.rect.width:0}x{rt.rect.height:0})";
        }

        private static string Components(Transform t)
        {
            var sb = new StringBuilder();
            var components = t.GetComponents<Component>();
            for (var i = 0; i < components.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(components[i] != null ? components[i].GetType().Name : "?");
            }
            return sb.ToString();
        }

        private static void AppendChild(StringBuilder sb, Transform t)
        {
            sb.Append("    - ").Append(t.name).Append(t.gameObject.activeSelf ? "" : " (inactive)")
              .Append(' ').Append(Size(t)).Append(" [").Append(Components(t)).AppendLine("]");
        }
    }
}
