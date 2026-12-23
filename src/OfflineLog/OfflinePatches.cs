using System;
using Client;
using HarmonyLib;
using IdleX.Patches;
using Network;
using Popups;

namespace IdleX.OfflineLog
{
    [HarmonyPatch(typeof(LoginPopup), nameof(LoginPopup.Initialize))]
    internal static class OfflineLoginPopupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(LoginDataMessage data)
        {
            try { OfflineTracker.OnLogin(data); }
            catch (Exception e) { PatchUtil.Error(nameof(OfflineLoginPopupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(LoginPopupCombatOfflineProgression), nameof(LoginPopupCombatOfflineProgression.Setup))]
    internal static class OfflineCombatPopupPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                var data = NetworkClient.SessionLoginData;
                if (data == null)
                {
                    Plugin.Logger.LogWarning("[Offline] The combat offline popup opened, but the login data wasn't available to log.");
                    return;
                }
                OfflineTracker.OnLogin(data);
            }
            catch (Exception e) { PatchUtil.Error(nameof(OfflineCombatPopupPatch), e); }
        }
    }
}
