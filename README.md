# Interactive8 — Final Fantasy VIII Interactive App

**Let your Twitch chat play Final Fantasy VIII with you.** Interactive8 is a Windows desktop app that
reads and writes live memory in a running *Final Fantasy VIII* (Steam 2013 English build, `FF8_EN.exe`),
turns Twitch chat messages into game commands, and serves an OBS browser-source overlay showing the
party, gil, the current location and the newest chat actions.

Think of it as the FF8 counterpart to **InteractiveSeven** ("i7"): a streamer runs the game, a viewer
types `!givegil 500` in chat, and the gil actually lands in the save.

---

## NGRAT Quickstart Guide

*Not gonna read all that? Fair enough. Here's the whole thing, start to stream, in seven steps.*

1. **Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** (the SDK, not just the
   runtime) on Windows.
2. **Build it.** Open a terminal in this folder and run `dotnet.exe build`.
3. **Run it.** Either `dotnet.exe run`, or double-click `build.bat` and then `dist\Interactive8.exe`
   for a standalone copy that needs no .NET install at all.
4. **Start Final Fantasy VIII** (Steam 2013, English) and load a save. The status bar should flip to
   `FF8: attached` within a second.
5. **Open the Twitch tab**, type your channel name (no `#`), and click **Save settings**. Fill in a bot
   username and an OAuth token *only* if you want the bot to reply in chat — leave them empty and it
   just listens.
6. **Click Connect** on the Dashboard. `Twitch: connected` turns green.
7. **Type `!givegil 1000` in your own chat** and watch the gil move. Add `http://localhost:8008/` as an
   OBS Browser Source (about 420 × 520) to see the party, HP and gil live on stream.

That's it. `!help` in chat lists every command. If anything looks wrong, hit **Probe game** on the
Dashboard — it prints the raw memory values so you can see exactly what the app is reading.

---

## Where this came from

