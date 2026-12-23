using System;
using Databases;
using Guilds.UI;
using HarmonyLib;
using IdleX.Menu;
using IdleX.Packs;
using UnityEngine;
using UnityEngine.UI;

namespace IdleX.Patches
{

    internal static class ClanBossIcons
    {
        private static int _logged;

        public static string NameOf(ClanBossInfo info)
        {
            if (info == null) return null;
            switch (info.BossType)
            {
                case ClanEventBossType.MalignantSpider: return "malignant_spider";
                case ClanEventBossType.SkeletonWarrior: return "skeleton_warrior";
                case ClanEventBossType.OtherWorldlyGolem: return "otherworldly_golem";
                default: return null;
            }
        }

        public static Sprite Find(ClanBossInfo info)
        {
            var pack = PackManager.Current;
            var name = NameOf(info);
            if (pack == null || name == null) return null;
            return pack.GetCombatSprite("clan_boss", name) ?? pack.GetCombatSpriteByName(name);
        }

        public static void Apply(Image image, ClanBossInfo info, string where)
        {
            if (image == null || info == null) return;
            var sprite = Find(info);
            if (sprite != null) image.sprite = sprite;

            if (_logged++ < 12)
                Plugin.Logger.LogInfo($"[Icons] {where}: boss='{NameOf(info)}' pack icon found={sprite != null}");
        }

        public static void ApplyDeferred(Func<Image> image, Func<ClanBossInfo> info, string where)
        {
            Apply(image(), info(), where);
            PackMenuBehaviour.Defer(2, () => { try { Apply(image(), info(), where + "+2"); } catch (Exception) { } });
        }
    }

    [HarmonyPatch(typeof(ClanBossEntryView), nameof(ClanBossEntryView.Setup))]
    internal static class ClanBossEntryViewSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ClanBossEntryView __instance, ClanBossInfo bossInfo)
        {
            try { ClanBossIcons.ApplyDeferred(() => __instance._bossImage, () => bossInfo ?? __instance._bossInfo, "ClanBossPicker"); }
            catch (Exception e) { PatchUtil.Error(nameof(ClanBossEntryViewSetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(ClanBossEntryView), nameof(ClanBossEntryView.OnEnable))]
    internal static class ClanBossEntryViewEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ClanBossEntryView __instance)
        {
            try { ClanBossIcons.ApplyDeferred(() => __instance._bossImage, () => __instance._bossInfo, "ClanBossPicker"); }
            catch (Exception e) { PatchUtil.Error(nameof(ClanBossEntryViewEnablePatch), e); }
        }
    }

    [HarmonyPatch(typeof(GuildBossPartyView), nameof(GuildBossPartyView.Setup))]
    internal static class GuildBossPartyViewSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GuildBossPartyView __instance, ClanBossInfo bossInfo)
        {
            try { ClanBossIcons.ApplyDeferred(() => __instance._bossImage, () => bossInfo ?? __instance._bossInfo, "ClanBossLobby"); }
            catch (Exception e) { PatchUtil.Error(nameof(GuildBossPartyViewSetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(GuildBossPartyView), nameof(GuildBossPartyView.OnEnable))]
    internal static class GuildBossPartyViewEnablePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GuildBossPartyView __instance)
        {
            try { ClanBossIcons.ApplyDeferred(() => __instance._bossImage, () => __instance._bossInfo, "ClanBossLobby"); }
            catch (Exception e) { PatchUtil.Error(nameof(GuildBossPartyViewEnablePatch), e); }
        }
    }
}
