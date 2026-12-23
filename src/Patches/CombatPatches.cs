using System;
using Combat;
using HarmonyLib;
using Tasks;

namespace IdleX.Patches
{
    /// <summary>Enemy icon in the combat task list.</summary>
    [HarmonyPatch(typeof(UITaskCombat), nameof(UITaskCombat.Setup))]
    internal static class UITaskCombatSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UITaskCombat __instance, JobTask task)
        {
            try
            {
                var sprite = PatchUtil.ResolveCombatSprite(task);
                if (sprite != null && __instance._iconImage != null) __instance._iconImage.sprite = sprite;
            }
            catch (Exception e) { PatchUtil.Error(nameof(UITaskCombatSetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UITaskCombat), nameof(UITaskCombat.SetupIconAndHover))]
    internal static class UITaskCombatIconPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UITaskCombat __instance)
        {
            try
            {
                var sprite = PatchUtil.ResolveCombatSprite(__instance.Task);
                if (sprite != null && __instance._iconImage != null) __instance._iconImage.sprite = sprite;
            }
            catch (Exception e) { PatchUtil.Error(nameof(UITaskCombatIconPatch), e); }
        }
    }

    [HarmonyPatch(typeof(CombatEnemyPanelEntry), nameof(CombatEnemyPanelEntry.Setup))]
    internal static class CombatEnemyPanelEntryPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CombatEnemyPanelEntry __instance, JobTask task)
        {
            try
            {
                var sprite = PatchUtil.ResolveCombatSprite(task);
                if (sprite != null && __instance._iconImage != null) __instance._iconImage.sprite = sprite;
            }
            catch (Exception e) { PatchUtil.Error(nameof(CombatEnemyPanelEntryPatch), e); }
        }
    }

    [HarmonyPatch(typeof(CombatActiveStaticPopup), nameof(CombatActiveStaticPopup.Setup))]
    internal static class CombatActiveStaticPopupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CombatActiveStaticPopup __instance, JobTask task)
        {
            try
            {
                var sprite = PatchUtil.ResolveCombatSprite(task);
                if (sprite != null && __instance._taskImage != null) __instance._taskImage.sprite = sprite;
            }
            catch (Exception e) { PatchUtil.Error(nameof(CombatActiveStaticPopupPatch), e); }
        }
    }
}

namespace IdleX.Patches
{
    using System;
    using Assets.Scripts.Tasks.Invocation;
    using HarmonyLib;
    using IdleX.Packs;
    using UnityEngine;

    internal static class InvocationSpiritIcons
    {
        private static int _logged;

        public static void Apply(UIRitualSummonableSpirit entry)
        {
            var pack = PackManager.Current;
            if (pack == null || entry == null || entry._iconImage == null) return;

            var task = entry._task;
            var sprite = PatchUtil.ResolveCombatSprite(task);

            string spiritName = null;
            if (sprite == null)
            {
                var spirit = entry._spirit;
                spiritName = spirit?.Name;
                if (!string.IsNullOrEmpty(spiritName))
                    sprite = pack.GetCombatSprite("invocation", spiritName.Trim().ToLowerInvariant().Replace(' ', '_'));
            }

            if (_logged++ < 6)
            {
                Plugin.Logger.LogInfo($"[Invocation] spirit='{entry._spirit?.Name}' task='{task?.Name}' " +
                                      $"type='{task?.IdentifiableType}' pack icon found={sprite != null}");
            }

            if (sprite != null) entry._iconImage.sprite = sprite;
        }
    }

    [HarmonyPatch(typeof(UIRitualSummonableSpirit), nameof(UIRitualSummonableSpirit.Setup))]
    internal static class UIRitualSummonableSpiritSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIRitualSummonableSpirit __instance)
        {
            try { InvocationSpiritIcons.Apply(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(UIRitualSummonableSpiritSetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UIRitualSummonableSpirit), nameof(UIRitualSummonableSpirit.OnEnable))]
    internal static class UIRitualSummonableSpiritEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIRitualSummonableSpirit __instance)
        {
            try { InvocationSpiritIcons.Apply(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(UIRitualSummonableSpiritEnablePatch), e); }
        }
    }
}
