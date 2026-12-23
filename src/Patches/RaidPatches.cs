using System;
using HarmonyLib;
using Raids;
using Tasks;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(RaidEnemyEntry), nameof(RaidEnemyEntry.Setup))]
    internal static class RaidEnemyEntryPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RaidEnemyEntry __instance, JobTask task)
        {
            try
            {
                var sprite = PatchUtil.ResolveEnemySprite(task);
                if (sprite != null && __instance._iconImage != null) __instance._iconImage.sprite = sprite;
                else PatchUtil.SkinCombatIconByName(__instance._iconImage, "RaidEnemy");
            }
            catch (Exception e) { PatchUtil.Error(nameof(RaidEnemyEntryPatch), e); }
        }
    }

    [HarmonyPatch(typeof(RaidGuardiansOfTheCitadel), nameof(RaidGuardiansOfTheCitadel.SetupEnemyTexts))]
    internal static class RaidCitadelEnemyTextsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RaidGuardiansOfTheCitadel __instance)
        {
            try { PatchUtil.SkinAllIcons(__instance, "CitadelPage"); }
            catch (Exception e) { PatchUtil.Error(nameof(RaidCitadelEnemyTextsPatch), e); }
        }
    }

    [HarmonyPatch(typeof(RaidGuardiansOfTheCitadel), nameof(RaidGuardiansOfTheCitadel.OnEnable))]
    internal static class RaidCitadelEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(RaidGuardiansOfTheCitadel __instance)
        {
            try { PatchUtil.SkinAllIcons(__instance, "CitadelPage"); }
            catch (Exception e) { PatchUtil.Error(nameof(RaidCitadelEnablePatch), e); }
        }
    }
}
