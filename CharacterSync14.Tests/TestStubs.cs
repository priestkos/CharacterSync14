// The Dalamud-side names CharacterSyncConfig.cs touches, so the harness compiles the real settings class.
namespace Dalamud.Configuration
{
    public interface IPluginConfiguration
    {
        int Version { get; set; }
    }
}

namespace CharacterSync14
{
    internal static class Service
    {
        internal static object? PluginInterface => null;
    }

    internal static class SettingsStore
    {
        internal static void Save(object? pi, object config) => throw new InvalidOperationException("not in the harness");
    }
}
