using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using CharacterSync14.Config;
using KosLib;

namespace CharacterSync14.Interface;

/// <summary>Character Sync's settings window. Every change is saved the frame it happens. The family look: KosLib's
/// KosMos material window theme (pushed in PreDraw, popped in PostDraw, as the window background only applies when
/// pushed before Begin), its Material buttons and switches.</summary>
internal sealed class ConfigWindow : Window, IDisposable
{
    private static readonly string[] Introduction =
    [
        "Character Sync lets all your characters share one character's save data.",
        "Log in on your main character and press the button below: from then on, every login uses that character's save data.",
        "Your save files themselves are never changed.",
        "A game restart is recommended after you change these settings.",
        "Changes are saved as you make them.",
    ];

    private readonly CharacterSyncPlugin app;
    private KosTheme.Scope? windowTheme;

    public ConfigWindow(CharacterSyncPlugin app)
        : base("Character Sync###" + CharacterSyncPlugin.Name)
    {
        this.app = app;
    }

    public void Dispose() => this.windowTheme?.Dispose();

    public override void PreDraw()
    {
        this.windowTheme?.Dispose();
        var frosted = Service.Settings.FrostedWindow;
        this.AllowBackgroundBlur = !frosted; // the frosted look draws its own blur
        this.windowTheme = KosTheme.PushWindow(KosAccent.KosMos, material: true, frosted: frosted);
    }

    public override void PostDraw()
    {
        this.windowTheme?.Dispose();
        this.windowTheme = null;
    }

    public override void Draw()
    {
        KosTheme.Frost();
        this.DrawHeader();

        var player = Service.Player;
        if (!player.IsLoaded)
        {
            ImGui.Text("Log in to a character to use these settings.");
            return;
        }

        var settings = Service.Settings;
        var dirty = MaterialKos.Switch("Enable syncing", ref settings.IsEnabled);
        dirty |= DrawMainCharacter(settings, player);

        ImGui.Dummy(new Vector2(5, 5));
        ImGui.TextWrapped($"The logged in character is {Describe(player)} (FFXIV_CHR{player.ContentId:X16})");
        ImGui.Dummy(new Vector2(20, 20));

        dirty |= DrawBackups(settings);

        // Non-short-circuit "|=": every switch is drawn every frame.
        foreach (var (file, _, label) in SyncRules.Files)
            dirty |= MaterialKos.Switch(label, ref settings.Switch(file));

        ImGui.Spacing();
        var frostedWindow = settings.FrostedWindow;
        if (MaterialKos.Switch("Frosted window", ref frostedWindow))
        {
            settings.FrostedWindow = frostedWindow;
            dirty = true;
        }

        Kos.HelpMarker("The game shows through the window, blurred.");

        if (dirty)
        {
            settings.Save();
            Service.Log.Information("Character Sync settings saved.");
        }

        ImGui.Separator();
        if (MaterialKos.Button("Close", MaterialButton.Text, FontAwesomeIcon.Times))
            this.IsOpen = false;
    }

    private static string Describe(IPlayerState player) => $"{player.CharacterName} on {player.HomeWorld.Value.Name}";

    private static bool DrawMainCharacter(CharacterSyncConfig settings, IPlayerState player)
    {
        var dirty = false;
        if (MaterialKos.Button("Set save data to current character", MaterialButton.Filled, FontAwesomeIcon.UserCheck))
        {
            settings.Cid = player.ContentId;
            settings.SetName = Describe(player);
            dirty = true;
        }

        if (settings.Cid == 0)
        {
            ImGui.Text("No main character is chosen yet.");
            ImGui.Text("Press the button above while logged in on the character whose save data everyone should use.");
            return dirty;
        }

        SameLineIfFits(ButtonWidth("Clear main character", FontAwesomeIcon.UserTimes));
        if (MaterialKos.Button("Clear main character", MaterialButton.Text, FontAwesomeIcon.UserTimes))
        {
            settings.Cid = 0;
            settings.SetName = string.Empty;
            return true;
        }

        ImGui.TextWrapped($"Currently set to {settings.SetName} (FFXIV_CHR{settings.Cid:X16})");
        return dirty;
    }

    private static bool DrawBackups(CharacterSyncConfig settings)
    {
        var dirty = false;
        ImGui.Text("Backups to keep:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(150);
        if (ImGui.InputInt("##backupCount", ref settings.BackupCount, 1, 10))
        {
            if (settings.BackupCount < 1)
                settings.BackupCount = 1;
            dirty = true;
        }

        if (MaterialKos.Button("Open Backups Folder", MaterialButton.Tonal, FontAwesomeIcon.FolderOpen))
            ShowFolder(CharacterSyncPlugin.BackupsFolder);

        foreach (var (label, folder) in CharacterSyncPlugin.OlderBackupsFolders)
        {
            if (!Directory.Exists(folder))
                continue;
            SameLineIfFits(ButtonWidth(label, FontAwesomeIcon.FolderOpen));
            if (MaterialKos.Button(label, MaterialButton.Tonal, FontAwesomeIcon.FolderOpen))
                ShowFolder(folder);
        }

        return dirty;
    }

    /// <summary>The width MaterialKos.Button draws <paramref name="label"/> at (its own formula: 0.6 x frame height
    /// padding each side, the icon and a 0.25 x frame height gap before the label).</summary>
    private static float ButtonWidth(string label, FontAwesomeIcon icon)
    {
        var h = ImGui.GetFrameHeight();
        var iconWidth = 0f;
        if (icon != FontAwesomeIcon.None)
        {
            using (ImRaii.PushFont(UiBuilder.IconFont))
                iconWidth = ImGui.CalcTextSize(icon.ToIconString()).X + MathF.Round(h * 0.25f);
        }

        return iconWidth + ImGui.CalcTextSize(label.Split("##")[0]).X + 2 * MathF.Round(h * 0.6f);
    }

    /// <summary>Puts the next item on the previous item's line when <paramref name="width"/> still fits there, else
    /// leaves it on the next line, so a wider Material button wraps instead of being clipped.</summary>
    private static void SameLineIfFits(float width)
    {
        var right = ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + width;
        var limit = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        if (right <= limit)
            ImGui.SameLine();
    }

    /// <summary>Opens a folder in Explorer, creating it first when missing (a no-op for one that exists). Never throws.</summary>
    private static void ShowFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Dalamud.Utility.Util.OpenLink(folder);
        }
        catch (Exception ex)
        {
            Service.Log.Error(ex, "Character Sync: could not open {Folder}.", folder);
        }
    }

    private void DrawHeader()
    {
        ImGui.PushTextWrapPos();
        foreach (var line in Introduction)
            ImGui.Text(line);
        ImGui.Spacing();
        ImGui.Text(this.app.Status);
        ImGui.PopTextWrapPos();
        ImGui.Separator();
    }
}
