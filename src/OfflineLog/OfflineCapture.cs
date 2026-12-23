using System;
using System.Collections.Generic;
using System.Text;
using Databases;
using IdleMMOServer.Scripts.Shared.Tasks;
using IdleX.Loadouts;
using Network;
using Player;
using Player.Skilling;
using Scripts.Shared.Data.Content.Skills;
using Skilling;
using Tasks;
using GameIntMap = Il2CppSystem.Collections.Generic.Dictionary<int, int>;

namespace IdleX.OfflineLog
{
    internal static class OfflineTracker
    {
        public static bool Enabled => Plugin.OfflineLogEnabled != null && Plugin.OfflineLogEnabled.Value;

        public static void OnLogin(LoginDataMessage data)
        {
            if (!Enabled || data == null) return;

            var session = OfflineCapture.Build(data);
            if (session == null) return;

            if (OfflineStore.Add(data.Username, session))
            {
                Plugin.Logger.LogInfo($"[Offline] Logged {session.Blocks.Count} activity block(s) from the offline progress popup.");
                OfflineTickets.OnSession(session);   // skilling tickets arrive as separate messages around the popup
            }
        }
    }

    internal static class OfflineCapture
    {
        public static OfflineSession Build(LoginDataMessage data)
        {
            var session = new OfflineSession { T = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            try { session.AwaySeconds = (int)Math.Max(0d, Math.Min(int.MaxValue, data.OfflineTime.TotalSeconds)); }
            catch (Exception) { }

            AddBlock(session, () => BuildSkilling(data));
            AddBlock(session, () => BuildCombat(data));
            AddBlock(session, () => BuildPet(data.PetOfflineProgress, false));
            AddBlock(session, () => BuildPet(data.PetBackupOfflineProgress, true));

            if (session.Blocks.Count == 0) return null;
            session.Fingerprint = Fingerprint(session);
            return session;
        }

        private static void AddBlock(OfflineSession session, Func<OfflineBlock> build)
        {
            try
            {
                var block = build();
                if (block != null) session.Blocks.Add(block);
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning("[Offline] Couldn't read part of the offline progress: " + e.Message);
            }
        }


        private static OfflineBlock BuildSkilling(LoginDataMessage data)
        {
            var progress = data.SkillingOfflineProgress;
            if (progress == null) return null;

            var block = new OfflineBlock { Kind = "Skilling" };

            var gotIds = progress.ReceivedItemIds;
            var gotAmounts = progress.ReceivedItemAmounts;
            if (gotIds != null && gotAmounts != null)
                for (var i = 0; i < gotIds.Length && i < gotAmounts.Length; i++)
                    Add(block.Gained, gotIds[i], gotAmounts[i]);

            var lostIds = progress.ItemsLost;
            var lostAmounts = progress.ItemsLostAmounts;
            if (lostIds != null && lostAmounts != null)
                for (var i = 0; i < lostIds.Length && i < lostAmounts.Length; i++)
                    Add(block.Spent, lostIds[i], lostAmounts[i]);

            var skills = progress.OfflineProgressSkills;
            var xp = progress.OfflineExperiences;
            if (skills != null && xp != null)
                for (var i = 0; i < skills.Length && i < xp.Length; i++)
                    AddXp(block, skills[i], xp[i]);

            var parts = new List<string>();
            var segments = progress.Segments;
            if (segments != null)
            {
                for (var i = 0; i < segments.Length; i++)
                {
                    var segment = segments[i];
                    if (segment == null) continue;
                    var name = TaskName(segment.TaskType, segment.TaskId);
                    parts.Add(segment.Completions > 0 ? name + " x" + segment.Completions.ToString("N0") : name);
                }
            }
            if (parts.Count == 0 && progress.TaskTypeToContinue != TaskType.None)
                parts.Add(TaskName(progress.TaskTypeToContinue, progress.TaskIdToContinue));
            block.What = string.Join(", ", parts);
            block.Seconds = Math.Max(0, progress.ElapsedMs / 1000);

            var notAdded = progress.ItemsNotAdded;
            if (notAdded != null && notAdded.Length > 0) block.Notes.Add("Some items did not fit in your inventory.");

            if (IsEmpty(block)) return null;
            FillLevels(block);
            return block;
        }


        private static OfflineBlock BuildCombat(LoginDataMessage data)
        {
            var progress = data.CombatOfflineProgress;
            if (progress == null) return null;

            var block = new OfflineBlock { Kind = "Combat" };
            Merge(block.Gained, ToMap(progress.ReceivedLoot));
            Merge(block.Spent, ToMap(progress.ConsumedFood));
            Merge(block.Spent, ToMap(progress.ConsumedFoodFromStorage));
            Merge(block.Spent, ToMap(progress.LostItems));

            var xp = progress.ExperiencesReceived;
            if (xp != null)
                foreach (var kv in xp) AddXp(block, (Skill)kv.Key, kv.Value);

            var kills = new List<string>();
            long totalKills = 0;
            var killed = progress.MonsterKillsByTaskId;
            if (killed != null)
            {
                foreach (var kv in killed)
                {
                    if (kv.Value <= 0) continue;
                    totalKills += kv.Value;
                    kills.Add(TaskName(TaskType.Combat, kv.Key) + " x" + kv.Value.ToString("N0"));
                }
            }

            block.What = TaskName(TaskType.Combat, progress.TaskId);
            if (kills.Count > 0) block.Notes.Add("Defeated: " + string.Join(", ", kills));

            if (progress.PlayerDied) block.Notes.Add("You died.");
            if (progress.UsedAmmoAmount > 0) block.Notes.Add("Ammunition used: " + progress.UsedAmmoAmount.ToString("N0"));
            if (progress.KeysSaved > 0) block.Notes.Add("Keys saved: " + progress.KeysSaved.ToString("N0"));
            if (progress.RitualPowerGained > 0) block.Notes.Add("Ritual power gained: " + progress.RitualPowerGained.ToString("N0"));
            if (progress.ExterminatingPointsReceived > 0) block.Notes.Add("Exterminating points: " + progress.ExterminatingPointsReceived.ToString("N0"));
            if (progress.TowerFloor > 0 || progress.TowerClears > 0)
                block.Notes.Add($"Tower: floor {progress.TowerFloor:N0}, {progress.TowerClears:N0} clear(s)");

            var sold = ToMap(progress.AutoSoldItems);
            if (sold.Count > 0) block.Notes.Add("Auto-sold: " + NameList(sold, 8));
            var sacrificed = ToMap(progress.AutoSacrificedItems);
            if (sacrificed.Count > 0) block.Notes.Add("Auto-sacrificed: " + NameList(sacrificed, 8));

            var state = progress.AuthoritativeState;
            if (state != null && state.SomeLootDidNotFit) block.Notes.Add("Some loot did not fit in your inventory.");

            if (block.Gained.Count == 0 && block.Spent.Count == 0 && block.Skills.Count == 0 && totalKills == 0 && !progress.PlayerDied)
                return null;

            FillLevels(block);
            return block;
        }


        private static OfflineBlock BuildPet(PetOfflineProgression progress, bool backup)
        {
            if (progress == null) return null;

            var block = new OfflineBlock { Kind = "Pet" };
            Merge(block.Gained, ToMap(progress.ItemsReceived));
            Merge(block.Spent, ToMap(progress.ItemsLost));

            if (progress.ExperienceReceived > 0f)
            {
                block.Skills.Add(new OfflineSkillGain
                {
                    Skill = progress.Skill.ToString(),
                    Xp = progress.ExperienceReceived,
                    From = progress.OldLevel,
                    To = progress.NewLevel
                });
            }

            if (IsEmpty(block)) return null;

            var task = FindTaskName(progress.Skill, progress.TaskId);
            block.What = (backup ? "Backup task: " : "Training: ") + progress.Skill + (task != null ? " - " + task : "");
            return block;
        }


        private static bool IsEmpty(OfflineBlock block) =>
            block.Gained.Count == 0 && block.Spent.Count == 0 && block.Skills.Count == 0 && string.IsNullOrEmpty(block.What);

        private static void Add(Dictionary<int, int> map, int id, int amount)
        {
            if (amount <= 0) return;
            map.TryGetValue(id, out var have);
            map[id] = have + amount;
        }

        private static void Merge(Dictionary<int, int> into, Dictionary<int, int> from)
        {
            foreach (var kv in from) Add(into, kv.Key, kv.Value);
        }

        private static Dictionary<int, int> ToMap(GameIntMap source)
        {
            var map = new Dictionary<int, int>();
            if (source == null) return map;
            foreach (var kv in source) Add(map, kv.Key, kv.Value);
            return map;
        }

        private static void AddXp(OfflineBlock block, Skill skill, double xp)
        {
            if (xp <= 0d) return;
            var name = skill.ToString();
            foreach (var gain in block.Skills)
            {
                if (gain.Skill != name) continue;
                gain.Xp += xp;
                return;
            }
            block.Skills.Add(new OfflineSkillGain { Skill = name, Xp = xp });
        }

        private static string NameList(Dictionary<int, int> map, int max)
        {
            var parts = new List<string>();
            var shown = 0;
            foreach (var kv in map)
            {
                if (shown++ >= max) break;
                parts.Add($"x{kv.Value:N0} {NiceNames.Item(Gear.NameOf(kv.Key))}");
            }
            var text = string.Join(", ", parts);
            if (map.Count > max) text += $" (and {map.Count - max} more)";
            return text;
        }

        private static void FillLevels(OfflineBlock block)
        {
            PlayerSkills skills = null;
            try { skills = PlayerData.Instance != null ? PlayerData.Instance.Skills : null; }
            catch (Exception) { }
            if (skills == null) return;

            foreach (var gain in block.Skills)
            {
                try
                {
                    if (!Enum.TryParse(gain.Skill, out Skill skill)) continue;
                    var xpNow = skills.GetExperience(skill);
                    if (xpNow + 1d < gain.Xp) continue;
                    var to = skills.GetLevel(skill);
                    if (LevelFor(xpNow) != to) continue;
                    gain.To = to;
                    gain.From = LevelFor(xpNow - gain.Xp);
                }
                catch (Exception) { }
            }
        }

        private static int LevelFor(double xp)
        {
            var low = 1;
            var high = 200;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                var needed = -1;
                try { needed = SkillManager.GetExperienceForLevel(mid); }
                catch (Exception) { }
                if (needed > 0 && needed <= xp) low = mid;
                else high = mid - 1;
            }
            return low;
        }

