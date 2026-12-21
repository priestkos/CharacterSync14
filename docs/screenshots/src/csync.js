// Mock of Interface/ConfigWindow.cs Draw, with the strings of CharacterSyncPlugin.cs and SyncRules.cs.
(function () {
  const esc = (s) => String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

  // ConfigWindow.Introduction
  const INTRO = [
    "Character Sync lets all your characters share one character's save data.",
    "Log in on your main character and press the button below: from then on, every login uses that character's save data.",
    "Your save files themselves are never changed.",
    "A game restart is recommended after you change these settings.",
    "Changes are saved as you make them.",
  ];

  // CharacterSyncPlugin.cs status constants, SyncRules.cs other-copy strings
  const STATUS = {
    idle: "Not syncing this session.",
    active: "Syncing is active this session.",
    startedLoggedIn: "Not syncing this session: Character Sync started while a character was logged in. It starts with the next game start.",
    hookFailed: "Not syncing this session: the game's file loading could not be hooked (see /xllog).",
    backupFailed: "Not syncing this session: the character data backup failed (see /xllog). It is tried again at the next start.",
    blockedByOfficial: "Not syncing this session: the Dalamud.CharacterSync plugin is loaded. Disable it in /xlplugins, then restart the game.",
    blockedByKosHome: "Not syncing this session: KosHome is loaded with its own Character Sync app. Update KosHome (the app has moved here), then restart the game.",
  };

  // SyncRules.Files labels, in window order; every switch defaults to true (CharacterSyncConfig)
  const FILES = [
    ["hotbars", "Sync Hotbars"],
    ["macros", "Sync Macros"],
    ["keybinds", "Sync Keybinds"],
    ["logfltr", "Sync Chatlog Settings"],
    ["common", "Sync Character Settings"],
    ["control0", "Sync Keyboard Settings"],
    ["control1", "Sync Gamepad Settings"],
    ["gs", "Sync Card Sets and Verminion Settings"],
    ["addon", "Sync HUD Layout (ADDON.DAT)"],
  ];

  // CharacterSyncPlugin.OlderBackupsFolders labels (drawn only while the folder exists)
  const OLDER = { koshome: "Open KosHome app's backups", official: "Open old plugin's backups" };

  // Sample characters: generic names, made-up content ids (X16 hex).
  const SAMPLE = {
    main: { name: "Wol Adventurer on World", cid: "004000A1B2C3D4E5" },
    alt: { name: "Wol Companion on World", cid: "004000F6E5D4C3B2" },
  };

  // The family look (kos.js / kos.css): MaterialKos switches and buttons, as ConfigWindow.cs draws them.
  const K = window.KOS;
  const check = (on, label, id) => `<div class="mk-row">${K.sw(label, on, { id })}</div>`;
  const btn = (label, kind, icon, id, state) => K.btn(label, kind, icon, { id, state });

  // s: { status, enabled, main (null = Cid 0), current, keep, older: ["koshome","official"], off: Set of file ids,
  //      frosted, hot: {id: "hover"|"active"} }
  function body(s) {
    const hot = s.hot || {};
    const off = s.off || new Set();
    let h = INTRO.map((l) => K.t(l)).join("");
    h += `<div style="height:4px"></div>` + K.t(s.status, "", { id: "status" }) + K.sep; // ImGui.Spacing, status, Separator
    h += check(s.enabled !== false, "Enable syncing", "enable");
    const set = btn("Set save data to current character", "filled", "UserCheck", "set", hot.set);
    if (!s.main) {
      h += K.row(set);
      h += K.t("No main character is chosen yet.");
      h += K.t("Press the button above while logged in on the character whose save data everyone should use.");
    } else {
      h += K.row(set, btn("Clear main character", "text", "UserTimes", "clear", hot.clear));
      h += K.t(`Currently set to ${s.main.name} (FFXIV_CHR${s.main.cid})`);
    }
    h += `<div style="height:5px"></div>`; // ImGui.Dummy(5, 5)
    h += K.t(`The logged in character is ${s.current.name} (FFXIV_CHR${s.current.cid})`);
    h += `<div style="height:20px"></div>`; // ImGui.Dummy(20, 20)
    h += `<div class="mk-row" id="backuprow">Backups to keep:${K.inputInt(s.keep, 150, { minus: hot.minus, plus: hot.plus, plusId: "plus" })}</div>`;
    h += `<div class="mk-row" id="folders">${btn("Open Backups Folder", "tonal", "FolderOpen", "openbk", hot.openbk)}` +
      `${(s.older || []).map((k) => btn(OLDER[k], "tonal", "FolderOpen", "old-" + k, hot["old-" + k])).join("")}</div>`;
    h += FILES.map(([id, label]) => check(!off.has(id), label, "f-" + id)).join("");
    h += `<div style="height:4px"></div>` + K.row(K.sw("Frosted window", !!s.frosted), K.help); // ImGui.Spacing, switch, HelpMarker
    h += K.sep + K.row(btn("Close", "text", "Times", "close"));
    return h;
  }

  // Window title from ConfigWindow's constructor: "Character Sync###CharacterSync14" (ImGui hides "###...").
  function win(opts, s) {
    return K.win("Character Sync", body(s), { ...opts, id: "win" });
  }

  // CharacterSyncPlugin.Notify: Type, Content, MinimizedText; no Title, so the type names it. 1 minute duration.
  function toast(opts) {
    return `<div class="toast ${opts.type}" style="left:${opts.left}px;top:${opts.top}px">` +
      `<div class="head"><span>CharacterSync14</span><span>just now</span></div>` +
      `<div class="main"><span class="ico">!</span><div><div class="title">${opts.type === "err" ? "Error" : "Warning"}</div>` +
      `<div class="content">${esc(opts.text)}</div></div></div>` +
      `<div class="bar"><i style="width:${opts.pct || 96}%"></i></div></div>`;
  }

  const NOTE = {
    restart: { title: "Restart required!", text: "Character Sync was started with a character logged in and stays off until the game is restarted." },
  };

  window.CS = { esc, INTRO, STATUS, FILES, OLDER, SAMPLE, NOTE, body, win, toast };
})();
