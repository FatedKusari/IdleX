using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using IdleX.Inventory;

namespace IdleX.OfflineLog
{
    internal sealed class OfflineSkillGain
    {
        public string Skill { get; set; } = "";
        public double Xp { get; set; }
        public int From { get; set; }
        public int To { get; set; }
    }

    internal sealed class OfflineBlock
    {
        public string Kind { get; set; } = "";
        public string What { get; set; } = "";
        public int Seconds { get; set; }
        public List<OfflineSkillGain> Skills { get; set; } = new List<OfflineSkillGain>();
        public Dictionary<int, int> Gained { get; set; } = new Dictionary<int, int>();
        public Dictionary<int, int> Spent { get; set; } = new Dictionary<int, int>();
        public List<string> Notes { get; set; } = new List<string>();
    }

    internal sealed class OfflineSession
    {
        public long T { get; set; }
        public int AwaySeconds { get; set; }
        public int Fingerprint { get; set; }
        public List<OfflineBlock> Blocks { get; set; } = new List<OfflineBlock>();
    }

    internal sealed class OfflineData
    {
        public List<OfflineSession> Sessions { get; set; } = new List<OfflineSession>();
    }

    internal static class OfflineStore
    {
        private const int MaxSessions = 300;

        private static readonly string Folder = Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "offline");
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = false };

        private static string _character;
        private static OfflineData _data = new OfflineData();
        private static bool _dirty;
        private static float _saveAt;

        public static int Version;

        public static string CharacterName => _character;

        public static OfflineData Current()
        {
            EnsureLoaded(CharacterSlots.CurrentCharacter() ?? _character ?? "unknown");
            return _data;
        }

        public static bool Add(string character, OfflineSession session)
        {
            var name = string.IsNullOrWhiteSpace(character) ? (CharacterSlots.CurrentCharacter() ?? _character ?? "unknown") : character.Trim();
            EnsureLoaded(name);

            var last = _data.Sessions.Count > 0 ? _data.Sessions[_data.Sessions.Count - 1] : null;
            if (last != null && last.Fingerprint == session.Fingerprint && Math.Abs(session.T - last.T) < 300) return false;

            _data.Sessions.Add(session);
            if (_data.Sessions.Count > MaxSessions) _data.Sessions.RemoveRange(0, _data.Sessions.Count - MaxSessions);
            Touch();
            return true;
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

        private static void EnsureLoaded(string name)
        {
            if (name == _character) return;

            if (_dirty) Save();
            _character = name;
            _data = new OfflineData();
            try
            {
                var path = PathFor(name);
                if (File.Exists(path))
                    _data = JsonSerializer.Deserialize<OfflineData>(File.ReadAllText(path), Json) ?? new OfflineData();
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Offline] Couldn't read the history for " + name + ": " + e.Message);
            }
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
                Plugin.Logger.LogWarning("[Offline] Couldn't save the history: " + e.Message);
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
