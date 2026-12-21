using CharacterSync14;

var checks = 0;
var failures = 0;

void Check(string name, bool condition, string detail)
{
    checks++;
    if (condition) return;
    failures++;
    Console.WriteLine($"FAIL {name}: {detail}");
}

// ---- Path rewrite ----------------------------------------------------------------------------------------------
const ulong Main = 0x0040_0000_0000_0001;
const string Alt = "FFXIV_CHR0040000000000002";
const string MainFolder = "FFXIV_CHR0040000000000001";
var roots = new[]
{
    "C:/Users/me/Documents/My Games/FINAL FANTASY XIV - A Realm Reborn/",
    @"C:\Users\me\Documents\My Games\FINAL FANTASY XIV - A Realm Reborn\",
};
var all = (string _) => true;

foreach (var root in roots)
{
    foreach (var dat in new[] { "HOTBAR.DAT", "MACRO.DAT", "KEYBIND.DAT", "LOGFLTR.DAT", "COMMON.DAT", "CONTROL0.DAT", "CONTROL1.DAT", "GS.DAT", "ADDON.DAT" })
    {
        var moved = SavePathRedirect.TryRewrite($"{root}{Alt}/{dat}", Main, all, out var newPath);
        Check($"rewrite-{dat}", moved && newPath == $"{root}{MainFolder}/{dat}", $"{moved} {newPath}");
    }

    // Per-character files stay with the character, whatever the settings say.
    foreach (var dat in new[] { "ITEMODR.DAT", "ITEMFDR.DAT", "GEARSET.DAT", "UISAVE.DAT", "chat.log", "log/00000000.log" })
    {
        var path = $"{root}{Alt}/{dat}";
        var moved = SavePathRedirect.TryRewrite(path, Main, all, out var newPath);
        Check($"never-{dat}", !moved && newPath == path, $"{moved} {newPath}");
    }

    var hotbar = $"{root}{Alt}/HOTBAR.DAT";
    Check("setting-off", !SavePathRedirect.TryRewrite(hotbar, Main, d => d != "HOTBAR.DAT", out var p1) && p1 == hotbar, p1);
    Check("no-main-set", !SavePathRedirect.TryRewrite(hotbar, 0, all, out var p2) && p2 == hotbar, p2);
    Check("sync-gets-dat-name", SavePathRedirect.TryRewrite(hotbar, Main, d => d == "HOTBAR.DAT", out _), "callback saw another name");
}

Check("not-a-save-file", !SavePathRedirect.TryRewrite("C:/game/sqpack/ffxiv/000000.win32.dat0", Main, all, out _), "rewrote a game file");
Check("precheck-hit", SavePathRedirect.MightBeSaveFile($"x/{Alt}/HOTBAR.DAT"), "missed a save path");
Check("precheck-miss", !SavePathRedirect.MightBeSaveFile("C:/game/sqpack/ffxiv/000000.win32.dat0"), "flagged a game file");
// Pattern details the rewrite must keep: the last FFXIV_CHR wins, and everything up to the last "/" is replaced.
Check("last-marker-wins", SavePathRedirect.TryRewrite("x/FFXIV_CHR1/FFXIV_CHR2/HOTBAR.DAT", Main, all, out var nested)
      && nested == $"x/FFXIV_CHR1/{MainFolder}/HOTBAR.DAT", nested);
Check("sub-folder-flattened", SavePathRedirect.TryRewrite("x/FFXIV_CHR1/sub/HOTBAR.DAT", Main, all, out var sub)
      && sub == $"x/{MainFolder}/HOTBAR.DAT", sub);
Check("main-to-main", SavePathRedirect.TryRewrite($"x/{MainFolder}/HOTBAR.DAT", Main, all, out var same) && same == $"x/{MainFolder}/HOTBAR.DAT", same);

