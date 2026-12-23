using System;
using HarmonyLib;
using IdleX.Menu;
using Popups;

namespace IdleX.Patches
{

    [HarmonyPatch(typeof(SettingsPopup), nameof(SettingsPopup.Setup), new Type[0])]
    internal static class SettingsPopupSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SettingsPopup __instance) => SettingsTabInstaller.OnPopupEvent(__instance, "Setup()");
    }

    [HarmonyPatch(typeof(SettingsPopup), nameof(SettingsPopup.Setup), typeof(SettingsTab))]
    internal static class SettingsPopupSetupTabPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SettingsPopup __instance) => SettingsTabInstaller.OnPopupEvent(__instance, "Setup(tab)");
    }

    [HarmonyPatch(typeof(SettingsPopup), nameof(SettingsPopup.SetupTabs))]
    internal static class SettingsPopupSetupTabsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SettingsPopup __instance) => SettingsTabInstaller.OnPopupEvent(__instance, "SetupTabs");
    }

    [HarmonyPatch(typeof(SettingsPopup), nameof(SettingsPopup.ResetState))]
    internal static class SettingsPopupResetStatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(SettingsPopup __instance) => SettingsTabInstaller.OnPopupEvent(__instance, "ResetState");
    }

    [HarmonyPatch(typeof(BaseHardPopup), nameof(BaseHardPopup.OnEnable))]
    internal static class HardPopupEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(BaseHardPopup __instance)
        {
            var settings = __instance.TryCast<SettingsPopup>();
            if (settings != null) SettingsTabInstaller.OnPopupEvent(settings, "OnEnable");
        }
    }
}
