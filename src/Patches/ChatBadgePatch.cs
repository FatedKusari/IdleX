using System;
using ChatboxLogic;
using HarmonyLib;
using IdleX.Features;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(ChatboxMessageEntry), nameof(ChatboxMessageEntry.BuildBadgePrefix))]
    internal static class ChatBadgePrefixPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try { InlineBadgeSprites.Apply(false); }
            catch (Exception e) { PatchUtil.Error(nameof(ChatBadgePrefixPatch), e); }
        }
    }
}
