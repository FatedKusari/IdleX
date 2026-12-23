using System;
using System.Collections.Generic;
using System.Text.Json;
using Databases;
using IdleX.Inventory;
using IdleX.InventoryLayout;
using Player.Inventory;
using UnityEngine;

namespace IdleX.Trades
{
    internal static class TradeTracker
    {
        private const int MsgError = 5;
        private const int MsgSendItemAck = 139;          // SendItemToPlayerMessage
        private const int MsgSendItemsAck = 352;         // SendItemsToPlayerMessage
        private const int MsgPlayerNotification = 378;
        private const int MsgItemsFromPlayers = 329;     // ReceiveWithdrawableItemsFromPlayersMessage
        private const int MsgBoxInfo = 287;              // ReceiveItemWithdrawalBoxInfoMessage
        private const int MsgClaimedEverything = 294;    // ClaimedAllItemsFromWithdrawalBoxMessage (no sender names)
        private const int MsgDiscarded = 299;            // DiscardedItemFromWithdrawalBoxMessage
        private const int MsgClaimedAllByPlayer = 293;   // ClaimedAllItemsByPlayerFromWithdrawalBoxMessage
        private const int MsgClaimedItem = 292;          // ClaimedItemFromWithdrawalBoxMessage

        private sealed class PendingSend
        {
            public float At;
            public string Target;
            public Dictionary<int, int> Items;
            public Dictionary<int, int> Before;
            public bool Acked;
            public bool Failed;
            public string AckName;
        }

        private static readonly List<PendingSend> Pending = new List<PendingSend>();
        private static readonly Dictionary<int, int> Logged = new Dictionary<int, int>();

        public static bool Enabled => Plugin.TradesEnabled != null && Plugin.TradesEnabled.Value;


        public static void OnIncoming(string data)
        {
            if (!Enabled || string.IsNullOrEmpty(data)) return;

            var type = ReadMsgType(data);
            switch (type)
            {
                case MsgPlayerNotification: Safe(type, data, () => OnNotification(data)); break;
                case MsgItemsFromPlayers: Safe(type, data, () => OnItemsWaiting(data)); break;
                case MsgBoxInfo: Safe(type, data, () => OnItemsWaiting(data)); break;
                case MsgDiscarded: Safe(type, data, () => OnDiscarded(data)); break;
                case MsgClaimedEverything:
                case MsgClaimedAllByPlayer:
                case MsgClaimedItem: Safe(type, data, () => OnClaimed(data, type)); break;
                case MsgSendItemAck:
                case MsgSendItemsAck: Safe(type, data, () => OnSendAck(data)); break;
                case MsgError: OnError(); break;
            }
        }

        private static void Safe(int type, string data, Action action)
        {
            try
            {
                if (Logged.TryGetValue(type, out var n) ? n < 4 : true)
                {
                    Logged[type] = (Logged.TryGetValue(type, out var c) ? c : 0) + 1;
                    Plugin.Logger.LogInfo($"[Trades] message {type}: {(data.Length > 400 ? data.Substring(0, 400) + "..." : data)}");
                }
                action();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[Trades] Couldn't read message {type}: {e.Message}");
            }
        }

        private static int ReadMsgType(string data)
        {
            var i = data.LastIndexOf("\"MsgType\":", StringComparison.Ordinal);
            if (i < 0) return -1;
            i += 10;
            var value = 0;
            var any = false;
            while (i < data.Length && data[i] >= '0' && data[i] <= '9') { value = value * 10 + (data[i] - '0'); i++; any = true; }
            return any ? value : -1;
        }

        private static void OnNotification(string data)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (!IsReceivedItemsNotification(root)) return;

            var sender = Str(root, "SenderUsername");
            var display = Str(root, "SenderDisplayName");
            if (string.IsNullOrEmpty(sender)) sender = display;
            if (string.IsNullOrEmpty(sender)) return;

            var store = TradeStore.Current();
            if (!string.IsNullOrEmpty(display)) store.Names[sender] = display;
            foreach (var kv in ReadIntMap(root, "ReceivedItems"))
            {
                var key = sender + "|" + kv.Key;
                store.Unclaimed.TryGetValue(key, out var have);
                store.Unclaimed[key] = have + kv.Value;
            }
            TradeStore.Touch();
        }

