using BepInEx.Logging;

namespace IdleX
{

    internal sealed class ModLogger
    {
        private readonly ManualLogSource _source;

        public ModLogger(ManualLogSource source) => _source = source;

        private static bool Muted => ModConfig.DisableConsoleOutput != null && ModConfig.DisableConsoleOutput.Value;
        private static bool ErrorsStillShown => ModConfig.ShowErrorsWhenDisabled == null || ModConfig.ShowErrorsWhenDisabled.Value;

        public void LogInfo(object data)
        {
            if (!Muted) _source.LogInfo(data);
        }

        public void LogWarning(object data)
        {
            if (!Muted) _source.LogWarning(data);
        }

        public void LogError(object data)
        {
            if (!Muted || ErrorsStillShown) _source.LogError(data);
        }
    }
}
