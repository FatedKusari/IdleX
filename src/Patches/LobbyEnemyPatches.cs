using System;
using Assets.Scripts.Tasks;
using HarmonyLib;
using IdleX.Menu;
using Popups;
using Tasks;
using UnityEngine.UI;

namespace IdleX.Patches
{
    internal static class LobbyEnemyIcons
    {
        private static int _logged;

        public static void Apply(Image image, JobTask task, string where)
        {
            if (image == null || task == null) return;

            var sprite = PatchUtil.ResolveEnemySprite(task);
            if (sprite != null) image.sprite = sprite;

            if (_logged++ < 12)
                Plugin.Logger.LogInfo($"[Icons] {where}: task='{task.Name}' type='{task.IdentifiableType}' pack icon found={sprite != null}");
        }

        public static void ApplyDeferred(Func<Image> image, Func<JobTask> task, string where)
        {
            Apply(image(), task(), where);
            PackMenuBehaviour.Defer(2, () => { try { Apply(image(), task(), where + "+2"); } catch (Exception) { } });
        }
    }

    [HarmonyPatch(typeof(UITaskCombatLobby), nameof(UITaskCombatLobby.Setup))]
    internal static class UITaskCombatLobbySetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UITaskCombatLobby __instance, JobTask task)
        {
            try { LobbyEnemyIcons.ApplyDeferred(() => __instance._iconImage, () => task ?? __instance._task, "CombatLobby"); }
            catch (Exception e) { PatchUtil.Error(nameof(UITaskCombatLobbySetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UITaskCombatLobby), nameof(UITaskCombatLobby.OnEnable))]
    internal static class UITaskCombatLobbyEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UITaskCombatLobby __instance)
        {
            try { LobbyEnemyIcons.ApplyDeferred(() => __instance._iconImage, () => __instance._task, "CombatLobby"); }
            catch (Exception e) { PatchUtil.Error(nameof(UITaskCombatLobbyEnablePatch), e); }
        }
    }

    [HarmonyPatch(typeof(UICombatLoadoutEnemyEntry), nameof(UICombatLoadoutEnemyEntry.Setup))]
    internal static class UICombatLoadoutEnemyEntrySetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(UICombatLoadoutEnemyEntry __instance, JobTask task)
        {
            try { LobbyEnemyIcons.ApplyDeferred(() => __instance._enemyIconImage, () => task ?? __instance._task, "LoadoutEnemies"); }
            catch (Exception e) { PatchUtil.Error(nameof(UICombatLoadoutEnemyEntrySetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(UICombatLoadoutEnemyEntry), nameof(UICombatLoadoutEnemyEntry.OnEnable))]
    internal static class UICombatLoadoutEnemyEntryEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(UICombatLoadoutEnemyEntry __instance)
        {
            try { LobbyEnemyIcons.ApplyDeferred(() => __instance._enemyIconImage, () => __instance._task, "LoadoutEnemies"); }
            catch (Exception e) { PatchUtil.Error(nameof(UICombatLoadoutEnemyEntryEnablePatch), e); }
        }
    }
}
