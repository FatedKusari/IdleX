using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;

namespace IdleX
{

    internal static class ModConfig
    {
        public static string Folder { get; } = ResolveFolder();

        public static ConfigFile Settings { get; private set; }

        public static ConfigEntry<bool> DisableConsoleOutput { get; private set; }
        public static ConfigEntry<bool> ShowErrorsWhenDisabled { get; private set; }

        public static void Init()
        {
            Directory.CreateDirectory(Folder);

            var file = new ConfigFile(Path.Combine(Folder, "IdleX.cfg"), true);
            Settings = file;

            DisableConsoleOutput = file.Bind("Logging", "DisableConsoleOutput", true,
                "Set to true (the default) to stop IdleX writing to the BepInEx console and LogOutput.log. " +
                "Set to false to see its messages, e.g. when problems need a solution.");

            ShowErrorsWhenDisabled = file.Bind("Logging", "ShowErrorsWhenDisabled", true,
                "When DisableConsoleOutput is true, still show real errors (recommended). " +
                "Set to false to silence the mod completely.");

            file.Save();
        }

        private static string ResolveFolder()
        {
            try
            {
                var location = typeof(ModConfig).Assembly.Location;
                var folder = string.IsNullOrEmpty(location) ? null : Path.GetDirectoryName(location);
                if (!string.IsNullOrEmpty(folder)) return folder;
            }
            catch
            {
            }
            return Path.Combine(BepInEx.Paths.PluginPath, "IdleX");
        }
    }
}
