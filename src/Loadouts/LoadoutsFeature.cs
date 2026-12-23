using System;
using System.IO;
using UnityEngine;

namespace IdleX.Loadouts
{
    internal static class LoadoutsFeature
    {
        public static readonly bool EnableSharing = true;   // not a const, so the "sharing off" branches don't raise unreachable-code warnings

        internal static ModLogger Logger => IdleX.Plugin.Logger;

        public static bool Enabled => IdleX.Plugin.LoadoutsEnabled.Value;

        public static bool NativeUi => IdleX.Plugin.LoadoutsNativeUi == null || IdleX.Plugin.LoadoutsNativeUi.Value;

        public static string DataFolder { get; } =
            Path.Combine(BepInEx.Paths.PluginPath, "IdleX", "loadouts");

        public static void Init()
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                MigrateFromStandaloneMod();
            }
            catch (Exception e)
            {
                Logger.LogWarning("[Loadouts] Couldn't prepare the data folder: " + e.Message);
            }

            SkillLoadoutCapture.LoadCache();
        }

        private static void MigrateFromStandaloneMod()
        {
            var plugins = BepInEx.Paths.PluginPath;
            var candidates = new[] { Path.Combine(plugins, "SentinelLoadouts"), plugins };

            var copied = 0;
            foreach (var folder in candidates)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.GetFiles(folder, "skill_cache_*.json", SearchOption.TopDirectoryOnly))
                {
                    var target = Path.Combine(DataFolder, Path.GetFileName(file));
                    if (File.Exists(target)) continue;
                    File.Copy(file, target);
                    copied++;
                }
            }

            if (copied > 0) Logger.LogInfo($"[Loadouts] Copied {copied} skill slot cache file(s) from the standalone mod.");
        }
    }
}
