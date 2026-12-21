using Dalamud.Configuration;

namespace CharacterSync14.Config;

/// <summary>Character Sync's settings. The class name, namespace and every public member name, type and default are
/// a file format: saved settings (KosHome's app's and the Dalamud.CharacterSync plugin's, mapped by SettingsJson) must keep loading.
/// Public fields so the window can bind them by reference.</summary>
public class CharacterSyncConfig : IPluginConfiguration
{
    public int Version { get; set; } = 0;

    /// <summary>Master switch for redirecting save files.</summary>
    public bool IsEnabled = true;

    // One switch per shared save file; SyncRules.Files says which .DAT each controls.
    public bool SyncHotbars = true;
    public bool SyncMacro = true;
    public bool SyncKeybind = true;
    public bool SyncLogfilter = true;
    public bool SyncCharSettings = true;
    public bool SyncKeyboardSettings = true;
    public bool SyncGamepadSettings = true;
    public bool SyncCardSets = true;

    /// <summary>On by default: versions before the switch existed always shared the HUD layout.</summary>
    public bool SyncHudLayout = true;

    /// <summary>Content id of the main character (the hex after FFXIV_CHR in its folder name); 0 = none chosen.</summary>
    public ulong Cid;

    /// <summary>"Name on World" of the main character, for display only.</summary>
    public string SetName = string.Empty;

    /// <summary>How many finished backups to keep.</summary>
    public int BackupCount = 7;

    /// <summary>The family look's frosted window: the game shows through, blurred. Off by default.</summary>
    public bool FrostedWindow { get; set; }

    /// <summary>The switch field for one save file, by reference, for reading and for the window's checkboxes.</summary>
    internal ref bool Switch(SyncedFile file)
    {
        switch (file)
        {
            case SyncedFile.Hotbars: return ref this.SyncHotbars;
            case SyncedFile.Macros: return ref this.SyncMacro;
            case SyncedFile.Keybinds: return ref this.SyncKeybind;
            case SyncedFile.ChatLogFilters: return ref this.SyncLogfilter;
            case SyncedFile.CharacterSettings: return ref this.SyncCharSettings;
            case SyncedFile.KeyboardSettings: return ref this.SyncKeyboardSettings;
            case SyncedFile.GamepadSettings: return ref this.SyncGamepadSettings;
            case SyncedFile.CardSets: return ref this.SyncCardSets;
            case SyncedFile.HudLayout: return ref this.SyncHudLayout;
            default: throw new ArgumentOutOfRangeException(nameof(file), file, null);
        }
    }

    /// <summary>Writes the settings to pluginConfigs/CharacterSync14/CharacterSync14.json.</summary>
    public void Save() => SettingsStore.Save(Service.PluginInterface, this);
}
