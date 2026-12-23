using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using IdleX.Inventory;

namespace IdleX.Trades
{
    /// <summary>One item trade between you and another player.</summary>
    internal sealed class TradeEntry
    {
        public long T { get; set; }
        public bool Sent { get; set; }
        public string Other { get; set; } = "";
        public Dictionary<int, int> Items { get; set; } = new Dictionary<int, int>();
        public long Value { get; set; }
        public string Note { get; set; } = "";
    }

    internal sealed class TradeData
    {
        public List<TradeEntry> Entries { get; set; } = new List<TradeEntry>();
        public Dictionary<string, long> Unclaimed { get; set; } = new Dictionary<string, long>();
        public Dictionary<string, string> Names { get; set; } = new Dictionary<string, string>();
        public bool ClaimedOnly { get; set; }
    }

    internal static class TradeStore
    {
        private const int MaxEntries = 3000;

        private static readonly string Folder = Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "trades");
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = false };

        private static string _character;
        private static TradeData _data = new TradeData();
        private static bool _dirty;
        private static float _saveAt;

        public static int Version;

        public static TradeData Current()
        {
            EnsureLoaded();
            return _data;
        }

        public static string CharacterName => _character;

        public static void Add(TradeEntry entry)
        {
            EnsureLoaded();
            _data.Entries.Add(entry);
            if (_data.Entries.Count > MaxEntries) _data.Entries.RemoveRange(0, _data.Entries.Count - MaxEntries);
            Touch();
        }

        public static void Clear()
        {
            EnsureLoaded();
            _data.Entries.Clear();
            Touch();
        }

        public static void Touch()
        {
            _dirty = true;
            _saveAt = UnityEngine.Time.unscaledTime + 2f;
            Version++;
        }

        public static void Tick()
        {
            if (_dirty && UnityEngine.Time.unscaledTime >= _saveAt) Save();
        }

        private static void EnsureLoaded()
        {
            var name = CharacterSlots.CurrentCharacter() ?? "unknown";
            if (name == _character) return;

            if (_dirty) Save();
            _character = name;
            _data = new TradeData();
            try
            {
                var path = PathFor(name);
                if (File.Exists(path))
                    _data = JsonSerializer.Deserialize<TradeData>(File.ReadAllText(path), Json) ?? new TradeData();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Trades] Couldn't read the log for " + name + ": " + e.Message);
            }
            if (TradeTracker.DropUnclaimed(_data)) Touch();
            Version++;
        }

        private static void Save()
        {
            _dirty = false;
            if (_character == null) return;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(PathFor(_character), JsonSerializer.Serialize(_data, Json));
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Trades] Couldn't save the log: " + e.Message);
            }
        }

        private static string PathFor(string character)
        {
            var clean = character;
            foreach (var bad in Path.GetInvalidFileNameChars()) clean = clean.Replace(bad, '_');
            return Path.Combine(Folder, clean + ".json");
        }
    }
}