        private static bool IsReceivedItemsNotification(JsonElement root)
        {
            if (!root.TryGetProperty("NotificationType", out var t)) return root.TryGetProperty("ReceivedItems", out _);
            if (t.ValueKind == JsonValueKind.Number) return t.GetInt32() == 2;   // ReceivedItemsFromPlayer
            var s = t.ToString();
            return s.IndexOf("ReceivedItems", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void OnItemsWaiting(string data)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            if (!root.TryGetProperty("Items", out var senders) || senders.ValueKind != JsonValueKind.Object) return;

            var store = TradeStore.Current();
            if (root.TryGetProperty("SenderDisplayNames", out var dn) && dn.ValueKind == JsonValueKind.Object)
                foreach (var p in dn.EnumerateObject()) store.Names[p.Name] = p.Value.ToString();

            store.Unclaimed.Clear();
            foreach (var sender in senders.EnumerateObject())
            {
                if (sender.Value.ValueKind != JsonValueKind.Array) continue;
                foreach (var row in sender.Value.EnumerateArray())
                {
                    var id = Int(row, "ItemId");
                    var amount = Int(row, "ItemAmount");
                    if (id <= 0 || amount <= 0) continue;
                    var key = sender.Name + "|" + id;
                    store.Unclaimed.TryGetValue(key, out var have);
                    store.Unclaimed[key] = have + amount;
                }
            }
            TradeStore.Touch();
        }

        private static void OnClaimed(string data, int type)
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            var store = TradeStore.Current();
            var sender = Str(root, "Sender");

            if (type == MsgClaimedItem)
            {
                var id = Int(root, "ItemId");
                var amount = Int(root, "ItemAmount");
                if (string.IsNullOrEmpty(sender) || id <= 0 || amount <= 0) return;
                store.Unclaimed.Remove(sender + "|" + id);
                Received(sender, new Dictionary<int, int> { [id] = amount });
            }
            else if (type == MsgClaimedAllByPlayer)
            {
                var items = ReadIntMap(root, "Items");
                if (string.IsNullOrEmpty(sender) || items.Count == 0) return;
                foreach (var id in items.Keys) store.Unclaimed.Remove(sender + "|" + id);
                Received(sender, items);
            }
            else
            {
                var left = ReadIntMap(root, "Items");
                var bySender = new Dictionary<string, Dictionary<int, int>>();
                foreach (var key in new List<string>(store.Unclaimed.Keys))
                {
                    var cut = key.LastIndexOf('|');
                    if (cut < 0 || !int.TryParse(key.Substring(cut + 1), out var id) || !left.TryGetValue(id, out var total) || total <= 0) continue;

                    var take = (int)Math.Min(total, store.Unclaimed[key]);
                    var from = key.Substring(0, cut);
                    if (!bySender.TryGetValue(from, out var items)) bySender[from] = items = new Dictionary<int, int>();
                    items[id] = take;
                    left[id] = total - take;
                    store.Unclaimed.Remove(key);
                }
                foreach (var kv in bySender) Received(kv.Key, kv.Value);

                var unknown = new Dictionary<int, int>();
                foreach (var kv in left) if (kv.Value > 0) unknown[kv.Key] = kv.Value;
                if (unknown.Count > 0) Received("Unknown player", unknown);
            }
            TradeStore.Touch();
        }

        private static void Received(string sender, Dictionary<int, int> items)
        {
            var store = TradeStore.Current();
            var name = store.Names.TryGetValue(sender, out var shown) && !string.IsNullOrEmpty(shown) ? shown : sender;
            Record(false, name, items, "");
        }

        private static void OnDiscarded(string data)
        {
            using var doc = JsonDocument.Parse(data);
            if (TradeStore.Current().Unclaimed.Remove(Str(doc.RootElement, "Sender") + "|" + Int(doc.RootElement, "ItemId")))
                TradeStore.Touch();
        }