This project was inspired by [Interactive Seven (i7)](https://github.com/DevChatter/InteractiveSeven) —
a Twitch chat integration for *Final Fantasy VII* where viewers change the running game and a live
overlay shows the result. i7 is a Windows .NET desktop app with a Settings tab, a live status overlay
and custom overlay menus, and it pulls game state through [Elena](https://github.com/Shojy/Elena), a
separate memory-reading library, so it works alongside most FF7 mods.

**Interactive Seven was created by [Brendan Enrick](https://github.com/benrick)
([@DevChatter](https://www.twitch.tv/devchatter))**, who started the FF7 chat-interaction application,
and **[Joshua Moon](https://github.com/Shojy)**, who started Tseng, the FF7 status overlay. Joshua Moon
also wrote [Elena](https://github.com/Shojy/Elena), the memory-reading library i7 uses. All credit for
the original concept, the command and overlay design, and the "chat plays the game" experience belongs to
them.

Interactive8 takes that idea and rebuilds it for the **Steam (2013) English release of FF8**. It is a
fan-made homage that **shares no code with Interactive Seven** — different game, different memory map,
different command set.

Here is how the pieces line up:

| i7 concept | Interactive8 equivalent |
| --- | --- |
| Chat commands | `!givegil`, `!takegil`, `!heal`, `!damage`, `!encounters`, `!color`, `!help` |
| Live status overlay | Browser-source overlay served from `http://localhost:8008/` |
| Settings tab | Four-tab desktop window: Dashboard, Twitch, Commands, Overlay |
| Desktop executable | `Interactive8.exe`, a single self-contained file |

The design was scoped in stages with the streamer: **basic commands first** (gil, heal/damage, encounter
rate), then **world-map encounter support**, then **overlays**, then the **desktop interface and packaged
executable**. The pieces that would complete parity with i7 are listed in [Roadmap](#roadmap).

---

## Table of contents

- [NGRAD Quickstart Guide](#ngrad-quickstart-guide)
- [What it can do](#what-it-can-do)
- [Requirements](#requirements)
- [Quick start](#quick-start)
- [Using the app](#using-the-app)
- [Chat command reference](#chat-command-reference)
- [Setting up the OBS overlay](#setting-up-the-obs-overlay)
- [Settings file](#settings-file)
- [How it works](#how-it-works)
- [Memory map & verification](#memory-map--verification)
- [Verified in a live game](#verified-in-a-live-game)
- [Known quirks and limitations](#known-quirks-and-limitations)
- [Roadmap](#roadmap)
- [Troubleshooting](#troubleshooting)
- [Repository layout](#repository-layout)
- [Building and running](#building-and-running)
- [Credits](#credits)

---

## What it can do

### Live game interaction

| Capability | Detail |
| --- | --- |
| **Read gil, party, HP, levels** | Live party roster with HP/max HP and level, gil, in-game clock and area name — updated continuously |
| **Give / take gil** | `!givegil`, `!takegil` with a per-command cap (default 50,000) and a hard ceiling of 99,999,999 |
| **Heal or damage the party** | By percentage of max HP, targeting a character by name, a party slot 1–3, or everyone. Damage never kills (stops at 1 HP); healing never revives a KO'd character |
| **Change the encounter rate** | Double, halve, disable or restore random encounters — on field screens *and* on the world map |
| **Works in battle and on the field** | HP edits use the battle-slot structure in battle and the savemap party structure on field screens |
| **Timed effects that undo themselves** | Encounter changes run for a configurable duration, then the original value is written back automatically (and chat is told) |

### Twitch integration

| Capability | Detail |
| --- | --- |
| **Built-in Twitch IRC client** | TLS connection to `irc.chat.twitch.tv:6697` with IRC tags and automatic reconnect — no external dependencies, no NuGet packages |
| **Read-only mode** | No OAuth token? It joins as an anonymous `justinfan…` viewer. Commands still work, nothing is sent to chat |
| **Optional chat replies** | Supply an OAuth token and it answers each command in chat |
| **Permission levels** | `Everyone` → `Subscriber` → `Vip` → `Moderator` → `Broadcaster`, derived from Twitch badges. Configurable per command; `!color` defaults to moderators |
| **Per-viewer and global cooldowns** | Default 30 s per viewer and 3 s globally; the broadcaster is exempt |
| **Per-command on/off switches** | Turn any single command off without disconnecting |

### OBS overlay

A tiny local web server (`HttpListener`, no dependencies) serves three browser sources:

| Source | URL | What it shows |
| --- | --- | --- |
| Main overlay | `http://localhost:8008/` | Three party cards with portraits, name, `LV`, HP bar, gil, the active encounter effect with a countdown, area name and the in-game clock |
| Chat box | `http://localhost:8008/chat` | A fixed-size box of recent chat messages that fills whatever size you give the browser source. Append `?font=24` for a larger font |
| Blank window | `http://localhost:8008/blank` | An empty panel in the chosen window color, for building your own backdrop |

- **Vertical layout** (~420 × 520) or **horizontal bar** layout (~1100 × 170).
- **Window themes** taken from the menus of the numbered Final Fantasy games — FF I‑III, IV, V‑VI,
  VII, VIII, IX (gray and classic blue), X, X‑2, XI, XII, XIII, XIV (dark and classic blue), XV, XVI —
  plus any custom `#rrggbb` hex color with an opacity slider.
- **Chat can change the color** mid-stream with `!color`.
- Portraits are extracted from **your own** copy of the game at runtime and served from `/img/face-N.png`.
  Nothing from the game ships with the app.
- All sources poll `/state` once per second and are cache-disabled, so values update live.

---

## Requirements

- **Windows** (the app is `net8.0-windows` WPF and P/Invokes `kernel32.dll`)
- **.NET 8 SDK** to build; **.NET 8 Desktop Runtime** to run — or use the single-file build (below), which
  needs neither on the machine that runs it
- **Final Fantasy VIII**, Steam (2013) English release — process name `FF8_EN`, a 32-bit (x86) executable
- Permission to open the game process: run the app as the **same Windows user** as the game. Neither
  `FF8_EN.exe` nor its launcher requests administrator rights, so normal privileges are enough *unless*
  you started the game elevated
- **A Twitch account and channel** to join
- **OBS Studio** (or any tool that can render a local URL), for the overlay

> `FF8_Launcher.exe` is a separate 32-bit program that starts the game; Interactive8 only ever attaches
> to `FF8_EN`, so the two never conflict. `Chocobo_EN.exe` (the Chocobo World mini-game) is also a
> separate process and is likewise left alone.

---

## Quick start

```powershell
# 1. Restore and build
dotnet.exe restore
dotnet.exe build --no-restore

# 2. Run
dotnet.exe run --no-build
```

Want a single `Interactive8.exe` that runs without a .NET install? Run `build.bat` — it writes
`dist\Interactive8.exe`. See [Building and running](#building-and-running).

Then:

1. **Start Final Fantasy VIII** and load a save. The status dot on the Dashboard turns green
   (`FF8: attached`) within a second or two.
2. Open the **Twitch** tab, enter your channel name (without `#`), optionally a bot username and an
   OAuth token, then press **Save settings**.
3. Press **Connect** on the Dashboard. `Twitch: connected` turns green.
4. Type `!givegil 1000` in your own chat and watch the gil change.
5. Open the **Overlay** tab, copy a browser-source URL, and add it in OBS.

`!help` in chat prints the command list.

---

## Using the app

The window has four tabs and a status strip. The strip always shows whether the game and Twitch are
connected; it refreshes twice a second.

### Dashboard

- **Connect / Disconnect** — starts and stops the Twitch client and the overlay server together.
  Connecting saves your settings first. The overlay port and on/off state apply on the next Connect.
- **Probe game** — dumps every memory value the app can read (module base, gil, party order, per-character
  field HP / EXP / approximate level, play time, place id and the other area candidates, the current field
  name, encounter flags and rate pointer, the world-map meter and danger counters, and all three battle
  slots) into the log, alongside the values you should expect. This is the tool for
  [verifying the memory map](#memory-map--verification).
- **Clear log** — empties the scrolling log.
- Live readouts of current gil and the active encounter effect with a countdown.

### Twitch

| Field | Notes |
| --- | --- |
| **Channel** | Your channel, without `#` |
| **Bot username** | Optional; defaults to the channel name |
| **OAuth token** | Optional. An `oauth:…` token from [twitchtokengenerator.com](https://twitchtokengenerator.com). Leave it empty for read-only mode. **It is stored in plain text in your settings file — keep that file private.** |
| **Reply to commands in chat** | Uncheck to run commands silently |

### Commands

A row per command — a checkbox to enable it and a dropdown for who may use it. Below that, the limits:

| Setting | Default | Meaning |
| --- | --- | --- |
| Cooldown per viewer | 30 s | Minimum gap between one viewer's commands |
| Global cooldown | 3 s | Minimum gap between *any* two commands |
| Max gil per command | 50,000 | Ceiling on a single `!givegil` / `!takegil` |
| Default gil amount | 1,000 | Used when the number is omitted |
| Default damage (%) | 25 | Used when `!damage` omits a percentage |
| Encounter effect duration | 60 s | How long an `!encounters` change lasts |

Changes apply as soon as you press **Save settings** — the running bot reads the same settings object.

### Overlay

Enable the server, choose the port (default 8008), the layout, and the window color; then copy the
browser-source URLs. Each source can be switched off individually; a URL that is turned off returns
`404` with a plain-text explanation.

See [Setting up the OBS overlay](#setting-up-the-obs-overlay) for the OBS side.

---

## Chat command reference

Anything that starts with `!` and is not one of these commands is ignored (so other bots' commands keep
working) and is added to the chat overlay.

| Command | Example | Effect |
| --- | --- | --- |
| `!givegil [n]` | `!givegil 500` | Adds gil to the party. Default amount 1,000; capped by *Max gil per command*; hard ceiling 99,999,999 |
| `!takegil [n]` | `!takegil 5000` | Removes gil. Never goes below zero |
| `!heal [target] [%]` | `!heal all`, `!heal squall`, `!heal 2`, `!heal rinoa 60%` | Restores HP. Default 100% (a full heal) |
| `!damage [target] [%]` | `!damage all`, `!damage 1 50`, `!damage zell 25%` | Removes HP. Default 25%. Never kills — HP stops at 1 |
| `!encounters more\|less\|none\|normal` | `!encounters none` | Doubles, halves, disables or restores the random-encounter rate, for the configured duration |
| `!color [preset]` | `!color 7`, `!color x`, `!color 9-blue`, `!color #ff8800` | Changes the overlay window color. With no argument it reports the current color |
| `!help`, `!commands` | `!help` | Prints the command list |

**Targets** — a character name (`Squall`, `Zell`, `Irvine`, `Quistis`, `Rinoa`, `Selphie`, `Seifer`,
`Edea`; a unique 3-letter prefix like `!heal qui` also works), a party slot `1`–`3`, or
`all` / `party` / `everyone` / `team`. Omitting a target means everyone.

**Percentages vs. slots** — in `!heal` / `!damage`, a bare number greater than 3 is treated as a
percentage (`!damage 50` = 50% damage), while `1`–`3` without a `%` is a party slot. Add a `%` sign to
be explicit.

**`!encounters` aliases** — `more` / `up` / `raise` / `high`, `less` / `down` / `lower` / `half`,
`none` / `off`, `normal` / `reset`.

**What the bot answers** — every successful command produces a confirmation that goes to the Dashboard
log, into the overlay's event feed, and (when a token is set and replies are enabled) into chat. Real
examples from a live stream:

```
BubbaNak: !takegil 1000   -> Gil 99,999,999 -> 99,998,999
BubbaNak: !heal           -> Healed Zell, Squall, Quistis (100% of max HP)
BubbaNak: !damage         -> Damaged Zell, Squall, Quistis (25% of max HP)
BubbaNak: !encounters less   -> Encounters halved for 60s.
BubbaNak: !encounters normal -> Encounter rate back to normal.
```

Failures explain themselves: *"The party has no gil to take."*, *"Max HP not known yet — enter a battle
once so it can be learned."*, *"easy there! Try again in 12s."*, *"sorry, !color is only for Moderator
and above."*

**Automatic expiry** — when an encounter effect runs out on its own, the app logs it and posts
*"The increased-encounter effect has worn off. Encounters are back to normal!"* to chat. Disconnecting
also resets encounters, so no effect is ever left running with nobody in control.

---

## Setting up the OBS overlay

1. In Interactive8, open the **Overlay** tab and note the port (default `8008`).
2. Press **Connect** on the Dashboard — the overlay server only runs while connected.
3. In OBS, add a **Browser** source:
   - **Main overlay** → `http://localhost:8008/` with size **420 × 520** (vertical) or **1100 × 170** (horizontal).
   - **Chat box** → `http://localhost:8008/chat`, sized however you like — it always fills the source.
     Add `?font=24` to set the font size in pixels.
   - **Blank window** → `http://localhost:8008/blank`, for a colored backing panel.
4. Leave *Refresh browser when scene becomes active* off; the pages poll once a second themselves.
5. Type `!color 10` in chat to swap the theme live.

> Because the server binds `localhost` only and has no authentication, keep it on your own machine and
> leave the port out of any port-forwarding setup.

---

## Settings file

Settings live in one JSON file, stored per Windows user so the app also runs from a read-only folder:

```
%AppData%\Interactive8\settings.json
```

i.e. `C:\Users\<you>\AppData\Roaming\Interactive8\settings.json`.

Character portraits extracted from your game files go to `%AppData%\Interactive8\icons`
(`face-0.png` … `face-7.png`). A corrupt or unreadable settings file is logged and replaced with
defaults rather than crashing the app.

The file contains your Twitch OAuth token **in plain text**. Treat it like a password.

---

## How it works

```
MainWindow (WPF, 500 ms timer)
   └── BotService ── owns everything in the background
         ├── Ff8Game ──────── ProcessMemory (ReadProcessMemory / WriteProcessMemory)
         │     └── Ff8Addresses   (the memory map)
         │     └── GameAssets     (portraits + area names, read from your own game files)
         ├── TwitchChatClient ── CommandRouter ── Ff8Game
         └── OverlayServer ──── HttpListener → /, /chat, /blank, /state, /img/*
```

- **The game monitor is always on.** As soon as the window loads, a background loop looks for `FF8_EN`
  every second, attaches when it appears, and on first attach extracts the portraits and area names from
  your game folder. `FF8: not running` in the status strip means exactly that.
- **Connect** starts two tasks in parallel: the Twitch client and (if enabled) the overlay server.
  **Disconnect** cancels both, resets any encounter effect, and waits for them.
- **Every game-facing call takes one lock.** `Ff8Game` is thread-safe: the Twitch receive loop, the
  250 ms monitor tick, the UI timer and the overlay HTTP handlers all funnel through the same lock, so
  two viewers' commands can't interleave a read-modify-write.
- **Attach is defensive.** It finds the `FF8_EN.exe` module by name and confirms an `MZ` header before
  trusting the base address (the game's module can briefly report as a system DLL while starting), and
  drops the handle on any failed access so the next tick re-validates.
- **Original values are remembered.** An encounter change stores the byte (or the world-map value) it
  overwrote, and only writes back if the field hasn't changed underneath it. Closing the window restores
  encounters too.
- **Nothing is shipped from the game.** The character portraits and the area-name table are read out of
  `Data\lang-xx\menu.fs` next to your `FF8_EN.exe` at runtime — including a small LZS decompressor for
  the archive format — and written to `%AppData%`. The app never opens the game's `.fs` archives itself.

### Source map

| File | Responsibility |
| --- | --- |
| `App.xaml` / `.cs` | Application entry point |
| `MainWindow.xaml` / `.cs` | The four tabs, status strip, 500 ms refresh, settings validation |
| `Settings.cs` | The settings object, its defaults, JSON load/save, per-command enable + permission lookups |
| `AppLog.cs` | Process-wide log sink the Dashboard subscribes to |
| `BotService.cs` | Background ownership: monitor loop, chat + overlay tasks, graceful shutdown |
| `Chat/TwitchChatClient.cs` | Twitch IRC over TLS: connect, tags, PING/PONG, reconnect, badge → permission mapping |
| `Chat/CommandRouter.cs` | Command parsing, permission checks, cooldowns, dispatch, reply text |
| `Chat/ChatUser.cs` | `PermissionLevel` enum and the `ChatUser` record |
| `Game/Ff8Game.cs` | All read/write actions (gil, HP, encounters), party snapshot, `Probe()`, timed-effect expiry |
| `Game/ProcessMemory.cs` | `OpenProcess` / `ReadProcessMemory` / `WriteProcessMemory` wrapper |
| `Game/Ff8Addresses.cs` | The memory map, with sources and UNVERIFIED markers |
| `Game/GameAssets.cs` | Extract `face1.TEX` portraits and `areames.dc1` area names, including the LZS decompressor |
| `Overlay/OverlayServer.cs` | The HTTP server and the embedded HTML/CSS/JS overlay pages |
| `Overlay/ColorPresets.cs` | The Final Fantasy window themes and the `!color` parser |
| `Overlay/EventFeed.cs`, `Overlay/ChatLog.cs` | Thread-safe rings of recent actions and chat lines |

---

## Memory map & verification

The memory map targets the **Steam (2013) English release** — process name `FF8_EN`, a 32-bit
executable. The game loads at the same base address every run (`0x400000`), so the offsets are stable.
All addresses are module-relative; the app adds the live module base at attach time.

Sources:

- [`ff8-speedruns/ff8-memory`](https://github.com/ff8-speedruns/ff8-memory) — module-relative offsets
- [hobbitdur's FF8 Modding Wiki](https://hobbitdur.github.io/FF8ModdingWiki/) — struct layouts and runtime notes
- the disassembly of `FF8_EN.exe` itself, which confirmed that every address the app touches falls inside
  the executable's data section and is referenced by real game code

**Other builds, releases, or the original 2000 PC/PSX version are not supported** and may write to the
wrong addresses.

### Where each value comes from

| Value | How it was confirmed |
| --- | --- |
| Gil, character structs, battle slots | Taken from `ff8-memory`; the battle HP / max HP / character-ID offsets are marked confirmed there |
| Battle HP, max HP, character ID | `+0x18`, `+0x1C`, `+0xBB` of a battle slot — matched field HP in a live session |
| Party order | 3 character IDs plus an `0xFF` terminator; **confirmed against the exe**, which writes exactly that shape and indexes it with a slot number |
| "In battle" detection | Module state `3` **and** `4` both route through the battle-result handler, so both count as battle. State `2` is the world map. This was corrected after the first build only checked `3` |
| Area names | `menu.fs` → `areames.dc1`, where entry *n* is area *n*, and the stored place id is the menu's name index − 1 (i.e. `PlaceId + 1`) |
| Play time | A savemap `u32` in in-game seconds |
| Levels | Derived from savemap EXP at 1,000 EXP per level, since the field party structure doesn't store a level |
| Encounters | Enc-Half (`0x04`) and Enc-None (`0x08`) ability flags for *less* / *none*; the current field's encounter-rate byte for *more* on a field; the world-map step accumulator for *more* on the world map |

### Using "Probe game"

Because a wrong address writes garbage into a live save, **Probe game** exists for exactly this: run it
in a save and compare the dump against what the game itself tells you. The probe prints the values you
should expect — for example *B-Garden Hall = 70*, *Front Gate = 65*, *Fire Cavern = 92* for the place
id, and a world-map meter that should climb about 16 per step while walking and reset to 0 once it
passes `0x100`, with the slow danger counter rising each time.

Stand in a named location, probe, and check that the reported place id matches the name the in-game
menu shows. That single check validates the savemap offsets, the area-name table and the whole lookup
chain at once.

---

## Verified in a live game

These were exercised against a real `FF8_EN.exe` with a loaded save, and the results matched:

| Check | Result |
| --- | --- |
| Attach & module base | Found; base `0x400000` as expected |
| Party order | `01-00-03-FF` read as Zell, Squall, Quistis — matches the actual party |
| Battle slots | Slot 0 Zell 627/5427, slot 1 Squall 5304/5304, slot 2 Quistis 5509/5701; HP values match field HP, so both the battle and field paths are correct |
| Battle detection | Module state `3` then `4` during a fight, `2` on the world map — confirms treating 3 and 4 as battle |
| World-map meter | Climbed 32 → 64 → 96 → … → 240 in steps of 16, reset to 0, and the danger value went 4 → 6 → 12, matching the mechanism seen in the exe |
| Play time | 103,893 s = 28:51:33 |
| Area names | Place id 85 → "Balamb- Town Square"; place id 1 → "Balamb- Alcauld Plains" |
| Clock | Menu 1:11, probe `01:11:12` |
| Levels | Squall Lv 20 from 19,330 EXP; Zell Lv 10; Quistis Lv 8 — all matching the menu |
| Portraits | All eight extracted |
| `!takegil 1000` | Gil 99,999,999 → 99,998,999 |
| `!heal` | Restored all three to full |
| `!damage` | Took exactly 25%: Zell 5427 → 4071, Squall 5304 → 3978, Quistis 5701 → 4276 |
| `!encounters less` / `normal` | Flag read `0x04`, then back to `0x00` |
| `!encounters none` | Flag `0x08`; while walking, the world-map meter stayed at 128 and the danger value stayed at 4 — encounters genuinely stopped |
| Effect expiry | Both effects wore off after 60 s, with fade-out announcements in the log |
| Chat | Connected to the channel read-only, and later with a token for replies |
| Overlay | Rendered as an OBS browser source and updated live on every command |

### Still untested

- **`!encounters more`** — on both field and world map. On the world map it doubles whatever the step
  accumulator gains each tick (so roughly 32 per step instead of 16), which should roughly double how
  fast encounters come. **This is the experimental one**; nothing has exercised it yet.
- **The field-map path for `!encounters more`**, which doubles the area's own encounter-rate byte rather
  than using the world-map accumulator.
- Which module state number the Steam build uses for special or boss battles — treating `3` and `4` as
  battle covers it either way, but no boss fight has been checked.

---

## Known quirks and limitations

- **Healing never revives.** A character at 0 HP is skipped, so `!heal all` can reply
  *"Fully healed Quistis!"* when Squall was down — the reply lists who was healed but not who was
  skipped. A revive command (or clearer wording) has been proposed but not built.
- **Encounter flags can be reset by the game.** `FF8_EN.exe` writes 0 to the encounter-flag byte in at
  least two places that look like junction and party recalculation, so *less* / *none* can wear off
  early if the player changes junctions or party mid-effect.
- **`!encounters more` is field-only in the original scope**, with the world map added later using a
  different mechanism. See [Still untested](#still-untested).
- **Max HP must be learned.** The field party structure stores no max HP, so a field heal before any
  battle reports *"Max HP not known yet"*. Enter one battle and it works from then on.
- **Field HP is capped at 9999**, matching the game's own field representation.
- **No channel-point rewards and no in-game overlay menu** yet — the two i7 features still missing.
  See [Roadmap](#roadmap).
- **No test framework is configured**; verification has been manual (build + Probe game + live commands).

---

## Roadmap

The remaining steps toward full i7 parity:

- ✅ Basic chat commands (gil, heal, damage, encounters) with permissions and cooldowns
- ✅ World-map encounter support
- ✅ Browser-source overlay
- ✅ Desktop window and packaged single-file executable
- ⬜ **Channel-point rewards** — redeemable rewards mapped to the same actions as the chat commands
- ⬜ **In-game overlay menus** — i7's custom overlay menus
- ⬜ **Optional revive** for `!heal`, or a dedicated command
- ⬜ Test `!encounters more` on field and world map, and confirm the field encounter-rate path
- ⬜ Automated tests for the command router and the memory map

---

## Troubleshooting

| Symptom | Cause and fix |
| --- | --- |
| `FF8: not running` stays grey | FF8 isn't running, is still loading, or runs as another user / elevated. Run Interactive8 as the same user as the game (neither the game nor the launcher needs admin by default) |
| `Re-attaching, please try again in a moment` | A read or write failed — usually the process just started or exited. It retries automatically |
| `FF8 isn't running.` from a chat command | Same as above, but the command arrived while detached |
| Gil changes but the HUD doesn't | The menu only refreshes on certain screens; open and close a menu, or check the value with Probe game |
| `Max HP not known yet` on `!heal` | Enter one battle so max HP can be read from the battle slots |
| `This area has no random encounters.` | The current field genuinely has encounters disabled in its data |
| Encounter *boost* says "experimental" | No valid field encounter-rate pointer — you're on the world map, where a different, less proven mechanism is used |
| An encounter effect ends early | The game cleared the ability flag — usually a junction or party change |
| `couldn't listen on port 8008` | Something else holds the port. Change it on the Overlay tab and press Connect again |
| Overlay page says "Not found" | That source is switched off on the Overlay tab, or you changed the port without reconnecting |
| Chat replies never appear | No OAuth token, or *Reply to commands in chat* is unchecked. Without a token the client is read-only by design |
| Twitch keeps disconnecting | Network or Twitch IRC hiccup — the client reconnects every 5 seconds on its own |
| `!color` says "only for Moderator and above" | That's the default permission for `!color`; change it on the Commands tab |

---

## Repository layout

This is the application's own source. The project is a single SDK-style WPF project at the root, so
everything below is reachable straight from the solution file.

```
interactive8/
├── Interactive8.csproj      net8.0-windows WPF project, nullable + implicit usings enabled
├── App.xaml(.cs)            entry point
├── MainWindow.xaml(.cs)     the whole UI
├── Settings.cs              settings object + JSON persistence
├── AppLog.cs                log sink
├── BotService.cs            background task ownership
├── Chat/                    Twitch IRC client, command router, permission model
├── Game/                    memory access, the FF8 memory map, asset extraction
├── Overlay/                 browser-source server, themes, chat/event rings
└── build.bat                single-file self-contained publish → dist\
```

The full file-by-file responsibility table lives in [How it works](#how-it-works).

---

## Building and running

| Task | Command |
| --- | --- |
| Restore | `dotnet.exe restore` |
| Build / verify | `dotnet.exe build --no-restore` |
| Run | `dotnet.exe run --no-build` |
| Ship a single self-contained `Interactive8.exe` (no .NET install needed on the target machine) | `build.bat` → writes `dist\` |

**Windows only.** The project targets `net8.0-windows` and uses `ReadProcessMemory` /
`WriteProcessMemory` via P/Invoke, so it cannot build or run on Linux. From WSL or Git Bash, call
`dotnet.exe` (the Windows SDK) rather than a Linux `dotnet`.

Worth knowing: WPF projects do **not** pull `System.IO` into the implicit usings, so files that touch
file types need an explicit `using System.IO;`. (`TwitchChatClient.cs`, `Settings.cs` and
`MainWindow.xaml.cs` have it.)

---

## Credits

- **Inspiration** — [Interactive Seven (i7)](https://github.com/DevChatter/InteractiveSeven), the FF7
  Twitch integration that gave this project its shape, by **Brendan Enrick**
  ([@benrick](https://github.com/benrick) / [@DevChatter](https://www.twitch.tv/devchatter)) for the chat
  interaction, and **Joshua Moon** ([@Shojy](https://github.com/Shojy)) for the Tseng status overlay and
  for [Elena](https://github.com/Shojy/Elena), its memory-reading library. Interactive8 is an
  independent FF8 project that shares no code with i7 — it is a homage, not a fork.
- **Memory offsets and technical reference** —
  [ff8-speedruns/ff8-memory](https://github.com/ff8-speedruns/ff8-memory) and those who maintain it,
  [hobbitdur's FF8 Modding Wiki](https://hobbitdur.github.io/FF8ModdingWiki/), and the tools catalogued
  at the [FF8 flat-modding wiki](https://ff7-mods.github.io/ff8-flat-wiki/FF8/Tools.html).
- **Final Fantasy VIII** is a Square Enix title. This project is an unofficial, non-commercial fan tool.
  It modifies only your own running copy of the game, ships no game assets, and is not affiliated with
  or endorsed by Square Enix.

### Thanks

A huge thank-you to everyone in the FF8 community who builds the tools, documents the memory map, writes
the modding wikis and runs this game at insane speeds. Nothing in this app would exist without the work
you already published — the offsets, the archive formats, the decode notes. And thank you to the
speedrunners specifically: watching someone tear through FF8 is what made this feel worth building, and
which gave one ADHD brain a genuinely excellent thing to hyperfocus on. :P
