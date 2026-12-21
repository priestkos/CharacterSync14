using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using CharacterSync14.Config;

namespace CharacterSync14;

/// <summary>Static access to what Character Sync uses. The injected members are filled by
/// <c>IDalamudPluginInterface.Create&lt;Service&gt;()</c> in the app's constructor; the log and settings are set there.</summary>
internal sealed class Service
{
    internal static CharacterSyncConfig Settings { get; set; } = null!;

    internal static IPluginLog Log { get; set; } = null!;

    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static IClientState Client { get; private set; } = null!;

    [PluginService]
    internal static IPlayerState Player { get; private set; } = null!;

    [PluginService]
    internal static ICommandManager Commands { get; private set; } = null!;

    [PluginService]
    internal static IGameInteropProvider GameInterop { get; private set; } = null!;

    [PluginService]
    internal static INotificationManager Notifications { get; private set; } = null!;

    [PluginService]
    internal static IFramework Framework { get; private set; } = null!;
}