// ---- Per-file switches and start-up rules -----------------------------------------------------------------------
var expectedFiles = new (string Dat, SyncedFile File, string Label)[]
{
    ("HOTBAR.DAT", SyncedFile.Hotbars, "Sync Hotbars"), ("MACRO.DAT", SyncedFile.Macros, "Sync Macros"),
    ("KEYBIND.DAT", SyncedFile.Keybinds, "Sync Keybinds"), ("LOGFLTR.DAT", SyncedFile.ChatLogFilters, "Sync Chatlog Settings"),
    ("COMMON.DAT", SyncedFile.CharacterSettings, "Sync Character Settings"), ("CONTROL0.DAT", SyncedFile.KeyboardSettings, "Sync Keyboard Settings"),
    ("CONTROL1.DAT", SyncedFile.GamepadSettings, "Sync Gamepad Settings"), ("GS.DAT", SyncedFile.CardSets, "Sync Card Sets and Verminion Settings"),
    ("ADDON.DAT", SyncedFile.HudLayout, "Sync HUD Layout (ADDON.DAT)"),
};
Check("switch-table-size", SyncRules.Files.Count == expectedFiles.Length, SyncRules.Files.Count.ToString());
for (var i = 0; i < expectedFiles.Length; i++)
{
    var (dat, file, label) = expectedFiles[i];
    Check($"switch-{dat}", SyncRules.FileFor(dat) == file, SyncRules.FileFor(dat)?.ToString() ?? "null");
    Check($"switch-order-{dat}", i < SyncRules.Files.Count && SyncRules.Files[i] == (file, dat, label),
          i < SyncRules.Files.Count ? SyncRules.Files[i].ToString() : "missing");
}

foreach (var dat in new[] { "ITEMODR.DAT", "ITEMFDR.DAT", "GEARSET.DAT", "UISAVE.DAT", "hotbar.dat", "HOTBAR.DAT.bak", "chat.log", "" })
    Check($"switch-none-{dat}", SyncRules.FileFor(dat) is null, SyncRules.FileFor(dat)?.ToString() ?? "null");

// Logged in: never hook, never back up, whatever else is set; warn only when syncing is otherwise set up.
foreach (var enabled in new[] { true, false })
foreach (var cid in new[] { 0UL, Main })
foreach (var backedUp in new[] { true, false })
{
    var plan = SyncRules.PlanStart(true, enabled, cid, backedUp);
    Check($"start-loggedin-{enabled}-{cid}-{backedUp}",
          !plan.InstallHook && !plan.RunBackup && plan.WarnRestartNeeded == (enabled && cid != 0), plan.ToString());

    // Logged out: always hook (enabling later must work without a restart of the app), back up once per process.
    var outPlan = SyncRules.PlanStart(false, enabled, cid, backedUp);
    Check($"start-loggedout-{enabled}-{cid}-{backedUp}",
          outPlan.InstallHook && outPlan.RunBackup == !backedUp && !outPlan.WarnRestartNeeded, outPlan.ToString());
}

// ---- B06.7: the redirect is installed only after the session backup succeeded --------------------------------------
{
    var startPlan = SyncRules.PlanStart(false, true, Main, false);
    var calls = 0;

    var failed = SyncRules.BeginSession(startPlan, false, () => { calls++; return false; });
    Check("b067-failed-backup-no-hook", !failed.InstallHook, failed.ToString());
    Check("b067-failed-backup-not-marked", !failed.BackedUpThisProcess, failed.ToString());
    Check("b067-failed-backup-reported", failed.BackupFailed, failed.ToString());
    Check("b067-failed-backup-retried-next-start",
          SyncRules.PlanStart(false, true, Main, failed.BackedUpThisProcess).RunBackup, failed.ToString());

    StartOutcome? threw = null;
    try { threw = SyncRules.BeginSession(startPlan, false, () => { calls++; throw new IOException("disk gone"); }); }
    catch (IOException) { }
    Check("b067-throwing-backup-no-hook", threw is { InstallHook: false, BackedUpThisProcess: false, BackupFailed: true },
          threw?.ToString() ?? "exception escaped");

    var ok = SyncRules.BeginSession(startPlan, false, () => { calls++; return true; });
    Check("b067-good-backup-hooks", ok.InstallHook && ok.BackedUpThisProcess && !ok.BackupFailed, ok.ToString());

    var before = calls;
    var again = SyncRules.BeginSession(SyncRules.PlanStart(false, true, Main, true), true, () => { calls++; return false; });
    Check("b067-already-backed-up-hooks", again.InstallHook && again.BackedUpThisProcess && !again.BackupFailed && calls == before, again.ToString());

    var loggedIn = SyncRules.BeginSession(SyncRules.PlanStart(true, true, Main, false), false, () => { calls++; return true; });
    Check("b067-logged-in-nothing", !loggedIn.InstallHook && !loggedIn.BackedUpThisProcess && calls == before, loggedIn.ToString());
    var inconsistent = SyncRules.BeginSession(new StartPlan(InstallHook: true, RunBackup: false, WarnRestartNeeded: false), false, () => true);
    Check("b067-missing-backup-never-hooks", !inconsistent.InstallHook && !inconsistent.BackedUpThisProcess, inconsistent.ToString());
}

