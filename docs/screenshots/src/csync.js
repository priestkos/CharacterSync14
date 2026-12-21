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

  const check = (on, label, id) => `<div class="ck${on ? " on" : ""}"${id ? ` id="${id}"` : ""}><span class="box"></span><span>${esc(label)}</span></div>`;
  const btn = (label, id, cls) => `<span class="bt${cls ? " " + cls : ""}"${id ? ` id="${id}"` : ""}>${esc(label)}</span>`;

  // s: { status, enabled, main (null = Cid 0), current, keep, older: ["koshome","official"], off: Set of file ids, hot: {id: "hover"|"active"} }
  function body(s) {
    const hot = s.hot || {};
    const off = s.off || new Set();
    let h = INTRO.map((l) => `<div class="t">${esc(l)}</div>`).join("");
    h += `<div class="sp"></div><div class="t" id="status">${esc(s.status)}</div><div class="sep"></div>`;
    h += check(s.enabled !== false, "Enable syncing", "enable");
    if (!s.main) {
      h += `<div class="row">${btn("Set save data to current character", "set", hot.set)}</div>`;
      h += `<div class="t">No main character is chosen yet.</div>`;
      h += `<div class="t">Press the button above while logged in on the character whose save data everyone should use.</div>`;
    } else {
      h += `<div class="row">${btn("Set save data to current character", "set", hot.set)}${btn("Clear main character", "clear", hot.clear)}</div>`;
      h += `<div class="t">Currently set to ${esc(s.main.name)} (FFXIV_CHR${s.main.cid})</div>`;
    }
    h += `<div style="height:5px"></div>`; // ImGui.Dummy(5, 5)
    h += `<div class="t">The logged in character is ${esc(s.current.name)} (FFXIV_CHR${s.current.cid})</div>`;
    h += `<div style="height:20px"></div>`; // ImGui.Dummy(20, 20)
    h += `<div class="row" id="backuprow">Backups to keep:<span class="ii"><span class="f">${s.keep}</span><span class="s${hot.minus ? " active" : ""}">-</span><span class="s${hot.plus ? " active" : ""}" id="plus">+</span></span></div>`;
    h += `<div class="row" id="folders">${btn("Open Backups Folder", "openbk", hot.openbk)}${(s.older || []).map((k) => btn(OLDER[k], "old-" + k, hot["old-" + k])).join("")}</div>`;
    h += FILES.map(([id, label]) => check(!off.has(id), label, "f-" + id)).join("");
    h += `<div class="sep"></div><div class="row">${btn("Close", "close")}</div>`;
    return h;
  }

  // Window title from ConfigWindow's constructor: "Character Sync###CharacterSync14" (ImGui hides "###...").
  function win(opts, s) {
    return `<div class="iw" id="win" style="left:${opts.left}px;top:${opts.top}px;width:${opts.width}px">` +
      `<div class="iw-title"><span class="collapse">&#x25BC;</span><span class="name">Character Sync</span><span class="close">&#x2715;</span></div>` +
      `<div class="iw-body">${body(s)}</div><div class="iw-grip"></div></div>`;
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
