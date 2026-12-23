using System;
using ChatboxLogic;
using Guilds;
using HarmonyLib;
using IdleMMOServer.Scripts.Shared.GameModes;
using IdleX.Packs;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(GuildMemberEntry), nameof(GuildMemberEntry.Setup))]
    internal static class GuildMemberEntryPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GuildMemberEntry __instance, GameMode gameMode, bool premium, bool gilded)
        {
            try
            {
                var pack = PackManager.Current;
                if (pack == null) return;

                if (gameMode == GameMode.Ironman)
                    PatchUtil.Apply(__instance._ironmanIconGO, pack.GetMiscSprite("ironman_icon"));
                else if (gameMode == GameMode.GroupIronman)
                    PatchUtil.Apply(__instance._ironmanIconGO, pack.GetMiscSprite("group_ironman_icon"));

                if (premium) PatchUtil.Apply(__instance._premiumIconGO, pack.GetMiscSprite("premium_icon"));
                if (gilded) PatchUtil.Apply(__instance._premiumPlusIconGO, pack.GetMiscSprite("gilded_icon"));
            }
            catch (Exception e) { PatchUtil.Error(nameof(GuildMemberEntryPatch), e); }
        }
    }


    [HarmonyPatch(typeof(ChatboxMessageEntry), nameof(ChatboxMessageEntry.Setup))]
    internal static class ChatboxMessageEntryPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ChatboxMessageEntry __instance, ChatMessageData data)
        {
            try
            {
                var pack = PackManager.Current;
                if (pack == null || data == null) return;

                if (data.GameMode == GameMode.Ironman)
                    PatchUtil.Apply(__instance._ironmanIconGO, pack.GetMiscSprite("ironman_icon"));
                else if (data.GameMode == GameMode.GroupIronman)
                    PatchUtil.Apply(__instance._ironmanIconGO, pack.GetMiscSprite("group_ironman_icon"));

                if (data.IsPremium) PatchUtil.Apply(__instance._premiumGO, pack.GetMiscSprite("premium_icon"));
                if (data.IsGilded) PatchUtil.Apply(__instance._premiumPlusGO, pack.GetMiscSprite("gilded_icon"));
            }
            catch (Exception e) { PatchUtil.Error(nameof(ChatboxMessageEntryPatch), e); }
        }
    }
}
