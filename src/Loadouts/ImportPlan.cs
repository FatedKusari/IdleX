using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using IdleMMOServer.Scripts.Shared.Content.Combat;
using Popups;

namespace IdleX.Loadouts
{

    public sealed class ImportPlan
    {
        public readonly List<CombatEntry> Combat = new List<CombatEntry>();
        public readonly List<SkillImportJob> Skill = new List<SkillImportJob>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Overwrites = new List<string>();

        public bool HasWork => Combat.Count > 0 || Skill.Count > 0;
        public bool NeedsLoadoutsPage => Skill.Count > 0 && UnityEngine.Object.FindObjectOfType<LoadoutsPopup>() == null;

        public static ImportPlan Build(LoadoutBundle bundle, bool allowPartial, bool overwriteSkill)
        {
            var plan = new ImportPlan();
            plan.PlanCombat(bundle, allowPartial);
            plan.PlanSkill(bundle, allowPartial, overwriteSkill);
            return plan;
        }


        private void PlanCombat(LoadoutBundle bundle, bool allowPartial)
        {
            if (bundle.combat.Count == 0) return;

            var own = CombatLoadoutIO.Own();
            if (own == null || own.Loadouts == null)
            {
                Warnings.Add($"Combat loadouts ({bundle.combat.Count}) skipped: yours aren't loaded yet. Open the Combat loadouts screen once, then try again.");
                return;
            }

            var max = CombatLoadoutConstants.MAX_LOADOUTS;
            var used = own.Loadouts.Count;
            var space = Math.Max(0, max - used);
            var noSpace = new List<string>();

            foreach (var e in bundle.combat)
            {
                var report = Gear.Check(e.items.Select(i => i.id));
                var label = string.IsNullOrWhiteSpace(e.name) ? "(unnamed)" : e.name;

                if (report.Usable.Count == 0)
                {
                    Warnings.Add($"Combat '{label}': skipped - nothing in it is usable for you ({report.Missing.Count} missing, {report.Invalid.Count} unusable).");
                    continue;
                }
                if (!report.Complete && !allowPartial)
                {
                    Warnings.Add($"Combat '{label}': skipped - you're missing {Names(report.Missing.Concat(report.Invalid))}.");
                    continue;
                }
                if (Combat.Count >= space)
                {
                    noSpace.Add(label);
                    continue;
                }

                Combat.Add(e);
                if (!report.Complete)
                    Warnings.Add($"Combat '{label}': will be created WITHOUT {Names(report.Missing.Concat(report.Invalid))}.");
            }

            if (noSpace.Count > 0)
                Warnings.Add($"Not enough combat loadout space ({used}/{max} used, room for {space}). Not imported: {string.Join(", ", noSpace)}.");
        }


