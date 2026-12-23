using System;
using Databases;
using HarmonyLib;
using IdleX.Menu;
using Main;
using Network;
using Player;
using Popups;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Patches
{

    internal static class ExterminatingIcons
    {
        private static int _logged;

        public static void Apply(Image image, string monsterName, string where)
        {
            if (image == null || string.IsNullOrEmpty(monsterName)) return;

            var pack = Packs.PackManager.Current;
            var sprite = pack != null ? pack.GetCombatSpriteByName(monsterName) : null;
            if (sprite != null) image.sprite = sprite;

            if (_logged++ < 15)
                Plugin.Logger.LogInfo($"[Icons] {where}: monster='{monsterName}' pack icon found={sprite != null}");
        }

        public static void ApplyDeferred(Func<Image> image, Func<string> name, string where)
        {
            Apply(image(), name(), where);
            PackMenuBehaviour.Defer(2, () => { try { Apply(image(), name(), where + "+2"); } catch (Exception) { } });
        }
    }

    [HarmonyPatch(typeof(ExterminatingMonsterEntry), nameof(ExterminatingMonsterEntry.Setup))]
    internal static class ExterminatingMonsterEntrySetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ExterminatingMonsterEntry __instance, ExterminatingAssignment assignment)
        {
            try
            {
                ExterminatingIcons.ApplyDeferred(() => __instance._iconImage,
                    () => (assignment ?? __instance.Assignment)?.MonsterName, "ExterminatingMonster");
            }
            catch (Exception e) { PatchUtil.Error(nameof(ExterminatingMonsterEntrySetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(ExterminatingMonsterEntry), nameof(ExterminatingMonsterEntry.OnEnable))]
    internal static class ExterminatingMonsterEntryEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ExterminatingMonsterEntry __instance)
        {
            try { ExterminatingIcons.ApplyDeferred(() => __instance._iconImage, () => __instance.Assignment?.MonsterName, "ExterminatingMonster"); }
            catch (Exception e) { PatchUtil.Error(nameof(ExterminatingMonsterEntryEnablePatch), e); }
        }
    }

    [HarmonyPatch(typeof(ExterminatingContentPage), nameof(ExterminatingContentPage.SetupAssignmentInfo))]
    internal static class ExterminatingCurrentAssignmentPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ExterminatingContentPage __instance)
        {
            try { ExterminatingIcons.ApplyDeferred(() => __instance._currentAssignmentIcon, CurrentName, "ExterminatingCurrent"); }
            catch (Exception e) { PatchUtil.Error(nameof(ExterminatingCurrentAssignmentPatch), e); }
        }

        private static string CurrentName()
        {
            var data = PlayerData.Instance;
            var exterminating = data != null ? data.Exterminating : null;
            var current = exterminating != null ? exterminating.CurrentAssignment : null;
            return current != null ? current.MonsterName : null;
        }
    }

    [HarmonyPatch(typeof(ExterminatingContentPage), nameof(ExterminatingContentPage.OnExterminatingAssignmentReceived))]
    internal static class ExterminatingAssignmentReceivedPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ExterminatingContentPage __instance, ReceiveExterminatingAssignmentMessage message)
        {
            try
            {
                var name = message != null && message.Assignment != null ? message.Assignment.MonsterName : null;
                ExterminatingIcons.ApplyDeferred(() => __instance._currentAssignmentIcon, () => name, "ExterminatingCurrent");
            }
            catch (Exception e) { PatchUtil.Error(nameof(ExterminatingAssignmentReceivedPatch), e); }
        }
    }
}
