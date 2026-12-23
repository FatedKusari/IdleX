using System;
using Assets.Scripts.UI.Profile;
using HarmonyLib;
using Popups;
using Quests;
using Tasks;
using UnityEngine;

namespace IdleX.Patches
{

    /// <summary>"Add a task" list in the task queue.</summary>
    [HarmonyPatch(typeof(TaskQueueTaskOption), nameof(TaskQueueTaskOption.Setup))]
    internal static class TaskQueueTaskOptionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(TaskQueueTaskOption __instance, JobTask task)
        {
            try
            {
                var sprite = PatchUtil.ResolveCombatSprite(task);
                if (sprite != null && __instance._icon != null) __instance._icon.sprite = sprite;
                else PatchUtil.SkinCombatIconByName(__instance._icon, "TaskQueueOption");
            }
            catch (Exception e) { PatchUtil.Error(nameof(TaskQueueTaskOptionPatch), e); }
        }
    }

    [HarmonyPatch(typeof(TaskQueueEntryRow), nameof(TaskQueueEntryRow.Setup))]
    internal static class TaskQueueEntryRowPatch
    {
        [HarmonyPostfix]
        private static void Postfix(TaskQueueEntryRow __instance)
        {
            try { PatchUtil.SkinCombatIconByName(__instance._icon, "TaskQueueEntry"); }
            catch (Exception e) { PatchUtil.Error(nameof(TaskQueueEntryRowPatch), e); }
        }
    }

    [HarmonyPatch(typeof(QuestEntry), nameof(QuestEntry.Setup))]
    internal static class QuestEntryPatch
    {
        [HarmonyPostfix]
        private static void Postfix(QuestEntry __instance)
        {
            try
            {
                PatchUtil.SkinCombatIconByName(__instance._relatedSkillImageIcon, "Quest");
                PatchUtil.SkinCombatIconByName(__instance._requiredItemIcon, "QuestItem");
            }
            catch (Exception e) { PatchUtil.Error(nameof(QuestEntryPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UIProfileUserInfo), nameof(UIProfileUserInfo.SetActivity))]
    internal static class ProfileSetActivityPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIProfileUserInfo __instance)
        {
            try { PatchUtil.SkinCombatIconByName(__instance._currentActivityIcon, "ProfileActivity"); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfileSetActivityPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UIProfileUserInfo), nameof(UIProfileUserInfo.SetActivityWithCustomText))]
    internal static class ProfileSetActivityCustomPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIProfileUserInfo __instance)
        {
            try { PatchUtil.SkinCombatIconByName(__instance._currentActivityIcon, "ProfileActivity"); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfileSetActivityCustomPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UIProfileUserInfo), nameof(UIProfileUserInfo.SetupCombatStateTask))]
    internal static class ProfileCombatStatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UIProfileUserInfo __instance)
        {
            try { PatchUtil.SkinCombatIconByName(__instance._currentActivityIcon, "ProfileCombat"); }
            catch (Exception e) { PatchUtil.Error(nameof(ProfileCombatStatePatch), e); }
        }
    }
}