// ---- Backups -----------------------------------------------------------------------------------------------------
var scratch = Path.Combine(Path.GetTempPath(), "kh-charsync-tests-" + Guid.NewGuid().ToString("N")[..8]);
var log = new ListLog();
try
{
    // A fake game user folder with two characters (4 DAT files) and a log file that is never copied.
    var xiv = Path.Combine(scratch, "xiv");
    foreach (var chr in new[] { Alt, MainFolder })
    {
        Directory.CreateDirectory(Path.Combine(xiv, chr));
        File.WriteAllText(Path.Combine(xiv, chr, "HOTBAR.DAT"), chr);
        File.WriteAllText(Path.Combine(xiv, chr, "MACRO.DAT"), chr);
        File.WriteAllText(Path.Combine(xiv, chr, "chat.log"), "x");
    }

    string Root(string name) => Path.Combine(scratch, name);
    string[] Names(string root) => Directory.GetDirectories(root).Select(Path.GetFileName).OrderBy(n => n).ToArray()!;
    void Seed(string root, int count)
    {
        for (var i = 1; i <= count; i++)
        {
            var d = Directory.CreateDirectory(Path.Combine(root, (1_700_000_000 + i).ToString(), MainFolder));
            File.WriteAllText(Path.Combine(d.FullName, "HOTBAR.DAT"), "old");
        }
    }

    // Normal run: copies every DAT and nothing else, prunes to keep.
    var r1 = Root("normal");
    Seed(r1, 8);
    var made = BackupRotation.Run(xiv, r1, 1_800_000_000, 7, log);
    Check("run-made", made == Path.Combine(r1, "1800000000"), made ?? "null");
    Check("run-copied-dats", made is not null && Directory.GetFiles(made, "*", SearchOption.AllDirectories).Length == 4,
          made is null ? "" : string.Join(",", Directory.GetFiles(made, "*", SearchOption.AllDirectories)));
    Check("run-keeps-7", Names(r1).Length == 7 && Names(r1)[^1] == "1800000000" && !Names(r1).Contains("1700000002"),
          string.Join(",", Names(r1)));

    // Missing game folder: no backup, nothing deleted.
    var r2 = Root("missing");
    Seed(r2, 9);
    Check("missing-null", BackupRotation.Run(Path.Combine(scratch, "nope"), r2, 1_800_000_000, 2, log) is null, "made a backup");
    Check("missing-keeps-all", Names(r2).Length == 9, string.Join(",", Names(r2)));
    Check("empty-path-null", BackupRotation.Run("", r2, 1_800_000_000, 2, log) is null && Names(r2).Length == 9, "touched backups");

    // A game folder with no character data: no empty backup, nothing deleted.
    var r3 = Root("nodata");
    Seed(r3, 9);
    var emptyXiv = Directory.CreateDirectory(Path.Combine(scratch, "emptyxiv", Alt)).Parent!.FullName;
    Check("nodata-null", BackupRotation.Run(emptyXiv, r3, 1_800_000_000, 2, log) is null, "made a backup");
    Check("nodata-keeps-all", Names(r3).Length == 9 && !Names(r3).Any(n => n.StartsWith("18")), string.Join(",", Names(r3)));

    // A copy that fails half way (a DAT file the game holds open exclusively): no partial left, nothing deleted.
    // Only Windows enforces FileShare.None, so elsewhere the copy would simply succeed.
    if (OperatingSystem.IsWindows())
    {
        var r4 = Root("failing");
        Seed(r4, 9);
        using (File.Open(Path.Combine(xiv, MainFolder, "MACRO.DAT"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Check("fail-null", BackupRotation.Run(xiv, r4, 1_800_000_000, 2, log) is null, "reported a backup");
        }

        Check("fail-keeps-all", Names(r4).Length == 9 && !Names(r4).Any(n => n.StartsWith("18")), string.Join(",", Names(r4)));
        Check("fail-logged", log.Errors.Any(e => e.Contains("Could not backup")), string.Join(" | ", log.Errors));
    }

    // The same second twice: the second run is skipped, the first backup untouched.
    var r5 = Root("twice");
    BackupRotation.Run(xiv, r5, 1_800_000_000, 7, log);
    Check("same-stamp-skipped", BackupRotation.Run(xiv, r5, 1_800_000_000, 7, log) is null && Names(r5).Length == 1, string.Join(",", Names(r5)));

    // Pruning: exact counts for any keep, leftovers removed, foreign folders untouched.
    foreach (var (keep, expected) in new[] { (7, 7), (2, 2), (1, 1), (0, 1), (-5, 1) })
    {
        var r = Root("prune" + keep);
        Seed(r, 10);
        Directory.CreateDirectory(Path.Combine(r, "1600000000", MainFolder));                 // empty, from an old failed run
        Directory.CreateDirectory(Path.Combine(r, "1900000000" + BackupRotation.PartialSuffix)); // interrupted run
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(r, "keep")).FullName, "mine.txt"), "x");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(r, "notes" + BackupRotation.PartialSuffix)).FullName, "mine.txt"), "x");
        BackupRotation.Prune(new DirectoryInfo(r), keep, log);
        var left = Names(r);
        var numeric = left.Where(n => long.TryParse(n, out _)).ToArray();
        Check($"prune-{keep}-count", numeric.Length == expected, string.Join(",", left));
        Check($"prune-{keep}-newest", numeric.Length > 0 && numeric[^1] == "1700000010", string.Join(",", left));
        Check($"prune-{keep}-leftovers-gone", !left.Contains("1600000000") && !left.Contains("1900000000.partial"), string.Join(",", left));
        Check($"prune-{keep}-foreign-kept", left.Contains("keep") && left.Contains("notes.partial"), string.Join(",", left));
    }
}
finally
{
    try { Directory.Delete(scratch, true); } catch (IOException) { }
}