        private static string TaskName(TaskType type, int id)
        {
            try
            {
                var all = TaskDatabase.Tasks;
                if (all != null && all.ContainsKey(type))
                {
                    var group = all[type];
                    if (group != null && group.ContainsKey(id))
                    {
                        var task = group[id];
                        if (task != null && !string.IsNullOrEmpty(task.Name)) return NiceNames.Item(task.Name);
                    }
                }
            }
            catch (Exception) { }
            return type + " #" + id;
        }

        private static string FindTaskName(Skill skill, int id)
        {
            try
            {
                var all = TaskDatabase.Tasks;
                if (all == null) return null;
                foreach (var type in all.Keys)
                {
                    var group = all[type];
                    if (group == null || !group.ContainsKey(id)) continue;
                    var task = group[id];
                    if (task != null && task.Skill == skill && !string.IsNullOrEmpty(task.Name)) return NiceNames.Item(task.Name);
                }
            }
            catch (Exception) { }
            return null;
        }

        private static int Fingerprint(OfflineSession session)
        {
            unchecked
            {
                var h = 17;
                h = h * 31 + session.AwaySeconds;
                foreach (var block in session.Blocks)
                {
                    h = h * 31 + block.Kind.Length;
                    foreach (var kv in block.Gained) h += kv.Key * 7 + kv.Value;
                    foreach (var kv in block.Spent) h += kv.Key * 5 + kv.Value * 3;
                    foreach (var gain in block.Skills) h += (int)Math.Min(int.MaxValue / 2d, gain.Xp);
                }
                return h;
            }
        }
    }
}
