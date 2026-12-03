# Otchłań 2.0 – project guide for agents and developers

Read this file first. It says where things live, how the pieces fit, and how to change them without
breaking anything. It is written for any AI model or human; nothing here depends on a particular tool.

| Need | Go to |
|---|---|
| Every file, class and documented member, enemy key → class, CLI flags, player stat names, data fields, tests | [`docs/CODEMAP.md`](docs/CODEMAP.md) (generated from the code – regenerate after changes) |
| Goals, design decisions, stages, balance notes, later to-dos | [`docs/PLAN.md`](docs/PLAN.md) |
| Art style rules (Brotato-like cartoon, outlines, palettes) | [`docs/ART_STYLE.md`](docs/ART_STYLE.md) |
| Steam release notes | [`docs/STEAM.md`](docs/STEAM.md) |
| Player-facing description (EN + PL) | [`README.md`](README.md) |
| Old Python version used as the reference for the port | [`legacy/README.md`](legacy/README.md) |

Finding code fast: open `docs/CODEMAP.md` and search for the Polish or English word (the summaries are
Polish – see the [glossary](#9-glossary-pl--en)), or grep the key from `data/*.json`. Large files are split into
sections marked `// ===== name` / `// ----- name`; CODEMAP lists them with line numbers.

### Where is…? (quick lookup)

| Question | Answer |
|---|---|
| Enemy HP, speed, damage, XP, coins, wave cost | `data/enemies.json` (e.g. `bat` → `speed`); behaviour in the `[EnemyType]` class; depth scaling `Balance.EnemySpeedScale`, `EnemyHpGrowth`… |
| Which enemies appear where | `data/biomes.json` → `pool` (weights); wave budget `Balance.RoomBudget*`; rolling `Floor.RollWave` |
| Boss stats / attacks / phases | `data/bosses.json`; class in `src/Sim/Bosses/` – key ≠ file name for `hive`→`HiveMother`, `forge`→`ForgeLord`, `abyss`→`AbyssHeart` (table in CODEMAP) |
| Valid stat names for items/upgrades/characters | CODEMAP → "Player stats"; fields at the top of `PlayerSim` (`src/Sim/Player.cs`, section "statystyki") |
| Character ability code | `src/Sim/Player.cs`, section "umiejętności", `case "<key>":`; HUD extras (revolver ammo pips, cooldowns) in `RunHud` player panels |
| Blood altar | chance and min depth `Balance.Shrine*` + `Floor.cs`; HP cost and max-HP loss applied in `RunSim` section "znajdźki, piedestały, sklep" |
| Prices, rarity weights | `Items.cs` (`Price`, rarity weights), `Balance.PriceGrowth` |
| Ground hazards (spores, frost, spikes) | `HazardZone` in `src/Sim/Entities.cs`, spawned by bosses (e.g. `FrostColossus`, `SporeMother`); slow on players = `PlayerSim.SlowT` |
| Level-up perk choice, co-op lock | `src/UI/LevelUpOverlay.cs` (+ `RunScene.BlocksInput`, `InputSource.Owns`); perk effects `Items.ApplyUpgrade` |
| Shop UI / buying | `src/UI/ShopMenu.cs`; buying rules in `RunSim` section "znajdźki, piedestały, sklep" |
| Controls / key bindings | `InputManager.RegisterActions` (`src/Input/InputManager.cs`); per-player reading in `src/View/PlayerInput.cs` |
| Button glyph images | `art/glyphs/`, chosen by `InputManager.GlyphFor`, drawn by `GlyphIcon` / `InputPrompt` |
| Colours, fonts, focus frame | `src/UI/UiTheme.cs` |
| Options (resolution, volume, FPS cap, auto-aim) | `src/Core/Settings.cs` + `OptionsMenu` in `src/UI/Menus.cs` |
| Sound names | `audio/sfx/*.wav`; played via `g.Fx.Sound` / `Sfx.Play` |

---

## 1. Quick facts

- **Engine:** Godot **4.7.2 .NET**, C# **net8.0**, renderer `gl_compatibility`, base viewport **1920×1080**,
  stretch `canvas_items` + `expand` (any aspect ratio, fullscreen by default, `--windowed` for a window).
- **Projects:** `Otchlan.csproj` (assembly `Otchlan`) and `Otchlan.sln` – the `.sln` with configs
  Debug/ExportDebug/ExportRelease **must exist**, otherwise the Windows export ships without the C# DLL.
- **Start-up:** autoload `Game` (`src/Core/Game.cs`) → main scene `scenes/Boot.tscn` → `Boot` (`src/Core/Boot.cs`)
  picks a CLI mode or shows `MainMenu`.
- **Languages:** game text, code comments and `/// <summary>` docs are **Polish**; commit messages are **English**;
  README has English first, Polish below. Data keys are ASCII Polish (`lowczyni`, `kuznia`, `ostry_kamien`).
- **Repo:** https://github.com/hapsior/Abyss (public), branch `main`. CI (`.github/workflows/build.yml`) runs on
  every push: build → import → tests → Windows export → artifact `Otchlan-Windows`.
- **Content today:** 12 characters, 74 items, 15 level-up upgrades, 13 enemies, 8 bosses, 8 biomes × 5 floors = 40
  floors + endless "Głębia" (41+), 4 difficulties, 10 Abyss Seals, 71 achievements, 3 save slots, solo or
  same-screen co-op.

## 2. Commands

All Godot commands take game flags after `--`. Full flag table: CODEMAP → "Command-line flags".

| Task | Command |
|---|---|
| Build C# | `dotnet build` (cloud sandbox without nuget.org: `./tools/build.sh`, silent output = OK) |
| Import assets (after adding/changing files in `art/`, `audio/`) | `godot --headless --path . --import` |
| Run tests | `godot --headless --path . -- --run-tests` → last line `TESTY: N/N OK`; failures print `BŁĄD`; exit code 0 = OK |
| Play | `godot --path .` (add `-- --windowed` for a window) |
| Jump straight to a boss | `godot --path . -- --windowed --boss spore_mother` |
| Screenshots of menus/arena | `godot --path . --rendering-driver opengl3 -- --windowed --tour OUT_DIR [--uionly]` |
| Boss / character screenshots | `-- --windowed --boss-tour DIR [--bosses k1,k2]`, `-- --windowed --char-tour DIR [--chars k1,k2]` |
| Balance simulation (bot) | `godot --headless --path . -- --balance out.csv --chars rycerz --floors 40 --bot czlowiek --mode bench [--telemetry DIR]` |
| Item strength bench | `godot --headless --path . -- --item-bench out.csv --items kawa,serce --chars rycerz --seeds 3 [--verbose]` |
| Gamepad focus probe (UI) | `godot --path . -- --windowed --ui-probe [--start-shot shot.png]` |
| Regenerate the code map | `python3 tools/gen_codemap.py` (CI warns when it is stale: `--check`) |
| Telemetry report | `python3 tools/telemetry_report.py FILE.jsonl …` |
| Regenerate sounds/music | `python3 tools/gen_audio.py` (numpy) |
| Preview SVGs as a PNG sheet | `godot --headless --path . --script res://tools/render_svgs.gd -- /tmp/sheet.png 160 "$PWD/art/items"` |

Headless screenshots on Linux: wrap in `xvfb-run -a -s "-screen 0 2560x1440x24"` and add `--resolution 1920x1080`.

Cloud sandbox only: run `source /opt/godot/env.sh` first (puts `godot` and `dotnet` on PATH). Push with
`git -c push.negotiate=true push origin main`; the "repository moved" notice from GitHub is harmless.

**Always build before running tests.** If the build fails, Godot silently runs the *previous* assembly and the
results are stale (or a test run hangs).

## 3. Repository map

```
AGENTS.md            this guide            CLAUDE.md   imports this guide (Claude Code)
project.godot        engine settings       Otchlan.csproj / Otchlan.sln   C# project (sln needed for export)
export_presets.cfg   Windows export        README.md   EN + PL description
src/
  Core/       Game (autoload: screens, args, quit), Boot (CLI modes), Settings, JsonStore (atomic JSON in user://), Rng (PCG32)
  Input/      InputManager: InputMap actions (`Act`), last-used device, button glyphs (Xbox / keyboard)
  Platform/   IPlatform + LocalPlatform (hook for Steam achievements later)
  Save/       SaveSystem (3 slots + Profile), AchievementTracker (rules), TelemetryWriter (JSONL)
  Audio/      Sfx (pooled one-shots by name), Music (cross-fade, "explore" / "boss")
  Sim/        PURE GAME LOGIC – no scene nodes, runs headless (tests, bots, balance)
    RunSim.cs     one run: players, enemies, bullets, pickups, rooms, events, main Update loop
    Player.cs     SimInput + PlayerSim: stats, movement, shooting, dash, 12 character abilities, damage
    Enemy.cs      Enemy base AI, EnemyTypeAttribute, EnemyFactory
    Boss.cs       Boss base: phases, coroutine attacks, movement orders
    Enemies/      Slimes.cs, Flyers.cs, Bruisers.cs, Shooters.cs – one class per enemy key
    Bosses/       one file per boss (8)
    Floor.cs      floor layout (9×8 room grid), wave rolling, obstacle layouts
    Room.cs       25×12 obstacle grid, line of sight, flow fields, collision
    Entities.cs   Bullet, Pickup, Pedestal, Effect and its subclasses (poison cloud, fire, telegraph, hazard, totem, sentry…)
    Items.cs      item and level-up upgrade rolls, prices
    Content.cs    loads data/*.json into typed defs (`Content.Db`)
    Balance.cs    every tuning constant in one place
    Const.cs      world constants `C` (room size, view scale, floors per biome), directions
    Fx.cs         IFx – visual/sound requests from the sim (NullFx in tests)
    Telemetry.cs  RoomLog / RunTelemetry (per-room stats)
  View/       draws a running RunSim
    RunScene.cs   owns the RunSim, reads inputs, steps sim, routes events, opens overlays; RunSetup
    PlayerInput.cs  InputSource per player (keyboard+mouse, right half of keyboard, gamepad, solo merge, bot)
    EntityView.cs   sprites for players/enemies/bosses/pickups/pedestals
    BattleLayers.cs bullets, ground effects, top effects     RoomView.cs  floor, walls, doors, obstacles
    FxLayer.cs      particles, rings, damage numbers, shake (implements IFx)
    RunHud.cs       HUD, minimap, boss bar, banners, achievement toasts
    Art.cs          texture loading by convention + fallbacks      Shaders.cs  hit flash, biome tint
    BasicOverlays.cs  minimal overlays used by QA tours
  UI/         menus and overlays (Godot Control nodes)
    UiKit.cs      Ui helpers, ItemIcon, ConfirmDialog, MenuScreen base, FocusNav (explicit pad focus)
    UiTheme.cs    colours, fonts, panel boxes, focus frame
    Menus.cs      MainMenu, OptionsMenu, OptionRow, MenuBackground
    SlotSelect.cs NewRunFlow, SlotSelect, ModeSelect       CharSelect.cs, DiffSelect.cs (+ SealRow)
    LevelUpOverlay.cs, ShopMenu.cs, PauseMenu.cs, ResultScreen.cs, AchievementsScreen.cs (+ AchievementIcons)
    InputPrompt.cs  GlyphIcon, InputPrompt "[E] Take", FpsOverlay      ControlsBoard.cs  controls chart on floor 1
    ScreenshotTour.cs, CharacterTour.cs, UiProbe.cs   QA automation
  World/Sandbox.cs   stage-1 test arena (--sandbox)
tests/        TestRunner + *Tests.cs (51 tests), Bot.cs (bot + BotProfile), BalanceRun.cs, ItemBench.cs
data/         characters, items, upgrades, enemies, bosses, biomes, difficulties, seals, achievements (.json)
art/          SVG art: characters, weapons, enemies, bosses, items, pickups, projectiles, props, tiles, fx, glyphs, ui
audio/        sfx/*.wav, music/*.wav (generated by tools/gen_audio.py)
assets/fonts/ Titan One (titles) + Baloo 2 (body), OFL licences
scenes/       Boot.tscn only – everything else is built in code
docs/         PLAN, ART_STYLE, STEAM, CODEMAP (generated)
tools/        build.sh, gen_codemap.py, gen_audio.py, gen_data.py (one-off 1.1 import), render_svgs.gd, telemetry_report.py
legacy/       Python 1.0 sources + 1.1 data dump (reference only, `.gdignore`d)
.github/workflows/build.yml   CI
```

## 4. Architecture

### 4.1 Layers and data flow

```
InputSource.Read() ──► SimInput ──► RunSim.Update(dt, inputs)          (src/Sim, no nodes)
                                       │  state: Players, Enemies, Bullets, Room, Floor, Coins…
                                       │        ▲ read every frame by RoomView / EntityView / BattleLayers / RunHud
                                       ├──► g.Fx  (IFx)      ──► FxLayer: particles, sounds, shake, banners
                                       └──► g.Events (RunEvent) ──► RunScene.HandleEvents: HUD, saves,
                                                                     achievements, music, profile records
```

- **Sim** owns all game rules and state. It may use Godot value types (`Vector2`, `Color`, `GD.Print`) but never
  nodes or the scene tree, so it runs in headless tests, bots and balance runs.
- **View** reads sim state and draws it; it changes the game only through `SimInput` and RunScene methods
  (buy, take item, pick upgrade…). **UI** is menus and overlays.
- `RunScene._Process` uses the frame delta capped at 1/30 s; tests, bots and tours step with a fixed `1/60`.
  While an overlay is open (`RunScene.Overlay != null`) the sim is paused.

### 4.2 Units and coordinates
The sim keeps the Python 1.x units: a room is **1280×720** (`C.RX0..RX1`, `C.RY0..RY1`). The view scales everything by
**`C.ViewScale` = 1.5** to the 1920×1080 base viewport, so speeds, radii and ranges were ported 1:1.
Convert with `RunScene.WorldToScreen` / `MouseWorld`.

### 4.3 Randomness and determinism
- `g.R` (`Rng`, PCG32) for anything that affects gameplay; its state goes into the save, so a loaded run continues
  identically. `g.Cos` (`System.Random` seeded from the run seed) for cosmetics only (particles, scatter).
- Never use `GD.Randf`, `new Random()` or unseeded randomness inside `src/Sim` – tests compare two runs with the same
  seed (`SimTests`).

### 4.4 A run: floors, rooms, waves
- `RunSim` → `Floor` (9×8 grid, `RoomKind`: Start, Combat, Treasure, Shop, Shrine (blood altar), Exit, Boss) → `Room`
  (25×12 obstacle grid: Rock, Crate, Barrel, Pillar).
- Floors 1–40 = 8 biomes × 5 (`C.FloorsPerBiome`). Every 5th floor (5, 10, … 40) ends with the biome boss; the other
  floors end with an exit room with guardians (3rd floor of each biome – 3, 8, 13… – has a mini-boss guardian). 41+ is Głębia: biomes cycle
  (`Content.BiomeFor`), enemies keep scaling.
- Combat rooms hold 1–3 waves rolled by `Floor.RollWave` from the biome pool (`data/biomes.json` → `pool`) within a cost
  budget (`Balance.RoomBudget*`). The next wave enters when `Balance.NextWaveAt` of the current one is left.
- **Attack tokens** (RunSim section "żetony ataku") cap how many enemies shoot or charge at once; deeper floors grant
  more (`Balance.AttackTokenEvery`, `ChargeTokenEvery`).
- `RunState`: Play, Transition (room change), Descend (hatch to next floor), Dying.
- Items lie on **pedestals**: the player walks up and presses Interact (nothing is picked up automatically). Shops:
  pedestals with prices + a shopkeeper who opens `ShopMenu`. Blood altar: item for a share of HP (`Balance.Shrine*`).

### 4.5 Enemies and bosses
- Stats in `data/enemies.json` / `data/bosses.json`; behaviour in a class tagged `[EnemyType("key")]`.
  `EnemyFactory.Create(key)` finds classes by reflection; a key without a class gets the base chase AI.
  The `cls` field must equal the class name (`EnemyTests` checks it).
- `Enemy` base: target selection (co-op aware), thick line of sight (`HasLos`), firing-spot search, lead aiming,
  attack tokens, spawn protection. Enemies are tinted per biome in the view (`Shaders.Tint`, `biomes.json` → `tint`).
- `Boss`: `Attack(name, g)` returns a coroutine `IEnumerator<float>` – `yield return 0` waits one frame,
  `yield return 0.3f` waits 0.3 s; frame time is `Dt`. Attack names come from `bosses.json` → `attacks`; `phases` are
  HP fractions, `rest` the pause range between attacks. Movement through `Mv` ("chase" / "to" / "dir"); override
  `ResetState` when a phase change interrupts an attack; `AvailableAttacks` filters by phase. Damage to bosses is
  capped by `Balance.BossDpsCap`. `SlimeKing.cs` is the template.
- Visual state for bosses is plain fields read by `EntityView` (`Z`/`Lift`, `SquashX/Y`, `Charge`, `Alpha`…).

### 4.6 Players, stats, items, upgrades, characters
- **Stats are public `float` fields of `PlayerSim`.** JSON uses snake_case and maps automatically by reflection
  (`PlayerSim.StatFields`): `fire_rate` ↔ `FireRate`. Adding a float field makes it usable in items, upgrades and
  characters without other glue. An unknown stat name logs `Nieznana statystyka`.
- **Items** (`data/items.json`): `fx` list of `{stat, op, value}` applied in `PlayerSim.ApplyItem` – `+` adds the value,
  `*` multiplies by it (`1.2` = +20 %), `=` sets it. One-off effects via `special`: `coins15`, `coins30` (coins),
  `chaos` (two random items) – the full list is the `switch (item.Special)` in `ApplyItem`. Behaviour stats (homing, pierce, chain, room_ability,
  coin_heal…) are read where they act (shooting, damage, room start). Rarity 0–3, roll weights and prices in
  `Items.cs` / `Balance.cs`.
- **Upgrades** (level-up perks, `data/upgrades.json`): one stat, `values` per rarity (common→legendary), `op`:
  `%` multiply by (1+v/100), `-%` multiply by (1−v/100), `p` add v/100 (percentage points), `+` add v
  (`Items.ApplyUpgrade`). Three offered per level (`LevelUpOverlay`), reroll for coins, banish.
- **Characters** (`data/characters.json`): base `stats`, bullet/weapon look, `ability` with cooldown, `passive` text,
  `unlock` (`null` = always available, or `{kind: floor|win, value, text}`). Abilities are a `switch` on the character
  key in `Player.cs` section "umiejętności"; most passives are just stats (e.g. `room_shield`).
- Balance knobs: `src/Sim/Balance.cs` (HP growth per floor, projectile damage split, poison/chain/explosion multipliers,
  armor/dodge caps, shrine cost, wave budget, XP curve, prices); per-difficulty multipliers in `data/difficulties.json`;
  Abyss Seals (stackable modifiers) in `data/seals.json`, applied through `RunSim.SealMod`.

### 4.7 View
`RunScene` builds layers in code: `RoomView` → `GroundFxView` → `EntityView` (one `EntityNode` per entity) →
`BulletView` → `TopFxView` → `FxLayer` → `PromptLayer` (pedestal/shop prompts per player) → `ControlsBoard` (floor 1)
→ `RunHud`. Overlays come from static factories `RunScene.LevelUpFactory`, `PauseFactory`, `ShopFactory`,
`ResultFactory` (QA tours swap in `BasicOverlays`). Art paths follow `res://art/<kind>/<key>.svg` with fallbacks
(`Art.cs`); a missing file never crashes.

### 4.8 UI
- `Game.I.ShowScreen(screen)` replaces the current screen (`Game.ScreenLayer`); the world sits in `Game.WorldRoot`.
- New-run flow: `MainMenu` → `SlotSelect` → `ModeSelect` → `CharSelect` (P1, then P2 in co-op) → `DiffSelect` →
  `RunScene` → `ResultScreen`. State travels in `NewRunFlow`.
- Full-screen menus derive from `MenuScreen` (`UiKit.cs`): override `Header`, `Build(body)`, `OnBack()`, set
  `FocusTarget`; optional `Sub`, `Prompts`, `Parade`. Use `CardButton` for cards, `FocusNav.Grid` / `LinkVertical`
  for explicit D-pad neighbours (Godot's automatic focus jumps diagonally), `UiTheme` for colours and the focus frame.

### 4.9 Input and co-op
- `InputManager` registers InputMap actions (`Act.*`), tracks the last used device (`InputDevice`, `DeviceChanged`) and
  returns glyphs (`GlyphFor`): Xbox buttons for pads, key caps for keyboard. Mouse must move ~40 px within 300 ms
  before the UI switches to keyboard glyphs.
- Each player has an `InputSource` (`View/PlayerInput.cs`). Solo: `SoloSource` merges keyboard+mouse and any pad.
  Co-op: assignment by pad count (`RunScene.AssignInputs`); `KeyboardRightSource` for P2 without a pad.
- In co-op only the owner may drive the level-up and shop overlays: `InputSource.Owns(event)` +
  `RunScene.BlocksInput(event, owner)` in the overlays' `_Input`.
- Aim: auto-aim is an option per player (`Settings.AutoAimP1` off, `AutoAimP2` on by default); when it is on, manual
  aim (mouse movement, right stick, arrows) overrides it
  (`SimInput.Manual`, `InputSource.ManualHoldMs`, HUD shows it next to AUTO-CEL). Homing bullets only start homing
  past the aim point and inside a cone (`Bullet.HomeAfter`, `HomeCone`).

### 4.10 Saves, profile, telemetry
- `user://` = `%APPDATA%\Otchlan` on Windows, `~/.local/share/Otchlan` on Linux, `~/Library/Application Support/Otchlan`
  on macOS (`config/use_custom_user_dir`; `JsonStore.UserDir`). Writes are atomic (temp file + rename).
- `slot_0..2.json`: one run per slot (`RunSave`), saved on room entry, room clear, boss kill and quit; death deletes the
  slot. `profile.json`: unlocks, achievements, records, lifetime stats (`Profile`). `settings.json`: `Settings`.
- Telemetry: `RunSim.Telemetry` logs each room (time, HP lost by source, kills, dodges); `TelemetryWriter` appends to
  `user://telemetry/run_*.jsonl` (keeps 30 files). Used to compare human play with bot profiles.

### 4.11 Achievements and platform
`data/achievements.json` (`api` keys `ACH_*`) must match the rules in `AchievementTracker.BuildRules` one-to-one
(`AchievementTests.EveryAchievementHasRuleAndViceVersa`). Rules are `Step(api, condition)` (state checked each step) or
`Ev(api, eventCondition)`. Unlocks go to the profile and to `PlatformService` (`IPlatform`; Steam later, see STEAM.md).

### 4.12 Audio
`g.Fx.Sound("name", volume)` from the sim, `Sfx.Play("name")` from UI → `res://audio/sfx/name.wav` (missing file =
silence). `Music.Play("explore" | "boss" | null)` is called every frame and only cross-fades on change.

## 5. Recipes

**Add an enemy**
1. `data/enemies.json`: entry with `key`, `cls` (class name), `hp`, `radius`, `speed`, `contact`, `xp`, `coin`, `cost`…
2. Class in `src/Sim/Enemies/<Group>.cs`: `[EnemyType("key")] public sealed class X : Enemy`, override `Ai`/`Update`.
   Use `TakeToken("shot"|"charge")` before attacking and `HasLos` before shooting.
3. Art `art/enemies/<key>.svg` (style: docs/ART_STYLE.md), then import.
4. Add it to one or more biome `pool`s in `data/biomes.json`.
5. `EnemyTests` cover every key automatically. Regenerate CODEMAP.

**Add a boss**
1. `data/bosses.json` entry (`attacks`, `phases`, `rest`, `hp_mult`, `radius`…); set it as `boss` of a biome.
2. `src/Sim/Bosses/<Name>.cs`: `[EnemyType("key")] sealed class : Boss`, `Attack(name, g)` switch → coroutines
   (copy the pattern from `SlimeKing.cs`); override `ResetState` if it keeps state.
3. Art `art/bosses/<key>.svg`. Check it with `--boss key` and `--boss-tour DIR --bosses key`.
4. `BossTests` force every phase and attack of every boss automatically.

**Add a character**
1. `data/characters.json` entry (stats, ability, ability_cd, weapon, bullet, colours, unlock).
2. Ability: new `case "key":` in `Player.cs` section "umiejętności"; new stat fields if needed (§4.6).
3. Art `art/characters/<key>.svg` and `art/weapons/<weapon>.svg`.
4. Update the count in `SimTests` (`Assert.Equal(12, db.Characters.Count)`); `CharacterTests` run every character.
   Achievements that count characters update themselves.

**Add an item**
1. `data/items.json` entry: `key`, `name`, `desc`, `rarity` 0–3, `fx` list, optional `special`. Example +20 % fire
   rate: `"fx": [{"stat": "fire_mult", "op": "*", "value": 1.2}]` (`fire_rate` is the base shots/s, `fire_mult` the
   multiplier – stat names in CODEMAP).
2. New behaviour → new float stat on `PlayerSim` + code where it acts; one-off effect → `special` case in `ApplyItem`.
3. Art `art/items/<key>.svg`. Update the item count in `SimTests`.
4. Measure it: `--item-bench out.csv --items key` (power vs. baseline at early/mid/late floors).

**Add a level-up upgrade** – `data/upgrades.json` (`stat`, `op`, `values` per rarity, `desc` with `{v}`); its icon is
picked by stat in `Ui.StatTex` (`art/ui/stat_*.svg`, unknown stat → star).

**Add a biome** – `data/biomes.json` (colours, `decor`, `pool`, `boss`, `tint`), tiles `art/tiles/<key>_<kind>.svg`,
rock variant in `Art.RockFor`, update the biome count in `SimTests` and achievement rules (`ACH_BIOME_n`).

**Add a menu screen** – class deriving from `MenuScreen` in `src/UI/`, open with `Game.I.ShowScreen(new X(...))`,
link focus with `FocusNav`, check it with `--tour DIR --uionly` and on a pad.

**Add an achievement** – entry in `data/achievements.json` + `Step`/`Ev` rule in `AchievementTracker.BuildRules`
(+ a counter in `Profile.Stats` if it is cumulative) + icon mapping in `AchievementIcons` if new.

**Add a sound** – generator in `tools/gen_audio.py` (or drop a `.wav` in `audio/sfx/`), import, call
`g.Fx.Sound("name")`.

**Add a test** – `public static void Name()` with `[Test]` in a class in namespace `Otchlan.Tests` (`tests/`), use
`Assert.True/Equal/Near`. Sim tests build a `RunSim` directly and step it with `Update(1f / 60, inputs)`; `Bot`
produces inputs.

**Change balance** – edit `Balance.cs` or the JSON, then run `--balance` / `--item-bench` with several bot profiles
(`idealny` = perfect dodger, `czlowiek` = human-like, `niedzielny` = casual) and modes (`god` immortal, `bench` real
damage without death, `mortal`). Update test expectations that pin item values (`SimTests`). Note the outcome in
docs/PLAN.md → "Balans".

**After any change:** build → tests → (if UI) screenshots → `python3 tools/gen_codemap.py` → commit.

## 6. Testing and QA tools

- `tests/TestRunner.cs` finds static `[Test]` methods in `Otchlan.Tests` and runs them inside Godot (also headless).
- `tests/Bot.cs`: bot that fights, dodges, collects, explores and descends through `SimInput` like a player;
  `BotProfile` sets reaction time, missed bullets, aim error, greed.
- `tests/BalanceRun.cs` (`--balance`): per-floor CSV (time, kills, damage taken as % max HP, deaths) and optional
  telemetry JSONL. `tests/ItemBench.cs` (`--item-bench`): each item vs. baseline on an endless arena per game stage.
- `src/UI/ScreenshotTour.cs` (`--tour`, `--boss-tour`), `CharacterTour.cs` (`--char-tour`), `UiProbe.cs`
  (`--ui-probe`): automated screenshots and gamepad focus checks. Look at the PNGs – the tests do not see the UI.

## 7. Conventions

- Polish for anything the player sees, code comments and `/// <summary>`; English for commit messages.
  English localisation of the game is planned (docs/PLAN.md) – keep player-facing strings easy to find (data JSON and
  UI code), do not build strings from word fragments.
- Give every public type and important public member a `/// <summary>` – CODEMAP is built from them.
- Tuning numbers live in `Balance.cs` or `data/*.json`, not as literals scattered through the code.
- Sim never touches nodes; View never changes rules. New gameplay randomness uses `g.R`, cosmetics `g.Cos`.
- Keep `data/*.json` the source of truth (`tools/gen_data.py` was a one-off import from 1.1 – do not rerun it).
- Keep all tests green; when a deliberate change breaks an expectation, update the test in the same commit.
- Commits: small, English, imperative ("Add frost colossus slow zones"). Push to `main`; CI must stay green.

## 8. Gotchas (learned the hard way)

- Export without `Otchlan.sln` → `Otchlan.exe` starts without C# ("exe does not start"). CI greps `ERROR` in the export
  log and checks `data_Otchlan_windows_x86_64/Otchlan.dll`.
- A failed C# build leaves the old DLL in place – Godot runs it and tests lie or hang. Read the build output first.
- Bot/enemy flow fields are cached; the cache key includes the room and `Room.Version` (bumped when an obstacle breaks).
- Use `Room.LosThick` with the mover's radius, not `Los`, for anything that moves or shoots through gaps between rocks.
- Spawned pickups/chests must use `RunSim.FreeSpotNear`; pickups stop at solid tiles.
- Unseeded `Random` in the sim breaks determinism tests – use `g.R` / `g.Cos`.
- Bosses are not biome-tinted (they looked washed out); their hit flash is softened.
- Guard indexes into `Room.Waves` – tests clear the list.
- Gamepad focus: always set explicit neighbours with `FocusNav` on grids of cards.
- Co-op overlays must call `RunScene.BlocksInput` in `_Input`, or the other player can pick for you.
- The Titan One font draws "Ł" like a "t" at small sizes – use it only for big titles.
- After adding art or audio run `--import`, otherwise `ResourceLoader.Exists` is false and fallbacks are used.

## 9. Glossary PL → EN

| Polish (code, data, UI) | English |
|---|---|
| wyprawa | run |
| piętro / kraina / Głębia | floor / biome / endless depth mode (41+) |
| pokój, fala, strażnik | room, wave, guardian |
| przedmiot, piedestał, sklep / sklepikarz | item, pedestal, shop / shopkeeper |
| ołtarz krwi (Shrine) | blood altar |
| ulepszenie, awans | level-up upgrade (perk), level-up |
| znajdźka, moneta, serce | pickup, coin, heart |
| zryw, umiejętność, bierna | dash, ability, passive |
| żeton ataku | attack token |
| pieczęć (Otchłani) | Abyss Seal (stackable difficulty modifier) |
| trudność: łatwy / normalny / trudny / koszmar | easy / normal / hard / nightmare |
| osiągnięcie, profil, slot | achievement, profile, save slot |
| nakładka, fokus, glif, podpowiedź | overlay, focus, button glyph, prompt |
| celowanie (ręczne), auto-cel, naprowadzanie | (manual) aim, auto-aim, homing |
| obrażenia, pancerz, unik, kryt | damage, armor, dodge, crit |
| trucizna, podpalenie, spowolnienie, łańcuch, wybuch | poison, burn, slow, chain, explosion |
| BŁĄD / TESTY | ERROR / TESTS (test output) |

Characters: rycerz knight, lowczyni huntress, berserker, mag mage, zlodziej thief, alchemik alchemist, upadly fallen,
bard, inzynier engineer, szaman shaman, mnich monk, rewolwerowiec gunslinger.
Biomes → boss: piwnice cellars → slime_king, katakumby catacombs → lich, groty flooded grottos → hive,
kuznia forge → forge, grzybnia mycelium → spore_mother, lodowa_krypta ice crypt → frost_colossus,
mechanizm mechanism → clockmaker, otchlan abyss → abyss (Abyss Heart, final boss on floor 40).
Enemies: slime/big_slime glut, bat nietoperz, shooter kultysta (cultist), charger dzik (boar), turret oko (eye),
bomber wybuchacz, summoner nekromanta, golem, sniper snajper, ghost upiór, spinner kolczak, imp chochlik.

## 10. Status
Stages and what is done: docs/PLAN.md → "Etapy". Open items: docs/PLAN.md → "Do zrobienia później" (English version
of the game, Steamworks.NET, difficulty calibration from real-player telemetry).