        public static bool DropUnclaimed(TradeData data)
        {
            if (data.ClaimedOnly) return false;
            data.ClaimedOnly = true;

            foreach (var waiting in data.Unclaimed)
            {
                var cut = waiting.Key.LastIndexOf('|');
                if (cut < 0 || !int.TryParse(waiting.Key.Substring(cut + 1), out var id)) continue;
                var sender = waiting.Key.Substring(0, cut);
                var left = waiting.Value;

                for (var i = data.Entries.Count - 1; i >= 0 && left > 0; i--)
                {
                    var entry = data.Entries[i];
                    if (entry.Sent || !string.Equals(entry.Other, sender, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!entry.Items.TryGetValue(id, out var amount)) continue;

                    var before = ValueOf(entry.Items);
                    var take = (int)Math.Min(amount, left);
                    left -= take;
                    if (amount > take) entry.Items[id] = amount - take;
                    else entry.Items.Remove(id);

                    if (entry.Items.Count == 0) data.Entries.RemoveAt(i);
                    else if (before > 0) entry.Value = (long)(entry.Value * ((double)ValueOf(entry.Items) / before));
                }
            }
            return true;
        }

        public static void OnSendPressed(string target, Dictionary<int, int> items)
        {
            if (!Enabled || items == null || items.Count == 0) return;

            var before = new Dictionary<int, int>();
            var inventory = LayoutOps.Inv();
            foreach (var kv in items)
            {
                if (inventory != null && ItemDatabase.ItemList != null && ItemDatabase.ItemList.TryGetValue(kv.Key, out var item) && item != null)
                {
                    try { before[kv.Key] = (int)Math.Min(int.MaxValue, inventory.GetInventoryOnlyAmount(item)); } catch (Exception) { }
                }
            }

            Pending.Add(new PendingSend { At = Time.unscaledTime, Target = target ?? "", Items = new Dictionary<int, int>(items), Before = before });
        }

        private static void OnSendAck(string data)
        {
            PendingSend open = null;
            foreach (var p in Pending) if (!p.Acked && !p.Failed) { open = p; break; }
            if (open == null) return;
            open.Acked = true;

            try
            {
                using var doc = JsonDocument.Parse(data);
                var shown = Str(doc.RootElement, "UserReceivingItemDisplayName");
                if (string.IsNullOrEmpty(shown)) shown = Str(doc.RootElement, "UserReceivingItem");
                open.AckName = shown;
            }
            catch (Exception) { }
        }

        private static void OnError()
        {
            foreach (var p in Pending)
                if (!p.Acked && !p.Failed && Time.unscaledTime - p.At < 4f) p.Failed = true;
        }

        public static void Tick()
        {
            TradeStore.Tick();
            if (Pending.Count == 0) return;

            for (var i = Pending.Count - 1; i >= 0; i--)
            {
                var p = Pending[i];
                var age = Time.unscaledTime - p.At;

                if (p.Failed) { Pending.RemoveAt(i); Plugin.Logger.LogInfo($"[Trades] send to '{p.Target}' was refused; not logged."); continue; }

                if (p.Acked) { Commit(p); Pending.RemoveAt(i); continue; }

                if (age >= 4f)
                {
                    if (ItemsLeft(p)) Commit(p);
                    else Plugin.Logger.LogInfo($"[Trades] send to '{p.Target}': no confirmation and the items are still there; not logged.");
                    Pending.RemoveAt(i);
                }
            }
        }

        private static bool ItemsLeft(PendingSend p)
        {
            var inventory = LayoutOps.Inv();
            if (inventory == null || ItemDatabase.ItemList == null) return false;
            foreach (var kv in p.Before)
            {
                if (!ItemDatabase.ItemList.TryGetValue(kv.Key, out var item) || item == null) continue;
                try
                {
                    var now = inventory.GetInventoryOnlyAmount(item);
                    if (now < kv.Value) return true;
                }
                catch (Exception) { }
            }
            return false;
        }

        private static void Commit(PendingSend p)
        {
            var name = !string.IsNullOrEmpty(p.AckName) ? p.AckName : p.Target;
            Record(true, name, p.Items, "");
        }


        private static void Record(bool sent, string other, Dictionary<int, int> items, string note)
        {
            var value = ValueOf(items);

            TradeStore.Add(new TradeEntry
            {
                T = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sent = sent,
                Other = other ?? "",
                Items = new Dictionary<int, int>(items),
                Value = value,
                Note = note
            });
            Plugin.Logger.LogInfo($"[Trades] {(sent ? "Sent to" : "Received from")} {other}: {items.Count} item type(s), worth about {value:N0}.");
        }

        private static long ValueOf(Dictionary<int, int> items)
        {
            long value = 0;
            foreach (var kv in items)
            {
                try
                {
                    if (ItemDatabase.ItemList != null && ItemDatabase.ItemList.TryGetValue(kv.Key, out var item) && item != null)
                        value += (long)ItemDatabase.GetItemSellValue(item, 1) * kv.Value;
                }
                catch (Exception) { }
            }
            return value;
        }

        private static string Str(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "";
        }

        private static int Int(JsonElement e, string name)
        {
            return e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : 0;
        }

        private static Dictionary<int, int> ReadIntMap(JsonElement root, string name)
        {
            var map = new Dictionary<int, int>();
            if (!root.TryGetProperty(name, out var obj) || obj.ValueKind != JsonValueKind.Object) return map;
            foreach (var p in obj.EnumerateObject())
                if (int.TryParse(p.Name, out var id) && p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var amount) && amount > 0)
                    map[id] = amount;
            return map;
        }
    }
}