// ---- Settings import: KosHome's app, and the Dalamud.CharacterSync plugin (both namespaces it ever saved under) ------
{
    const string sync = """
        {
          "$type": "Dalamud.RichPresence.Config.CharacterSyncConfig, Dalamud.CharacterSync",
          "Version": 0,
          "IsEnabled": true,
          "SyncHotbars": false,
          "SyncMacro": true,
          "Cid": 1311768467463790320,
          "SetName": "Wol Adventurer on Ultros",
          "BackupCount": 5
        }
        """;
    foreach (var (label, json) in new[]
             {
                 ("plugin, before upstream 233ff4d", sync),
                 ("plugin, since 233ff4d", sync.Replace("Dalamud.RichPresence.Config.", "Dalamud.CharacterSync.Config.")),
                 ("KosHome app", sync.Replace("Dalamud.RichPresence.Config.", "KosHome.Apps.CharacterSync.Config.").Replace(", Dalamud.CharacterSync\"", ", KosHome\"")),
             })
    {
        var c = SettingsJson.Deserialize<CharacterSync14.Config.CharacterSyncConfig>(json)!;
        Check($"import {label}: main character", c.Cid == 1311768467463790320UL && c.SetName == "Wol Adventurer on Ultros", $"{c.Cid:X16} {c.SetName}");
        Check($"import {label}: switches and backup count", !c.SyncHotbars && c.SyncMacro && c.BackupCount == 5, $"{c.SyncHotbars} {c.SyncMacro} {c.BackupCount}");
        Check($"import {label}: HUD layout on when absent", c.SyncHudLayout, ""); // the old plugin always synced ADDON.DAT
    }

    Check("import control: the KosHome name is in the text",
          sync.Replace("Dalamud.RichPresence.Config.", "KosHome.Apps.CharacterSync.Config.").Replace(", Dalamud.CharacterSync\"", ", KosHome\"").Contains("\"KosHome.Apps.CharacterSync.Config.CharacterSyncConfig, KosHome\""), "");
    var saved = SettingsJson.Serialize(SettingsJson.Deserialize<CharacterSync14.Config.CharacterSyncConfig>(sync)!);
    Check("re-saved settings carry no old name", !saved.Contains("KosHome") && !saved.Contains("RichPresence") && !saved.Contains(", Dalamud.CharacterSync\"") &&
                                                saved.Contains("\"CharacterSync14.Config.CharacterSyncConfig, "), saved);
    Check("re-saved settings read back", SettingsJson.Deserialize<CharacterSync14.Config.CharacterSyncConfig>(saved)!.BackupCount == 5, "");

    foreach (var type in new[]
             {
                 "Dalamud.Plugin.DalamudPluginInterface, Dalamud.CharacterSync",          // old assembly, outside its namespaces
                 "Dalamud.RichPresence.Config.CharacterSyncConfig, Dalamud.RichPresence", // old namespace, other assembly
                 "KosHome.KosHomePlugin, KosHome",                                       // KosHome's own type
                 "System.IO.FileInfo, System.Private.CoreLib",                           // CoreLib outside the allowed namespaces
             })
    {
        var json = sync.Replace("\"Dalamud.RichPresence.Config.CharacterSyncConfig, Dalamud.CharacterSync\"", Newtonsoft.Json.JsonConvert.ToString(type));
        var refused = false;
        try { SettingsJson.Deserialize<CharacterSync14.Config.CharacterSyncConfig>(json); }
        catch (Newtonsoft.Json.JsonSerializationException) { refused = true; }
        Check("refused: " + type, refused, "");
    }

    var root = Path.Combine("C:", "cfg");
    var own = Path.Combine(root, "CharacterSync14", "CharacterSync14.json");
    Check("looked for: own, KosHome app's, the plugin's", SettingsJson.Candidates(own, root).SequenceEqual(
          [own, Path.Combine(root, "KosHome", "Dalamud.CharacterSync.json"), Path.Combine(root, "Dalamud.CharacterSync.json")]), "");
}

