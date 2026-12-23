using System;
using System.Collections.Generic;
using Guilds;
using HarmonyLib;
using IdleX.Patches;
using Network;
using UnityEngine;

namespace IdleX.OfflineLog
{
    internal static class OfflineTickets
    {
        private const string NotePrefix = "Skilling tickets (";
        private const float BeforePopup = 60f;
        private const float AfterPopup = 20f;

        private struct Seen { public float At; public string Skill; public int Amount; }

        private static readonly List<Seen> Recent = new List<Seen>();
        private static OfflineSession _session;
        private static float _until;

        public static void OnTicket(ReceiveSkillingTicketMessage message)
        {
            if (!OfflineTracker.Enabled || message == null) return;

            var me = IdleX.Inventory.CharacterSlots.CurrentCharacter();
            if (string.IsNullOrEmpty(me) || !string.Equals(message.Username, me, StringComparison.OrdinalIgnoreCase)) return;

            var now = Time.unscaledTime;
            var skill = message.Skill.ToString();
            int amount = message.Amount;
            if (amount <= 0) return;

            if (_session != null && now <= _until)
            {
                Credit(_session, skill, amount);
                Plugin.Logger.LogInfo($"[Offline] Skilling ticket for you: {skill} x{amount}, added to the offline session.");
                return;
            }

            Recent.RemoveAll(s => now - s.At > BeforePopup);
            Recent.Add(new Seen { At = now, Skill = skill, Amount = amount });
            Plugin.Logger.LogInfo($"[Offline] Skilling ticket for you: {skill} x{amount} (not during an offline popup).");
        }

        public static void OnSession(OfflineSession session)
        {
            if (session == null) return;

            var now = Time.unscaledTime;
            _session = session;
            _until = now + AfterPopup;

            var any = false;
            foreach (var seen in Recent)
            {
                if (now - seen.At > BeforePopup) continue;
                Credit(session, seen.Skill, seen.Amount, false);
                any = true;
            }
            Recent.Clear();
            if (any) OfflineStore.Touch();
        }

        private static void Credit(OfflineSession session, string skill, int amount, bool touch = true)
        {
            OfflineBlock block = null;
            foreach (var candidate in session.Blocks)
                if (candidate.Kind == "Skilling") { block = candidate; break; }
            if (block == null)
            {
                block = new OfflineBlock { Kind = "Skilling" };
                session.Blocks.Insert(0, block);
            }

            var prefix = NotePrefix + skill + "): ";
            for (var i = 0; i < block.Notes.Count; i++)
            {
                if (!block.Notes[i].StartsWith(prefix, StringComparison.Ordinal)) continue;
                int had;
                int.TryParse(block.Notes[i].Substring(prefix.Length).Replace(",", ""), out had);
                block.Notes[i] = prefix + (had + amount).ToString("N0");
                if (touch) OfflineStore.Touch();
                return;
            }
            block.Notes.Add(prefix + amount.ToString("N0"));
            if (touch) OfflineStore.Touch();
        }
    }

    [HarmonyPatch(typeof(GuildListener), nameof(GuildListener.OnSkillingTicketReceived))]
    internal static class OfflineTicketPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ReceiveSkillingTicketMessage message)
        {
            try { OfflineTickets.OnTicket(message); }
            catch (Exception e) { PatchUtil.Error(nameof(OfflineTicketPatch), e); }
        }
    }
}
