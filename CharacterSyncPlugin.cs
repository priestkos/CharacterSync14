using System.Runtime.InteropServices;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using CharacterSync14.Config;
using CharacterSync14.Interface;
using FileInterface = FFXIVClientStructs.FFXIV.Client.System.File.FileInterface;
using GameFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;
using OpenFileMode = FFXIVClientStructs.FFXIV.Client.System.File.OpenFileMode;

namespace CharacterSync14;

/// <summary>Character Sync: every character loads the main character's hotbars, macros, keybinds and settings, because
/// the game's opening of a save file is redirected to the main character's FFXIV_CHR folder.
/// <para>Safety rule (<see cref="SyncRules.PlanStart"/>): the redirect is installed only when the app starts while no
/// character is logged in. Started mid-game, it waits for the next game start, since the logged-in character's data
/// would otherwise be saved over the main character's files.</para></summary>
public sealed class CharacterSyncPlugin : IDalamudPlugin
{
    /// <summary>This plugin's internal name: settings file, backup folder, window id.</summary>
    internal const string Name = SettingsJson.Name;

    private const string ChatCommand = "/csync";
    private const string StatusIdle = "Not syncing this session.";
    private const string StatusActive = SyncRules.Active;
    private const string StatusStartedLoggedIn =
        "Not syncing this session: Character Sync started while a character was logged in. It starts with the next game start.";
    private const string StatusHookFailed =
        "Not syncing this session: the game's file loading could not be hooked (see /xllog).";
    private const string StatusBackupFailed =
        "Not syncing this session: the character data backup failed (see /xllog). It is tried again at the next start.";

    // Per load of this plugin: a reload (a new assembly context) starts with false and takes one more backup (one more
    // rotation step) if it starts before login.
    private static bool backupTakenThisProcess;

    private readonly ConfigWindow window;
    private readonly WindowSystem windowSystem = new(SettingsJson.Name);
    private Hook<OpenFileFn>? openFileHook;
    private bool commandRegistered;
    private DateTime nextCommandTry;
    private int commandTries; // Dalamud logs an error for each refused AddHandler, so the retries stop after a while
    private const int CommandTriesMax = 30;
    private volatile bool disposed;
    private volatile bool standAside; // another copy loaded after the hook went in: open every file unchanged

    public CharacterSyncPlugin(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        pluginInterface.Create<Service>();
        Service.Log = log;
        Service.Settings = SettingsStore.Load<CharacterSyncConfig>(Service.PluginInterface, log);

        this.window = new ConfigWindow(this);
        this.windowSystem.AddWindow(this.window);
        pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi += this.ToggleMain;
        pluginInterface.UiBuilder.OpenConfigUi += this.OpenSettings;
        this.commandRegistered = this.TryAddCommand();
        if (!this.commandRegistered)
            log.Warning("{Command} is taken (KosHome's Character Sync app); trying again every second", ChatCommand);
        Service.Framework.Update += this.OnUpdate;
        pluginInterface.ActivePluginsChanged += this.OnActivePluginsChanged;

        if (this.OtherCopyLoaded() is { } blocked)
        {
            this.status = blocked;
            log.Warning("Character Sync: {Reason}", blocked);
            return;
        }

        var settings = Service.Settings;
        var plan = SyncRules.PlanStart(Service.Client.IsLoggedIn, settings.IsEnabled, settings.Cid, backupTakenThisProcess);
        if (plan.WarnRestartNeeded)
            Notify(NotificationType.Warning, "Restart required!",
                   "Character Sync was started with a character logged in and stays off until the game is restarted.");

        if (!plan.InstallHook)
        {
            this.status = StatusStartedLoggedIn;
            return;
        }

        // Fail closed: the redirect is installed only after this game start's backup exists (or one was already made
        // this process). A failed backup is not counted, so the next start of the app tries again.
        var outcome = SyncRules.BeginSession(plan, backupTakenThisProcess, TakeBackup);
        backupTakenThisProcess = outcome.BackedUpThisProcess;
        if (outcome.BackupFailed)
        {
            this.status = StatusBackupFailed;
            if (settings.IsEnabled) // the status line always says it; the toast is only for users who turned syncing on
                Notify(NotificationType.Error, "Sync off: backup failed",
                       "Character Sync could not back up the character data files and syncs nothing this session. Details are in /xllog.");
            return;
        }

        if (outcome.InstallHook)
            this.InstallHook();
    }