        private void PlanSkill(LoadoutBundle bundle, bool allowPartial, bool overwrite)
        {
            if (bundle.skill.Count == 0) return;

            var unlocked = SkillLoadoutCapture.UnlockedSlotCount();
            if (unlocked <= 0)
            {
                Warnings.Add($"Skill loadouts ({bundle.skill.Count}) skipped: couldn't work out how many slots you have. Open the Loadouts page once, then try again.");
                return;
            }

            var free = new List<int>();
            var taken = new List<int>();
            var unknown = new List<int>();   // not scanned yet
            for (var i = 0; i < unlocked; i++)
            {
                if (!SkillLoadoutCapture.Slots.TryGetValue(i, out var s)) unknown.Add(i);
                else if (s.items.Count == 0) free.Add(i);
                else taken.Add(i);
            }

            // Which shared loadouts can actually be used?
            var candidates = new List<SkillImportJob>();
            foreach (var e in bundle.skill.OrderBy(x => x.slot))
            {
                var report = Gear.Check(e.items.Select(i => i.id));
                var label = string.IsNullOrWhiteSpace(e.name) ? $"Loadout {e.slot + 1}" : e.name;

                if (report.Usable.Count == 0)
                {
                    Warnings.Add($"Skill '{label}': skipped - nothing in it is usable for you ({report.Missing.Count} missing, {report.Invalid.Count} unusable).");
                    continue;
                }
                if (!report.Complete && !allowPartial)
                {
                    Warnings.Add($"Skill '{label}': skipped - you're missing {Names(report.Missing.Concat(report.Invalid))}.");
                    continue;
                }
                if (!report.Complete)
                    Warnings.Add($"Skill '{label}': will be saved WITHOUT {Names(report.Missing.Concat(report.Invalid))}.");

                candidates.Add(new SkillImportJob { Name = label, Ids = report.Usable });
            }
            if (candidates.Count == 0) return;

            var targets = new List<int>(free);
            if (candidates.Count > targets.Count && overwrite)
                targets.AddRange(unknown.Concat(taken).OrderBy(x => x));

            var fit = Math.Min(candidates.Count, targets.Count);
            for (var i = 0; i < fit; i++)
            {
                candidates[i].Slot = targets[i];
                Skill.Add(candidates[i]);
                if (!free.Contains(targets[i]))
                    Overwrites.Add($"Slot {targets[i] + 1} ({SlotLabel(targets[i])}) {(unknown.Contains(targets[i]) ? "- not scanned, may hold items" : "- holds items")} will be overwritten by '{candidates[i].Name}'.");
            }

            if (candidates.Count > fit)
            {
                var left = candidates.Skip(fit).Select(c => c.Name);
                var msg = $"Not enough skill slots: you have {unlocked} unlocked, {free.Count} known to be empty" +
                          (unknown.Count > 0 ? $", {unknown.Count} not scanned yet" : "") + ". " +
                          $"No room for: {string.Join(", ", left)}.";
                if (!overwrite) msg += " Turn on 'Overwrite' to use slots that already hold items" + (unknown.Count > 0 ? ", or scan your slots first so empty ones are found." : ".");
                Warnings.Add(msg);
            }
        }


        public string Describe(bool forConfirm)
        {
            var sb = new StringBuilder();

            if (HasWork)
            {
                sb.AppendLine(forConfirm ? "This will import:" : "Would import:");
                if (Combat.Count > 0) sb.AppendLine($"  Combat loadouts: {Combat.Count}");
                if (Skill.Count > 0)
                {
                    sb.AppendLine($"  Skill loadouts: {Skill.Count}");
                    foreach (var j in Skill) sb.AppendLine($"    Slot {j.Slot + 1}: {j.Name}");
                }
            }
            else sb.AppendLine("Nothing can be imported.");

            if (Overwrites.Count > 0)
            {
                sb.AppendLine().AppendLine("These slots will be OVERWRITTEN:");
                foreach (var o in Overwrites) sb.AppendLine("  " + o);
            }

            if (Warnings.Count > 0)
            {
                sb.AppendLine().AppendLine("Heads up:");
                foreach (var w in Warnings) sb.AppendLine("  " + w);
            }

            if (forConfirm && HasWork)
                sb.AppendLine().AppendLine("Your gear changes temporarily while this runs and is put back at the end. Don't touch your equipment meanwhile.");

            return sb.ToString().TrimEnd();
        }

        private static string SlotLabel(int slot)
        {
            var names = SkillLoadoutCapture.SlotNames;
            return slot < names.Count && !string.IsNullOrWhiteSpace(names[slot]) ? names[slot] : $"Loadout {slot + 1}";
        }

        private static string Names(IEnumerable<int> ids)
        {
            var list = ids.Distinct().Select(i => NiceNames.Item(Gear.NameOf(i))).ToList();
            if (list.Count == 0) return "nothing";
            return string.Join(", ", list.Take(4)) + (list.Count > 4 ? $" (+{list.Count - 4} more)" : "");
        }
    }
}
