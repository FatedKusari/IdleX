using System;
using System.Collections.Generic;
using System.Text.Json;
using ChatboxLogic;
using HarmonyLib;
using IdleX.Patches;
using UnityEngine;
using UnityEngine.Networking;

namespace IdleX.Features
{
    /// <summary>Star for renames</summary>
    internal static class RenameMarker
    {
        public const string LinkId = "idlex_names";
        private const string Open = "<link=\"" + LinkId + "\">";
        private const string Close = "<color=#FFC857>*</color></link>";
        private const float Gap = 1f;

        private static readonly List<ChatboxMessageEntry> Entries = new List<ChatboxMessageEntry>();
        private static readonly Dictionary<string, string> Known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private const string ProfileUrl = "https://query.idleclans.com/api/Player/profile/";

        private static UnityWebRequest _request;
        private static string _requested;
        private static float _nextRequest;
        private static bool _failed;

        private static bool Enabled => Plugin.RenameMarkerEnabled == null || Plugin.RenameMarkerEnabled.Value;

        public static void Track(ChatboxMessageEntry entry)
        {
            if (entry != null && !Entries.Contains(entry)) Entries.Add(entry);
        }

        public static string HoverText(string sender) =>
            sender != null && Known.TryGetValue(sender, out var text) ? text : null;

        public static void Tick()
        {
            if (_failed) return;
            try
            {
                Finish();
                string wanted = null;
                for (var i = Entries.Count - 1; i >= 0; i--)
                {
                    var entry = Entries[i];
                    if (entry == null) { Entries.RemoveAt(i); continue; }
                    if (!entry.gameObject.activeInHierarchy || entry._text == null || entry.Data == null) continue;

                    var sender = entry.Data.Sender;
                    var text = entry._text.text;
                    if (string.IsNullOrWhiteSpace(sender) || text == null) continue;

                    var marked = text.Contains(Open);
                    if (!Enabled)
                    {
                        if (marked) entry._text.text = text.Replace(Open, "").Replace(Close, "");
                        continue;
                    }
                    if (!Known.TryGetValue(sender, out var previous)) { wanted ??= sender; continue; }
                    if (previous == null || marked) continue;

                    var at = NameIndex(text, sender);
                    if (at >= 0) entry._text.text = text.Insert(at + sender.Length, Close).Insert(at, Open);
                }
                if (wanted != null) Request(wanted);
            }
            catch (Exception e)
            {
                _failed = true;
                Plugin.Logger.LogWarning("[Renames] The chat rename marker failed: " + e);
            }
        }

        private static int NameIndex(string text, string name)
        {
            for (var at = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0;
                 at = text.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
                if (at == 0 || text.LastIndexOf('<', at - 1) <= text.LastIndexOf('>', at - 1)) return at;
            return -1;
        }

        private static void Request(string name)
        {
            if (_request != null || Time.unscaledTime < _nextRequest) return;
            _nextRequest = Time.unscaledTime + Gap;
            _requested = name;
            _request = UnityWebRequest.Get(ProfileUrl + Uri.EscapeDataString(name) + "?localize=false");
            _request.timeout = 15;
            _request.SendWebRequest();
        }

        private static void Finish()
        {
            if (_request == null || !_request.isDone) return;

            string hover = null;
            if (_request.result == UnityWebRequest.Result.Success)
                hover = ReadPreviousNames(_request.downloadHandler.text);
            else if (_request.responseCode != 404)
                Plugin.Logger.LogWarning($"[Renames] Could not look up {_requested}: {_request.responseCode} {_request.error}");

            if (hover != null) Plugin.Logger.LogInfo($"[Renames] {_requested} has been renamed.");
            Known[_requested] = hover;
            _request.Dispose();
            _request = null;
        }

        private static string ReadPreviousNames(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                foreach (var property in doc.RootElement.EnumerateObject())
                {
                    if (!property.Name.Equals("previousNames", StringComparison.OrdinalIgnoreCase)) continue;
                    if (property.Value.ValueKind != JsonValueKind.Array) return null;

                    var names = new List<string>();
                    foreach (var value in property.Value.EnumerateArray())
                        if (value.ValueKind == JsonValueKind.String) names.Add(value.GetString());
                    return names.Count > 0 ? "Previously known as:\n" + string.Join("\n", names) : null;
                }
            }
            catch (JsonException) { }
            return null;
        }
    }

    public class RenameMarkerHost : MonoBehaviour
    {
        private float _next;

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            RenameMarker.Tick();
        }
    }

    [HarmonyPatch(typeof(ChatboxMessageEntry), nameof(ChatboxMessageEntry.Setup))]
    internal static class RenameMarkerSetupPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ChatboxMessageEntry __instance)
        {
            try { RenameMarker.Track(__instance); }
            catch (Exception e) { PatchUtil.Error(nameof(RenameMarkerSetupPatch), e); }
        }
    }

    [HarmonyPatch(typeof(ChatboxMessageEntry), nameof(ChatboxMessageEntry.BadgeHoverText))]
    internal static class RenameMarkerHoverPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ChatboxMessageEntry __instance, string linkId, ref string __result)
        {
            try
            {
                if (linkId == RenameMarker.LinkId && __instance.Data != null)
                    __result = RenameMarker.HoverText(__instance.Data.Sender);
            }
            catch (Exception e) { PatchUtil.Error(nameof(RenameMarkerHoverPatch), e); }
        }
    }
}