    // The exact shape of FFXIVClientStructs' FileInterface.OpenFile.
    private unsafe delegate byte OpenFileFn(FileInterface* fileInterface, char* widePath, OpenFileMode mode);

    /// <summary>This plugin's backups: pluginConfigs/CharacterSync14/backups.</summary>
    internal static string BackupsFolder => Path.Combine(Service.PluginInterface.GetPluginConfigDirectory(), "backups");

    /// <summary>Backups made before this plugin: by KosHome's Character Sync app, then by the Dalamud.CharacterSync
    /// plugin. Only ever opened for viewing; this plugin never writes, prunes or deletes there.</summary>
    internal static (string Label, string Folder)[] OlderBackupsFolders =>
    [
        ("Open KosHome app's backups", Path.Combine(Service.PluginInterface.ConfigFile.DirectoryName!, "KosHome", SyncRules.OfficialPlugin, "backups")),
        ("Open old plugin's backups", Path.Combine(Service.PluginInterface.ConfigFile.DirectoryName!, SyncRules.OfficialPlugin, "backups")),
    ];

    /// <summary>One line for the window: is the redirect active this session, and if not, why.</summary>
    internal string Status => this.status == StatusActive
        ? SyncRules.ActiveStatus(Service.Settings.IsEnabled, Service.Settings.Cid)
        : this.status;

    private string status = StatusIdle;

    private void ToggleMain() => this.window.Toggle();

    private void OpenSettings() => this.window.IsOpen = true;

    public void Dispose()
    {
        this.disposed = true;
        Service.PluginInterface.ActivePluginsChanged -= this.OnActivePluginsChanged;
        Service.Framework.Update -= this.OnUpdate;
        this.openFileHook?.Dispose();
        this.openFileHook = null;
        if (this.commandRegistered)
            Service.Commands.RemoveHandler(ChatCommand);
        Service.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenSettings;
        Service.PluginInterface.UiBuilder.OpenMainUi -= this.ToggleMain;
        Service.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        this.windowSystem.RemoveAllWindows();
        this.window.Dispose();
    }

    /// <summary>/csync can still belong to KosHome's Character Sync app (an older KosHome does not stop it for this
    /// plugin); tried again every second until it is free.</summary>
    private bool TryAddCommand() =>
        Service.Commands.AddHandler(ChatCommand, new CommandInfo((_, _) => this.window.Toggle())
        {
            HelpMessage = "Opens the Character Sync settings.",
            ShowInHelp = true,
        });

    private void OnUpdate(IFramework _)
    {
        if (this.commandRegistered || this.commandTries >= CommandTriesMax || DateTime.UtcNow < this.nextCommandTry)
            return;
        this.nextCommandTry = DateTime.UtcNow.AddSeconds(1);
        if (this.commandRegistered = this.TryAddCommand())
            Service.Log.Information("{Command} registered", ChatCommand);
        else if (++this.commandTries == CommandTriesMax)
            Service.Log.Warning("{Command} is still taken after {Tries} tries; open the settings from /xlplugins until the game restarts", ChatCommand, CommandTriesMax);
    }

    /// <summary>The official Dalamud.CharacterSync, or a KosHome that still carries its Character Sync app, is loaded.
    /// The KosHome check looks for the app's type in a loaded KosHome assembly (read only, nothing is created); a
    /// KosHome unloaded moments ago can still count, which only keeps syncing off.</summary>
    private string? OtherCopyLoaded()
    {
        try
        {
            var plugins = Service.PluginInterface.InstalledPlugins.Where(p => p.IsLoaded).Select(p => p.InternalName).ToHashSet();
            var kosHomeApp = plugins.Contains("KosHome") &&
                             System.Runtime.Loader.AssemblyLoadContext.All
                                   .SelectMany(c => c.Assemblies)
                                   .Any(a => a.GetName().Name == "KosHome" && a.GetType(SyncRules.KosHomeAppType, throwOnError: false) is not null);
            return SyncRules.OtherCopy(plugins.Contains(SyncRules.OfficialPlugin), kosHomeApp);
        }
        catch (Exception ex)
        {
            Service.Log.Error(ex, "Character Sync: could not list the loaded plugins; syncing stays off this session.");
            return "Not syncing this session: the loaded plugins could not be checked (see /xllog).";
        }
    }

