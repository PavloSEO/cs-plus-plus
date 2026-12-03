# UI that fits, and seeing your people (Castle Story++)

Status: research spec, 2026-12-03. Read-only: nothing was run in the game, no DevTools call, no build.
Base: fork `main` at `66aa37a` (repository root). Paths below are relative to it.
Convention: **[V]** = read in code or seen in a screenshot; **[NV]** = not verified (needs the live game later).
Screenshots used (game folder, `BepInEx\devtools\screenshots\`): `ingame-1440p.png (in-game screenshot)` (in game, 2560x1440), `screenshot_2026-12-03_21-38-54.png` (title screen, Load Game, 2560x1440).

---

## 1. Current state

### 1.1 Layers: who draws what

| # | Layer | Drawn by | Canvas / scaling | Used for | Evidence |
|---|---|---|---|---|---|
| L1 | Game's own legacy menus | `Container`/`Containee` scene objects (title), `LobbyMenu` C# builder (lobby), Lua LUI (HUD, only when `CsGameMenu` is off) | game's prefab canvases; the game sets no `CanvasScaler` in code, `CanvasScalerDriver` is not in the dump [NV for values] | title screen, lobby, population widget, resources? | `docs/spec/11-интерфейс.md` "Canvas и масштаб"; `LuaUiConfig.cs:71-80` |
| L2 | **CsMenus** on `LuiCanvas` | `CastleStoryPlus/LuaUi/*`, `GameUi/*`, reloadable `CastleStoryPlus.UI.dll` | `ScreenSpaceOverlay`, **`ConstantPixelSize` x `Neo.canvasScale`**, re-read on settings change; layers Menus / Dialogs / Tooltips | in-game bars, sidebars (272 wide), task list, popups, tooltips, scoreboard, modals | `LuiCanvas.cs:104-122`, `:131-137`; `UiPanels.cs:14-19` |
| L3 | **UiKit windows** (own canvases) | `CastleStoryPlus/UI/*`: CallToArms, ModSettings, HordeLobby, TaskCrewSizeLobby, ItemHint, ... | `ScreenSpaceOverlay`, **`ScaleWithScreenSize` 1920x1080, match = 1 (height)**; sorting 900 (call to arms), 905 (lobby panels), 960 (item hint) | mod windows, lobby extras, hover hint | `UiKit.cs:46-59`; `CallToArmsPanel.cs:607`; `HordeLobby.cs:57`; `ItemHint.cs` |
| L4 | **Title screen C# skin** | `CsMainMenu.cs` (`CsTitleColumn` + `CsTitleButton`), on by default | children of the game's own `Containee` objects, copy their Graphics | title columns "Left: Main", "Left: Play", ... | `CsMainMenu.cs:22-36`, `:116-183`; `LuaUiConfig.cs:71-75` |
| L5 | World-space | game's `NameTag` + our `NameTagXp` bars | over units | "Bob [Lv 3 Master Woodcutting]" + 2 XP bars | `NameTagXpPatches.cs:12,66-82`; `NameTagXp.cs:104-148` |

Three palettes/styles coexist: `UiKit` (flat dark, yellow 1/.8/.25, 13-22 px fonts), `LuiStyle`+`UiTheme` (CastleYellow, rounded sprites, 14/11/18 px), and the game's own (yellow title screen). `UiKit.cs:13-19`, `LuiStyle.cs:16-73`, `UiTheme.cs:11-50`.

### 1.2 Scaling at 2560x1440 (facts)

- L2 is **not** scaled by resolution. In `ingame-1440p.png (in-game screenshot)` the "New Task" sidebar spans x=48..320 of 2560, i.e. exactly 272 px: scale 1.0 [V, screenshot]. Its text (about 14 px) is small at 1440p; 4K would be worse.
- L3 **is** scaled: a 1080-unit-tall canvas becomes 1440 px (x1.33) and 2160 px at 4K (x2). A `HordeLobby` label of font 17 renders about 22.7 px at 1440p, while a sidebar label of font 14 stays 14 px. Same screen, two ratios (1.33x apart at 1440p, 2x at 4K).
- L1 scaling is unknown [NV]. The title screenshot shows a 243-px left column on 2560 (9.5%); whether that is the game's `ScaleWithScreenSize` or constant pixels cannot be told from one image.

### 1.3 What overflows, and why (hypotheses)

| ID | Hypothesis | Evidence | Confirm later |
|---|---|---|---|
| H1 | **Two scale regimes** (L2 constant, L3 scaled) make panels that sit next to each other disagree in size by 1.33x (1440p) / 2x (4K); every fixed pixel number is right for one only. | `LuiCanvas.cs:107-109` vs `UiKit.cs:53-56`; sidebar 272 px in screenshot | `GET /api/ui/rect?q=CS panel` vs `?q=InvasionPanel`: compare width in px (expect 272 vs 364x1.33=485) |
| H2 | **Lobby extras are placed by magic numbers**, not against the game's lobby layout: x=0, y=`Bottom`=200 (reference units), width 364, stacked by adding the lower panel's `anchoredPosition.y + rect.height + Gap`. The game's lobby column is another canvas with its own scale [NV], so the stack lands over whatever the game draws at the lower left. | `HordeLobby.cs:24-26,61-64,153-157`; `TaskCrewSizeLobby.cs:26,53-56,98-103`; `CheatGuardLobby.ShownPanel` chain | in a lobby (needs host/lobby, not now): `/api/ui/rect?q=InvasionPanel`, `/api/ui/tree?q=LobbyMenu&depth=3` for the game's column rect; `/api/screenshot` |
| H3 | **Three panels grow upward with no max height**: Cheats + Crew size + Invasion (7 rows + a 3-4 line info text) each `ContentSizeFitter`-fitted; estimated total 450-550 reference units on top of y=200 (my arithmetic, [NV]). Adding the Horde strength info line made it longer; nothing scrolls or collapses. | `HordeLobby.cs:65-72,101,175`; `TaskCrewSizeLobby.cs:57-64,75` | `/api/ui/rect` height of each panel at 1080p and 1440p |
| H4 | **Panels on L2 have a fixed width (272) and the tooltip is wider than its host**: in `ingame-1440p.png (in-game screenshot)` the "Tree farm" hint bar spans x=252..532 and spills over the sidebar edge (320) onto the world. Tooltip layer is not clamped to the parent panel (by design) but not to the screen either [NV]. | screenshot; `LuiCanvas.cs:115-119` | `/api/ui/rect?q=Tooltips` while hovering |
| H5 | **Neighbour collision with the game's own widgets**: the game's POPULATION widget (bottom, x=324..644, y=1072..1360 in the screenshot) starts right where the 272-wide sidebar ends (320); a wider sidebar (e.g. a People panel at 360 px) or `Left` + popup combined would overlap it. | `ingame-1440p.png (in-game screenshot)` | `/api/ui/tree?q=Population` to read the game widget's rect |
| H6 | **Text does not fit because rows have fixed pixel heights and text wraps** (`UiStatus` blocks are 64-92 px; `CreateRow` min height only). Long names or Russian text (30-40% longer) will wrap or clip. | `UiRowViews.cs:201-354` (per draft), `UiKit.cs:147-175` | feed a long name into a test row |

Confirmation procedure for all (when the owner allows touching the game): (1) at 1920x1080 and at 2560x1440 call `POST /api/screenshot?maxWidth=1280`, (2) `GET /api/ui/rect` for each named object above, (3) fill a table "object / x / y / w / h / scale = w_px / w_units", (4) H1 is true if scale differs between L2 and L3 objects.

---

## 2. Main-menu duplicate labels (CsMainMenu)

**Symptom** [V]: `screenshot_2026-12-03_21-38-54.png`, title screen after PLAY -> Load Game. The top of the left column shows **PLAY / CONTINUE / LOAD GAME** as three big centered, non-interactive headers (y=195, 271, 347), then the real rows: LOAD GAME (white = chosen), SINGLEPLAYER, MULTIPLAYER, WORLD EDITOR, CREDIT ISLAND; OPTIONS and BACK at the bottom. LOAD GAME appears twice. Log: `CsMainMenu: the buttons of Left: Main / Left: Play / ... are drawn in C#` (`LogOutput.log` lines 227, 231, 236, 696).

**Key observation:** the three header texts are exactly the three items that **our own `ContinueButtonPatch` creates in "Left: Main"** (it clones the game's Play item into CONTINUE and LOAD GAME right below it: `Menus/ContinueButtonPatch.cs:11-12,36-37,56-80`). Vanilla would show one header (PLAY, the opened item). So the extra two headers are our clones, and the third "LOAD GAME" duplicates the real row.

**Likely causes (ranked):**

| Rank | Cause | Where | Why it fits |
|---|---|---|---|
| 1 | The cloned items copy **every field of Play's `Container.Item`** by reflection (state, group, layout, contexts) so they inherit Play's "opened/header" state; when Play opens, all three show as header rows. | `ContinueButtonPatch.cs:56-67` (comment on line 58-59 says the copy is deliberate so the item is not hidden "in the default Closed state") | exactly three headers = Play + 2 clones; they are non-clickable because the header state has no action (and the clones' `actionItems` are empty, line 65) |
| 2 | `CsTitleButton` **hides the source graphics with `canvasRenderer.SetAlpha(0)` each frame and draws copies that read only `source.color`**, so any visibility the game expresses through the source's own canvasRenderer alpha/cull (fade-out of collapsed rows) is lost: collapsed rows stay visible on the copies. | `CsMainMenu.cs:290-309` (`shown = source.isActiveAndEnabled`, copy colour from `source.color`) | would also produce ghost rows, but would not explain why exactly the clone set appears |
| 3 | A skin on a cloned item: `Instantiate(play.instance.gameObject)` clones Play's child `CSP_TitleButton` too; code removes it by `Find` (`CsMainMenu.cs:145-150`) but `Destroy` is deferred and the clone's twins have `_containee == null` until destroyed. | `CsMainMenu.cs:143-159,161-166` | cosmetic at most; would double text for 1 frame, not permanently |
| 4 | `Refresh()` collects `GetComponentsInChildren<Graphic>(true)` of the item including graphics of **nested** `Containee`s; those are then also copied by their own skin: each nested label drawn twice. | `CsMainMenu.cs:202-214` | nested layout not seen in dump [NV] |

**How to discriminate (cheap, 2x2, needs restart; do when the owner is not playing):** config `[LuaUi] CsMainMenu` on/off x `ContinueButton` on/off (features `Features.ContinueButton`, `Features.CsMenus`); screenshot the Play screen each time. Also, with the game on the title screen: `GET /api/ui/containers?q=Left: Main` (items: state, instance) and `GET /api/ui/tree?q=Left: Main&depth=4` (are the three header objects active, do they carry `CSP_TitleButton` children, what are their canvasRenderer alphas).
- Headers gone with `ContinueButton` off, present with `CsMainMenu` off -> cause 1.
- Gone with `CsMainMenu` off, present with `ContinueButton` off -> cause 2 or 4.

**Fix approach (not written):**
1. Immediate workaround: `[LuaUi] CsMainMenu = false` (restart). Open question for owner: what does the C# title skin buy? The in-game note says the title screen is not Lua (`CsMainMenu.cs:11-13`), so the "slow Lua build" motive does not apply; if nothing, default it to off.
2. If cause 1: make the clones start in the same **state as Play's siblings that are hidden when a sub-menu opens** (copy fields, then overwrite `state`/open flag with that of a plain sibling like Options), or insert them as real items of the target group. Add a test: after opening Play, count visible `Containee`s whose title is PLAY/CONTINUE/LOAD GAME = 1.
3. If cause 2: do not zero the source's alpha; restyle **in place** (swap sprite/font/colour on the game's own Graphics), so the game's fades and hiding keep working; or mirror `source.canvasRenderer.GetInheritedAlpha()` captured before our override into the copy.
4. Guard both: skip a source whose `GetComponentInParent<Containee>() != _containee` (cause 4).

---

## 3. Designs, phased

Order: P0 (hours: workaround, anchoring) -> P1 (a, e, f) -> P2 (b) -> P3 (d) -> P4 (c). P1 first because scale and style tokens are inputs to every other panel.

### (a) Hover tooltip on a bricktron

**Goal:** point at your own bricktron: card with name, general level, best profession and tier, combat tier, current job.

```
+--------------------------------+
| Bob                      Lv 7  |   Lv bar (xp to next level)
| Master Woodcutting      [####-]|   best profession, tier, progress to next tier
| Apprentice Melee               |   best of Melee/Archery (combat mastery)
| Job: Mining      * talent: Mining |
+--------------------------------+
```

**Hook [V pattern, NV for units]:** `Picker.OnAction` postfix already records `RaycastHit.HitGameObject` for non-terrain hits (`UI/ItemHint.cs:180-191`) and `ItemHint` renders at the cursor and hides over menus via `EventSystem.IsPointerOverGameObject` (`ItemHint.cs:56-62`). Reuse the same hook, resolve `hit.GetComponentInParent<Labor>()`. `ItemHint.Item` explicitly returns null for `Labor` (`ItemHint.cs:91`), so no clash. Unverified: that the picker's raycast reports a bricktron as `HitGameObject` (the game also has its own unit hover/selection) - test first with `/api/selection`-style logging; fallback: `BlueprintsHighlightDriver.OnObjectHovered` equivalent for characters (not located) or a screen-space nearest-unit test against `UIGameObserver.bricktrons`.

**Data:** all from `WorkerExperience` (section 4): `GeneralLevel(labor)`, `Best(stats, out progress)`, `TierOf`, `ProgressionRules.TierName/NameOf`, best of `TierOf(stats, Melee/Archery)`, `Labor.Occupation.CurrentOccupation` (as `CallToArmsPanel.cs:272`), talent `stats.Talent - 1`.

**Rules:** only own faction (and allies later); dwell 0.25 s; hide while any mouse button is held (selection box, camera drag) or pointer over UI; follow cursor with offset, **clamp to screen**; text rebuilt only when `WorkerStats.Changed` fires for that unit or the hovered unit changes (no per-frame string work). Show Novice too (the name tag hides it: `WorkerExperience.cs:142`).

**Host:** `LuiCanvas.Tooltips` layer (no raycaster, scales like the rest: `LuiCanvas.cs:115-119`) rather than a new UiKit canvas, so P1 scale applies automatically. Optional step 1b: add combat tier to `LevelSuffix` / name tag (`WorkerExperience.cs:132-147`) behind a config flag.

### (b) "Population & skills" panel (left)

Follow the earlier draft (`props/panel/proposal.md`, unbuilt), with these changes:
- Feature `PopulationPanel` in `CastleStoryPlus/Population/`; `GameMenuItems.Extend(Build)`; `UiPanel{Id="population", Group=menu.Left}`; a button in `menu.LeftBar` after "score" (pattern: `Achievements/AchievementPanel.cs:18-84`; `menu.Left` is exclusive and closes other left panels - `GameMenuController.cs:735-748`, per draft `:676-682` [partly V]).
- Rows: `UiStatus` (icon, `Caption`=best profession tier, `Title`=name, `Detail`=`Lv 7  ·  Master Woodcutting  ·  Apprentice Melee`, `Progress`=tier progress, `Value`=`Lv 7`; `OnClick` selects, `Tooltip` lists all 10 slots) - the type exists (`GameUi/UiModel.cs:120-144`).
- **Sort/limit:** the draft's pool of 30 is too small for 100 units. Pool = 40 pre-built rows (rebinding by index, since views are built once); header line "Showing 40 of 87 - [Open People view]" -> (c). Sort: level desc, tier desc, name (pure rules + tests in `Population/Logic/`).
- Width: stays at the standard sidebar width (272 reference units, x scale from (e)). A 272-wide row fits name + "Lv 7" on line 1 and "Master Woodcutting" on line 2; combat on a 3rd line only when tier > 0.
- Refresh 4 Hz while open, plus `GameUiState.Announce()` on `WorkerStats.Changed` (pattern `AchievementPanel.cs:24-30`).
- v2: own `UiGroup` so it can stay open next to "New Task" (draft: +`UiPanel.Hidden`, 3 lines in `CsPanelView.ReadSections`).

### (c) "People tree" full-screen view

**Entry:** button in (b) header and in the top bar; Esc closes; no new hotkey in v1 (a free Rewired action is needed: spec 13).

**Host:** a dialog on `LuiCanvas.Dialogs`, covering 90% x 86% of the screen, dim backdrop, so it follows scale (e).

```
+--------------------------------------------------------------------------------+
| PEOPLE (87)   [Search........]  Profession: [All v]  Tier >= [Any v]  [x] Idle |
|  View: (Table) ( Tree )                          Sort: Level v   [X]            |
+--------------------------------------------------------------------------------+
| Name        Lv  XP bar | Wood Mine Craft Loom Altar Forge Build Haul | Melee Arch | Job
| Bob          7  [###-] | MMM  A    -    -    -     -     A     -    | N     -    | Mining
| Alice        6  [##--] | G    -    A    -    -     -     N     N    | A     N    | Build
| ...                    | (pips: Novice o  Apprentice 1  Master 2  Grandmaster 3, * = talent) |
+--------------------------------------------------------------------------------+
Tree view: group by best profession -> tier -> people (collapsible)
  v Woodcutting (14)            v Mining (9)       > Building (22) ...
     Grandmaster (1) Bob           ...
     Master      (3) ...
```

**Data model (snapshot, one per refresh, immutable per row):**

| Field | Source |
|---|---|
| `Id` (netId), `Labor` ref | `Labor.state.netId` |
| `Name` | `Nom.GetNom()` fallback `labor.name` (`CallToArmsPanel.cs:233-237`) |
| `Level`, `LevelProgress` | `WorkerExperience.GeneralLevel`, `Progress(WorkXp+CombatXp)` |
| `Points[10]`, `Tier[10]`, `TierProgress[10]` | `WorkerStats.Mastery`, `TierOf`, `ProgressionRules.TierProgress` |
| `Best`, `BestTier`, `BestCombat`, `BestCombatTier` | `Best(...)` + max of slots 8/9 |
| `Talent` (slot or -1) | `stats.Talent - 1` |
| `Job` (text) | `Occupation.CurrentOccupation` (host-only `Practising` is not available on clients, `WorkerStats.cs` field comment) |
| `Role` | `CallToArms.RoleOf` (optional column) |

**Sort keys:** name, level, XP, any one profession's points/tier, best tier, combat tier, job. **Filters:** text, profession (has tier >= N in it), idle/working, soldiers (role), talent. Sort and filter are pure functions on the snapshot list (`Population/Logic/`), unit-tested.

**Click:** select the unit in game (via the observer/selector - unverified that `UIGameSelector.Select` selects a unit; draft flagged the same) and, on double click, focus the camera (API not located) [NV]. Hover = the (a) card content.

**Performance (target: 100 units, 14 columns):**
- Snapshot at **4 Hz only while visible**; dirty-flag on `WorkerStats.Changed` and on unit-set change; never when closed (`GameMenuRoot.Update` pattern, `UiViews.cs` per draft).
- Copy `CheckCreation()` result before sorting (it returns the game's live set, do not mutate): `CallToArmsPanel.cs:222-231`.
- **Virtualized rows:** about 28 visible row views recycled over a `ScrollRect` (not 100x14 Text objects = 1400+ components). Cells: one `Text` per cell and one small `Image` per pip, set only when the value changed (the `if (text != value)` idiom already used: `HordeLobby.cs:178-184`).
- Rebuild budget: sorting 100 rows + 10 `TierFor` loops each is microseconds; the cost to watch is layout rebuild, hence fixed cell widths, no `ContentSizeFitter` in rows.

### (d) Lobby panel that fits

**Problem:** three separate canvases (`CheatGuardLobby`, `TaskCrewSizeLobby`, `HordeLobby`) stack by reading each other's `ShownPanel` (`HordeLobby.cs:152-157`) in the lower-left of the game's lobby; fixed width 364, fixed bottom 200 (H2, H3).

**Design - one "Castle Story++" lobby drawer** (recommended over squeezing into the column):
- A single small button "ADDON" (yellow outline) in the lobby, near the game's own ready/back controls; click toggles a drawer.
- One canvas, one panel, one `ScrollRect` list with **collapsible sections** registered by features: INVASION, TASKS (max bricktrons per task), CHEATS. Replaces the `ShownPanel` chain with `LobbyAddon.AddSection(id, title, build, refresh)`.
- **Placement against the game, not magic numbers:** read the game's lobby column rect (`LobbyMenu` panel `RectTransform.GetWorldCorners` -> screen px) and put the drawer beside it, full height minus margins, width = 360 reference units x scale; if the rect is not found, fall back to top-left + 260. Max height = canvas height minus 2 margins; scroll beyond.
- Info text moves to a one-line `?` tooltip per row (frees 3-4 lines of the panel); rows are label | stepper | value with Flexible label so Russian text wraps instead of overflowing.
- Alternative considered: put sections inside the game's lobby panel via `LobbyMenu.AddPanels` postfix (`docs/spec/11`, "Как менять модом"). Rejected for now: `ReloadOnOpen` recreates every panel at each open, and `BuilderUtility.Parent` re-parents panels (traps 1-2 in the spec); more fragile than an overlay.

### (e) UI scale for 1440p / 4K

Goal: L2 and L3 scale by one rule, and the player can override.
- New config `[Ui] Scale = Auto | 1.0 | 1.25 | 1.5 | 2.0`. **Auto** = `clamp(Screen.height / 1080, 1, 2)` rounded to 0.25 (1440p -> 1.25 or 1.33 if not rounded; 4K -> 2). Default for the owner: Auto.
- L2: `scaleFactor = Neo.canvasScale * ModScale` in `LuiCanvas.Build` and `OnSettings` (`LuiCanvas.cs:107-109,131-137`). Panels defined in 1080-reference units then look the same at every resolution.
- L3: already 1080-referenced; multiply by the user's "Scale" relative factor by setting `referenceResolution` to `1080/ModScale` only if the owner wants it larger than the screen-height rule; otherwise untouched.
- Constraint: scaling only the mod's menus leaves the **game's own** widgets (POPULATION, anything left in L1) at 1x, so they can collide (H5). Two options: (1) accept and keep the popup/sidebar bottom offsets derived from scaled values; (2) port the game-wide patch from the donor (`CommonFront/GuiScalePatch.cs`: prefix `CanvasScalerDriver.OnSetSettingIntoGame`, plus 3 helper patches) - class missing from the dump, find via `AccessTools.TypeByName` [NV]; draft is in `props/ui/proposal.md` "Не сделано". Recommended order: option 1 first (safe, reloadable), option 2 as `GuiScale` feature behind its own switch.
- Layout implication: with Auto at 1440p the 1080-reference canvas is 1920x1080 units, so `CsPanelView.Bottom = 154` and the 272/48 sizes keep their proportion to the screen (as at 1080p).
- Localization hook (from the ui draft): `UiText.T/F` with `[Ui] Language = Auto|English|Russian` (`props/ui/changes.patch`); Cyrillic glyphs in `ProximaNovaRegular` [NV].

### (f) Style guide basics (reuse `LuiStyle` + `UiTheme`; stop using raw `UiKit` colours)

| Token | Value | Source |
|---|---|---|
| Accent | CastleYellow `(1, 197/255, 10/255)` | `LuiStyle.cs:16` (replaces `UiKit.Yellow` `(1,.8,.25)`) |
| Panel bg | `BgPanel (0.09,0.09,0.09,0.85)`; popup `BgPopup (0.075,0.07,0.06,0.95)` | `LuiStyle.cs:43`, `UiTheme.cs:34` |
| Text | primary `0.88` grey (`UiKit.TextColor`), muted `UiTheme.TextMuted`, dim `TextDim`, good `Good` | `UiTheme.cs:11-23` |
| Fonts | body ProximaNovaRegular, bold ProximaNovaBold, titles KorolevMedium | `LuiStyle.cs:83-107` |
| Sizes (reference 1080) | title 18, body 14, small 11; minimum readable 11 (14.7 px at 1440p with scale 1.33) | `LuiStyle.cs:69-73` |
| Spacing | 4 / 8 / 12 grid; panel padding 12; row gap 4 | `UiKit.cs:77-79` (14/10/14/4) -> normalise |
| Hit target | 28 min height for clickable rows/buttons; 48 for bar buttons | `LuiStyle.cs:65` |
| Radius | panel 10, button 8, slot 6, pill 11, bar 3 | `UiTheme.cs:42-50` |
| States | hover = `LuiStyle.Hovered(bg)`; selected = yellow outline `Highlight`; disabled = alpha 0.7 | `LuiStyle.cs:50-59` |
| Text overflow | labels `Flexible`, wrap on, no fixed width for text; numbers fixed width | `UiKit.cs:164-175,245-255` |

Migration: make `UiKit.Yellow/Background/TextColor` alias the `LuiStyle` values (one commit, no layout change), then move `CreateButton`/`CreateWindow` to `UiTheme.Round` sprites. Russian: allow +40% string length, test with the longest name ("Population & skills" -> RU).

---

## 4. Data contract from progression

Already merged (`c9e9ec6`, `Experience/WorkerExperience.cs`, `ProgressionRules.cs`, `Workers/WorkerStats.cs`). Note: the earlier draft `props/progression/INTERFACE.md` (a `Mastery` enum, `GeneralLevel(Labor)` returning 1..10, `BestMastery`) does **not** match what was merged; code against the table below.

| Need | Exists now | Where |
|---|---|---|
| General level of a unit | `GeneralLevel(Labor)`, `GeneralLevel(WorkerStats)` | `WorkerExperience.cs:64-72` |
| Level bar | `Progress(xp)` = `ProgressionRules.LevelProgress` | `:41-44`, `ProgressionRules.cs:62` |
| Stats of a unit | `StatsOf(labor)`, `WorkerStats.Peek(state)`, `.Mastery[10]`, `.Talent` (profession+1, 0 none), `.WorkXp`, `.CombatXp` | `WorkerExperience.cs:46-49`; `WorkerStats.cs` |
| Tier of a slot | `Mastery(labor, slot)`, `TierOf(stats, slot)` (0 Novice..3 Grandmaster) | `:83-101` |
| Tier names, slot names | `ProgressionRules.TierName(t)`, `NameOf(slot)`; slots 0..7 work, 8 Melee, 9 Archery | `ProgressionRules.cs:10-38` |
| Best slot + progress to next tier | `Best(stats, out progress)` (most points; -1 if none) | `:109-129` |
| Bonus of a tier | `MasteryBonus`, `TierBonus` (configurable) | `:89-106`; `ProgressionSettings.cs:33-42` |
| Name-tag text | `LevelSuffix(labor)` | `:132-147` |
| Change notification | `WorkerStats.Changed` event (each peer), `RaiseChanged` after network read | `WorkerStats.cs`; `ProgressionData.cs:56` |
| All own units | `UIGameObserver.bricktrons.CheckCreation()` (set), `CheckSelection()` | `CallToArmsPanel.cs:219-231,338-344` |
| Persistence / sync | save + network (`ProgressionSave`, `ProgressionNetwork`) | `ProgressionData.cs:23-64` |

**Missing / wanted (small, pure-logic additions):**
1. `PersonSnapshot WorkerExperience.Snapshot(Labor)` filling one struct (level, progress, `Tier[10]`, `Best`, `BestTier`, `BestCombat`, `BestCombatTier`, `Talent`) so UI code does not re-loop slots three times per unit (`Best` is called separately in tooltip, panel, name tag).
2. `BestCombat(stats)` = higher of Melee/Archery tier and slot (no accessor today).
3. Absolute "points to next tier" and "points in slot" (rules has `PointsForTier`; UI wants "145 / 250").
4. `TalentSlot(stats)` (-1 if none) to avoid `Talent - 1` arithmetic in UI.
5. A filter for "own team only": `WorkerStats.Entries` holds every unit with stats (enemies, allies); use the observer set, and `faction.IsSame` as `DevTools/Endpoints/GameEndpoints.cs:113-117` does [NV that `bricktrons` is already own-only].
6. A localizable name table for tiers and slots (strings are English literals: `ProgressionRules.cs:28-30`).
7. `Practising` is host-only and unsaved; clients cannot show "currently practising"; UI must use the Occupation text.
All reads are main-thread only; `WorkerStats.Peek` may return null for units with no XP: treat as level 1, all Novice.

---

## 5. Acceptance criteria

Screenshots: 1920x1080 and 2560x1440 (`POST /api/screenshot?maxWidth=1280`, `GET /api/ui/rect` numbers attached), one set with the Russian setting once available.

| Item | Done when |
|---|---|
| Main menu | After PLAY, exactly one header (PLAY or none) above the real rows; no non-interactive duplicate of a clickable row; `Left: Main/Play/Multiplayer` all fine at both resolutions; 2x2 test result recorded. |
| (a) Tooltip | Hover own bricktron 0.25 s: card with name, level, best profession+tier, combat tier, job; never off-screen; hidden over UI, while dragging, and for non-own units; no per-frame allocations (profile 100 units hovering moved across them); Novice shown. |
| (b) Panel | Opens from a left-bar button; lists up to 40 rows sorted level/tier/name; click selects the unit; closes with X; Left-group behaviour as the other left panels; 87 units: no overlap with POPULATION widget; updates within 0.25 s of a level-up. |
| (c) People view | Opens/closes; 100 units: scroll smooth (frame time delta under 1 ms while open in a profile), sort by any column, filter by text/profession/tier works, click selects; tree grouping collapses; matches name-tag values for the same unit; closed = zero cost. |
| (d) Lobby | Host lobby at both resolutions: no overlap with the game's lobby column or buttons; all three sections visible via scroll at 1080p; host changes propagate, client sees read-only; drawer position follows the game's rect after resize. |
| (e) Scale | 1440p Auto: sidebar width 340-362 px (272 x 1.25-1.33), text readable, same proportions as 1080p; 4K = 2x; `[Ui] Scale=1.0` restores old look; no overlap with the game's POPULATION widget (or documented). |
| (f) Style | One accent colour in all mod windows; no `UiKit.Yellow` use left except through alias; screenshot diff shows consistent fonts/radii in Call to Arms, Settings, lobby drawer. |

## 6. Risks

| Risk | Mitigation |
|---|---|
| Picker does not report bricktrons as hits (a) | probe first; fall back to screen-space nearest unit from the observer set. |
| Scaling the mod only while the game stays 1x causes neighbour collisions (H5) | offsets derived from scaled values; later `GuiScale` feature. |
| `CsMainMenu` rewrite touches game scene objects (title) | prefer switching it off; in-place restyle, never alpha-hide sources. |
| Virtualized list bugs (scroll position, pooled rows keep old click targets) | rows bind by index; click handlers read the current row model, not a captured unit. |
| 100 units x 4 Hz allocations | snapshot struct arrays reused; sort only on dirty. |
| Host-only fields on clients | use synced `Mastery`/`Talent` only; job from `Occupation`. |
| `ReloadOnOpen` lobby recreates panels | overlay drawer, not inside `LobbyMenu` panels. |
| Multiplayer: UI must not change simulation | all of this is read-only on stats; no sync data added. |

## 7. Open questions (owner)

1. `CsMainMenu`: what do you want from the C# title skin? If nothing specific, switch it off by default (recommendation).
2. Scale: is Auto (1.25 at 1440p) right, or do you prefer exactly 1.33 (pixel-identical proportions to 1080p)? Do you want the game's own widgets scaled too (needs the donor patch)?
3. Tooltip: also show other players' units and enemies (level only)? Recommendation: own team only in v1.
4. People view: key to open it (needs a free Rewired action) or buttons only? Recommendation: buttons first.
5. Is the lobby drawer acceptable as a button-opened panel instead of always-visible rows? (Recommendation: yes.)
6. Russian: is the language in the game's list [NV], and should the mod follow the game language (`Auto`)?

## 8. Not verified (summary)

Picker hit on units; game lobby/title canvas scale and rects; whether `bricktrons` is own-team only; `UIGameSelector.Select` on a unit; camera-focus API; Cyrillic in `ProximaNovaRegular`; `CanvasScalerDriver` type; exact cause of the duplicate headers (ranked, not proven); height estimates in H3; whether `CsMainMenu` shows the bug on its own without `ContinueButtonPatch`.
