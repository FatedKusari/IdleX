using System;
using ChatboxLogic;
using HarmonyLib;
using IdleX.Features;

namespace IdleX.Patches
{
    [HarmonyPatch(typeof(ChatboxMessageEntry), nameof(ChatboxMessageEntry.Setup))]
    internal static class ChatEmojiSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ChatboxMessageEntry __instance, ChatMessageData data)
        {
            try
            {
                if (!ChatEmoji.Enabled || __instance == null || __instance._text == null) return;

                var raw = data != null ? data.Message : null;
                if (!ChatEmoji.HasEmoji(raw)) return;

                ChatEmoji.Apply(__instance._text);
                ChatEmoji.LogSample(raw, __instance._text);
            }
            catch (Exception e) { PatchUtil.Error(nameof(ChatEmojiSetupPatch), e); }
        }
    }
}