    /// <summary>A copy loading later turns this one's redirect into a pass-through, as KosHome stopped its app when the
    /// official plugin loaded. The hook itself stays until Dispose: removing it mid-session while the game may be inside
    /// the detour on another thread is a risk the pass-through does not take. May arrive off the framework thread.</summary>
    private void OnActivePluginsChanged(IActivePluginsChangedEventArgs args) =>
        Service.Framework.RunOnFrameworkThread(() =>
        {
            try
            {
                if (this.disposed || this.openFileHook is null || this.standAside || this.OtherCopyLoaded() is not { } blocked)
                    return;
                this.standAside = true;
                this.status = blocked;
                Service.Log.Warning("Character Sync: redirect off for the rest of the session: {Reason}", blocked);
                Notify(NotificationType.Warning, "Sync stopped", blocked);
            }
            catch (Exception ex)
            {
                Service.Log.Error(ex, "Character Sync: plugin check failed");
            }
        });

    private static void Notify(NotificationType type, string shortText, string text) =>
        Service.Notifications.AddNotification(new Notification
        {
            Type = type,
            Content = text,
            MinimizedText = shortText,
            InitialDuration = TimeSpan.FromMinutes(1),
        });

    /// <summary>True only when a new backup folder was made (BackupRotation.Run returns null on any failure).</summary>
    private static unsafe bool TakeBackup()
    {
        var framework = GameFramework.Instance();
        var userFolder = framework is null ? string.Empty : framework->UserPathString;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return BackupRotation.Run(userFolder, BackupsFolder, now, Service.Settings.BackupCount, new DalamudBackupLog()) is not null;
    }

    private static bool IsShared(string datName) =>
        SyncRules.FileFor(datName) is { } file && Service.Settings.Switch(file);

    private unsafe void InstallHook()
    {
        try
        {
            // Resolved by Dalamud's copy of ClientStructs at game start, so it tracks their signature for this game build.
            var target = FileInterface.Addresses.OpenFile.Value;
            if (target == 0)
                throw new InvalidOperationException("FileInterface.OpenFile has no address in FFXIVClientStructs.");

            Service.Log.Verbose($"Character Sync: hooking FileInterface.OpenFile at {target:X}");
            this.openFileHook = Service.GameInterop.HookFromAddress<OpenFileFn>(target, this.OnOpenFile);
            this.openFileHook.Enable();
            this.status = StatusActive;
        }
        catch (Exception ex)
        {
            this.status = StatusHookFailed;
            Service.Log.Error(ex, "Character Sync: hooking FileInterface.OpenFile failed; no character data is synced this session.");
            Notify(NotificationType.Error, "Sync unavailable",
                   "Character Sync could not hook the game's file loading and syncs nothing this session. Details are in /xllog.");
        }
    }

    // Runs for every file the game opens: cheap checks first, no string until the path names an FFXIV_CHR folder, and
    // nothing may escape (an exception here would reach the game).
    private unsafe byte OnOpenFile(FileInterface* self, char* rawPath, OpenFileMode openMode)
    {
        try
        {
            var settings = Service.Settings;
            if (rawPath != null && !this.standAside && settings.IsEnabled && settings.Cid != 0)
            {
                var pathView = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(rawPath);
                if (SavePathRedirect.MightBeSaveFile(pathView)
                    && SavePathRedirect.TryRewrite(new string(pathView), settings.Cid, IsShared, out var redirected))
                {
                    Service.Log.Debug($"Character Sync: opening {redirected}");

                    // A pinned .NET string ends in '\0' and cannot move until the original call returns.
                    fixed (char* redirectedPtr = redirected)
                        return this.openFileHook!.Original(self, redirectedPtr, openMode);
                }
            }
        }
        catch (Exception ex)
        {
            Service.Log.Error(ex, "Character Sync: save-file redirect failed; the file opens unchanged.");
        }

        return this.openFileHook!.Original(self, rawPath, openMode);
    }

    private sealed class DalamudBackupLog : IBackupLog
    {
        public void Info(string message) => Service.Log.Information(message);

        public void Warn(string message) => Service.Log.Warning(message);

        public void Error(Exception? ex, string message) => Service.Log.Error(ex, message);
    }
}
