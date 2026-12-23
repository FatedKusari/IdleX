using System;
using HarmonyLib;
using IdleX.Features;
using IdleX.OfflineLog;
using Profile;

namespace IdleX.Patches
{
    /// <summary>Adds the character worth line, the Offline History button and the profile search to the profile panel.</summary>
    [HarmonyPatch(typeof(ProfilePanel), nameof(ProfilePanel.SetupData))]
    internal static class ProfilePanelSetupDataPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ProfilePanel __instance)
        {
            try { AccountValue.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelSetupDataPatch), e); }
            try { OfflineProfileButton.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelSetupDataPatch), e); }
            try { ProfileSearch.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelSetupDataPatch), e); }
        }
    }

    [HarmonyPatch(typeof(ProfilePanel), nameof(ProfilePanel.OnEnable))]
    internal static class ProfilePanelEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ProfilePanel __instance)
        {
            try { AccountValue.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelEnablePatch), e); }
            try { OfflineProfileButton.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelEnablePatch), e); }
            try { ProfileSearch.Attach(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfilePanelEnablePatch), e); }
        }
    }
}