// ---- This machine's real settings files, read in place (values never printed); skipped where they do not exist ------
foreach (var rel in new[] { Path.Combine("KosHome", "Dalamud.CharacterSync.json"), "Dalamud.CharacterSync.json" })
{
    var appData = Environment.GetEnvironmentVariable("APPDATA");
    var path = appData is null ? null : Path.Combine(appData, "XIVLauncher", "pluginConfigs", rel);
    if (path is null || !File.Exists(path))
        continue;
    var text = File.ReadAllText(path);
    var raw = Newtonsoft.Json.Linq.JObject.Parse(text);
    var c = SettingsJson.Deserialize<CharacterSync14.Config.CharacterSyncConfig>(text)!;
    Check($"local {rel}: main character kept", c.Cid == ((ulong?)raw["Cid"] ?? 0UL), "");
    Check($"local {rel}: hotbar switch kept", c.SyncHotbars == ((bool?)raw["SyncHotbars"] ?? true), "");
}

// ---- Another copy loaded: no redirect beside the official plugin or KosHome's app ---------------------------------
Check("other copy: none", SyncRules.OtherCopy(false, false) is null, "");

// ---- Status while the hook is in: says when nothing can be redirected -------------------------------------------
Check("status: on + main set = active", SyncRules.ActiveStatus(true, Main) == SyncRules.Active, "");
Check("status: no main character", SyncRules.ActiveStatus(true, 0) == SyncRules.ActiveNoMain, "");
Check("status: syncing off", SyncRules.ActiveStatus(false, Main) == SyncRules.ActiveSyncOff, "");
Check("status: off and no main names the switch", SyncRules.ActiveStatus(false, 0) == SyncRules.ActiveSyncOff, "");
Check("status: lines differ", SyncRules.Active != SyncRules.ActiveNoMain && SyncRules.Active != SyncRules.ActiveSyncOff, "");
Check("other copy: official plugin", SyncRules.OtherCopy(true, false) == SyncRules.BlockedByOfficial, "");
Check("other copy: KosHome app", SyncRules.OtherCopy(false, true) == SyncRules.BlockedByKosHome, "");
Check("other copy: both name the official first", SyncRules.OtherCopy(true, true) == SyncRules.BlockedByOfficial, "");
Check("other copy: names", SyncRules.OfficialPlugin == "Dalamud.CharacterSync" && SyncRules.KosHomeAppType == "KosHome.Apps.CharacterSync.CharacterSyncPlugin", "");

Console.WriteLine(failures == 0 ? $"CharacterSync14: {checks}/{checks} checks passed." : $"CharacterSync14: {failures} of {checks} checks FAILED.");
return failures == 0 ? 0 : 1;

internal sealed class ListLog : IBackupLog
{
    public List<string> Errors { get; } = [];

    public void Info(string message) { }

    public void Warn(string message) { }

    public void Error(Exception? ex, string message) => this.Errors.Add(message);
}
