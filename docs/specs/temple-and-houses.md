# Spec: temple and houses (two small buildings in the spirit of Age of Empires)

Status: proposed. Not built. Research only (code read, nothing run, no build, the game was never touched).
Everything marked **not verified** comes from code reading and needs a live check (section 7).

Path abbreviations:
- `FORK` = `CastleStoryPlus/` in this repository.
- `VAN` = a local decompile of the vanilla game's Assembly-CSharp-firstpass (not in this repository);
  `VAN FireflyNest.cs`, `VAN GeneralRules.cs` etc.
- `DOC` = `docs/CustomBuildings.md` (the guide this spec follows).

## 1. Idea

| Building | Player does | Effect |
|---|---|---|
| **Temple** | assigns up to 4 bricktrons to pray | each praying bricktron adds crystal energy to the home crystal, so the next bricktron arrives sooner; a praying bricktron does not work; diminishing returns; never past the population cap |
| **House** | builds houses, nothing else | the housed share of the population works a little faster (up to +10% at 100% housed); no assignment, no per-unit homes |

Both are optional, small, and behind their own switches. Neither changes the population cap.

## 2. What the game and the mod do today

### 2.1 Population and energy (the temple's hook)

| Fact | Where |
|---|---|
| The home crystal is a `FireflyNest` with `isHome`; its stock of energy is **unnamed fireflies in its recepteur**, each carrying `pureEnergy` | `VAN FireflyNest.cs:134-150, 410-423` (`GetAvailablePurifiedEnergy` sums `Firefly.pureEnergy`) |
| Passive brewing: every `brewDuration` (default 1 s) one raw blue crystal appears in the nest, `fireflyFilling` (100) of them become one firefly with `pureEnergy = fireflyFilling`. So the base rate is **1 energy per second** | `FireflyNest.cs:92-111`, fields `:140-150` |
| The brew stops when `GetActiveOrSpawnableCharacterCount() < bricktronCap` is false | `FireflyNest.cs:87-90` (`Brewery.CanBrew`) |
| Mod: brewed fireflies carry x1.3 (`[Economy] EnergyMultiplier`) | `FORK Economy/EnergyPatch.cs:14-26` |
| Mod: Firefly Lore research adds a further share; Crystal Attunement lowers the cost | `FORK Upgrades/ResearchEffects.cs:143-160` (`FireflyLorePatch`), `:130-141` |
| Cost of the next bricktron: `100 + 60 * max(n - 6, 0)` energy, n = units + spawnable | `VAN GeneralRules.cs:535-538`, defaults `:64,68,72` |
| A bricktron appears when the nest holds that much: named fireflies are made while `existing < cap`, the player (or `AutoSpawn`) then turns one into a bricktron | `FireflyNest.cs:638-655` (`SpawnNamedFireflies`), `FORK Workers/AutoSpawn.cs:51-61` |
| Unnamed fireflies in the nest are merged now and then (`CheckEnergyCombine`, every 100 ticks) | `FireflyNest.cs:580-597` |
| `Firefly.pureEnergy` is a `[SyncVar]` with a public setter; the mod already writes to it | `VAN Firefly.cs:77-78, 151-160`; `EnergyPatch.cs:24` |
| The cap is one field, `GeneralRules._bricktronCap` (15 by default). The mod raises its base (lobby setting) and the Housing **research** adds to it where it is read | `VAN GeneralRules.cs:46, 182-193`; `FORK Horde/PopulationCap.cs:15-49`; `FORK Upgrades/ResearchEffects.cs:60-90` (`HousingSpawnPatch` swaps the getter for `ResearchEffects.Cap(faction)`) |
| The nest's faction: `HomeCrystal.Of(faction)` | `FORK Core/HomeCrystal.cs:9-19` |

Passive timings at x1.3 (78 energy per minute): the 6th bricktron (100) takes 1.3 min, the 10th (340) 4.4 min, the 15th (640) 8.2 min.

**Where the temple adds energy.** On the host, to an unnamed firefly in `nest.mainRecepteur` (`pureEnergy += n`, synced by UNet), or, if the nest has none,
a new one through `CreateUnnamedFirefly` (private, `FireflyNest.cs:674-679`; reach it with `AccessTools`). Do not touch the brew or its multiplier:
the temple's energy stays a separate, visible number. The cap check is the brew's own: `nest.GetActiveOrSpawnableCharacterCount() < ResearchEffects.Cap(faction)`
(the same test as `CanBrew`, so research and the lobby cap apply), plus `faction.usesFireflies`.

### 2.2 How the mod adds a building (the recipe both buildings follow)

| Step | Where |
|---|---|
| Two templates, `Blueprints/<Name>` and `ObjetsDynamiques/<Name>`, cloned from the closest game building, resized, new model, new cost, mapped to each other | `DOC` (Checklist, Cloning); `FORK Building/CustomBuilding.cs:24-192` (`Create`), `:384` (`Resize`), `:486` (`ApplyLayout`), `:564` (`AddBlueprintMapping`) |
| A building is declared as one `CustomBuilding(name, width, depth, height) { BuildModel, BuildCost, SetupBuilding, Layout }`; examples: market `FORK Market/MarketBuilding.cs:15-61`, smithy / armoury / research `FORK Upgrades/UpgradeBuildings.cs:33-77` |
| Added to the factories **always**, even with the feature off (saves must load, #185): one `Run(...)` line | `FORK Core/SavedContent.cs:28-36`; audited by `CastleStoryPlus.Tests/SavedContentAuditTests.cs` |
| Build menu entry: `GameUi.BuildCatalog.AddStructure(...)` (the C# menu) and a Lua patch of `LUI/Meta/Meta_Structure.lua` | `FORK Upgrades/UpgradeBuildings.cs:79-89`, `FORK GameUi/BuildCatalog.cs:173` |
| Station: `CustomBuilding.ReplaceStation<T>(go)`, then `PointSiblingsAtSelf`; hidden from the game's Lua crafting menu | `CustomBuilding.cs:276-297`; `FORK Upgrades/UpgradeStation.cs:13-40`; `UpgradeBuildings.cs:128-141` |
| Walk-in layout: `#` wall, `.` floor, `A` worker stands to deliver or fetch, `O` worker stands to work | `CustomBuilding.cs:72-76`; e.g. `Layout = {"####","#O#A","AAA#"}` at `UpgradeBuildings.cs:76` |
| Models: boxes with surfaces (`WoodLight, Stone, Roof, Awning, Metal`, textures from `tools/make_market_textures.py`), one mesh per material | `FORK Building/BoxModel.cs:34-48`, `FORK Market/MarketModel.cs:16`, `FORK Upgrades/ResearchModel.cs:16`; recolouring of existing textures `FORK UI/TextureRecolour.cs` |
| Per-building settings, saved and synced: an extra JSON property on the building's `CraftingState`, a UNet dirty bit, a client-to-host command registered with `NetworkBehaviour.RegisterCommandDelegate(typeof(UNetProjectCmd), hash, ...)` | `FORK Economy/WorkshopPriority.cs:9-60, 242-300` (no new message id needed; mod ids 200-216 are all used, `FORK Multiplayer/ModMessages.cs:16-22`) |
| Per-bricktron settings, saved and synced: extra properties on `CharacterState` and appended network data | `FORK Workers/WorkerStats.cs`, `WorkerStatsSave.cs:32-`, `WorkerStatsNetwork.cs:17-`; example with a position: soldier posts (`HasPost, PostX/Y/Z`, `FORK Army/SoldierPosts.cs:34-48`) |
| UI: a window for the selected building in the C# menu (`FORK GameUi/GameMenuModel.cs`, `UI` project `GameUi/StationWindow.cs, MarketWindow.cs, UpgradeWindow.cs`) or an own canvas (`FORK UI/UiKit.cs`, `Upgrades/UpgradePanel.cs`) |

### 2.3 How a building gets workers

- A workshop has **one** operator: `CraftingStation.MaximumCrewSize => 1`, `CrewCount()` is 0 or 1 (`VAN CraftingStation.cs:251, 559-561`; `IOperable` has `Hire/Fire/CrewCount`, `VAN IOperable.cs`).
  There is no per-building crew of 4 in the game. The only crews of several are **projects** (tasks): `TaskCrewSize` (up to 31), `WorkLimit` (`FORK WorkerAI/TaskCrewSize.cs`, `WorkLimit.cs`).
- The mod's nearest precedent for "the player puts N bricktrons somewhere and they stay": soldier posts (a saved position per unit, a move order sent to it, `FORK Army/SoldierPosts.cs:102`
  `CallCmdAddMoveToGoal`) and the wait after a move order (`FORK WorkerAI/HoldAfterOrder.cs`, `Logic/HoldRules.cs:7-60`, `MoveHoldSeconds` default 60 s).
- Autonomy decides who looks for work: `LockedToOperable`, `FreeAgent` do; `InstinctOnly`, `WaitForOrders`, `HoldingPosition` do not (`VAN AutonomyStatus.cs`, `docs/specs/worker-distribution.md` 1.1).

Decision: the temple does **not** try to make four operators out of a one-operator station. Prayers are a mod list of bricktrons, kept on the bricktrons (like a post) and counted per temple.

### 2.4 How work speed is modified today

| Layer | Where |
|---|---|
| Work speed = the animation speed while working (the hits come with the animation): set at the start of work, reset at its end | `FORK Experience/ExperiencePatches.cs:147-178` (`Locomotion4.DoWork` / `StopWork` postfixes) |
| `WorkerExperience.WorkSpeedFactor(labor)` = general level bonus (x1 per level above 1, `GeneralBonusPerLevel` 0.01) x profession tier (+10 / 15 / 20%) | `FORK Experience/WorkerExperience.cs:286-311` |
| Work Methods research (+x%) is set after, at `Priority.Last`, from the same parts so nothing is multiplied twice | `FORK Upgrades/ResearchEffects.cs:176-210` (`WorkMethodsStartPatch` / `StopPatch`) |
| The giant bricktron factor | `GiantBricktron.SpeedFactor` (used in both) |
| Vanilla: only `Profession.JobSpeedBonus` (+1 for a builder job, an integer) and unit level for walking / attacks | `VAN Profession.cs:91-110, 170` |

There is no mood, happiness or housing in the vanilla code (searched the decompiled AI, Profession, Labor, Firefly). So "housed" is a new mod number.
Hook for the housing bonus: one more factor in `WorkSpeedFactor` and in `WorkMethodsStartPatch`; with `Experience` off and `Upgrades` off nothing
runs, so a third small postfix at `Priority.Last` covers that case. Better: one function `WorkSpeed.Extra(labor)` that all three call (see 5.4).

## 3. Temple

### 3.1 Building

| Item | Value |
|---|---|
| Key | `Temple` (factory key, never renamed after release); build menu label "Temple"; crafting group 3, after the research station |
| Size | 4 x 4 blocks, 5 high (even width: corner-snapping fitter, as the market) |
| Clone source | the vanilla **Altar** (a `CraftingStation` with `AltarEffects`, `VAN Altar.cs`; menu entry `project_Altar`, `FORK GameUi/BuildCatalog.cs:126`); **not verified**: the exact factory key of the altar building (log the source cells like the guide says) |
| Station | `TempleStation : CraftingStation` via `ReplaceStation`, hidden from the crafting menu like `UpgradeStation`; it only gives the building its icon, window and pie menu tag |
| Cost | 14 stone blocks, 8 planks, 2 glass (about the research station: 10 / 6 / 2 glass, `UpgradeBuildings.cs:67-72`) |
| Layout | `{"####","#AA#","#AA#","A..A"}`: the four `A` cells inside are the **prayer spots**; entrance at the front |
| Model (no new art) | built with `BoxModel` surfaces: a stone plinth and four pillars (`Stone`), a shingle roof (`Roof`, recoloured pale by `TextureRecolour`), the Altar's own mesh kept as the centrepiece (`KeepChildren`) |
| Glow | `AltarEffects.StarWork/EndWork` (the altar's own light) while at least one bricktron prays; **not verified** that it can be driven without a recipe |
| Count | no limit; a second temple has its own 4 slots, the diminishing curve is per faction (3.3) so spam does not pay |

### 3.2 Assigning prayers

- A window for the selected temple (C# menu, the pattern of the research station window): four slots with the bricktron's face and name, "Assign selected" (fills free slots from the player's selected
  bricktrons, as right-click "put on a task" does) and "x" per slot; below, "+X energy per minute" and the reason when it is idle ("at the population limit", "no home crystal").
- A bricktron prays in one temple only; assigning it again moves it. A bricktron that is a soldier on call (call to arms, `FORK Army/CallToArms.cs`) is released.
- Stored on the unit: new `WorkerStats` fields `HasTemple`, `TempleX/Y/Z` (hundredths of a block, the temple's anchor, as `PostX/Y/Z`), saved as `CharacterState` properties and appended to its network data (`WorkerStatsSave.cs:32`, `WorkerStatsNetwork.cs:17`). The temple's list is derived (units whose anchor equals the temple's), so a save is consistent with no second list.
- Client to host: one UNet command (`SetTemple(unit, temple or none)`), validated by the host (the unit is the sender's, the temple has a free slot). Hash next to the other mod command hashes; no new message id.

### 3.3 Mechanics (host only)

A **devout** bricktron is one with a temple link. Every 1 s a host tick (a `MonoBehaviour` on `Plugin.Root` like `AutoSpawn`) does, per faction:

1. `active = nest != null && faction.usesFireflies && nest.GetActiveOrSpawnableCharacterCount() < Cap(faction)`.
2. If `active`: each devout bricktron that is idle (not fighting, not in a player order, hands empty or after it stored the load) gets a move order to its prayer spot and is **held** there:
   a new `HoldRules.Kind.Pray`, `Until = +infinity` while `active` (`HoldRules.cs:Until`). Held means no task search (`HoldAfterOrder.IsHeld`), so it does not work.
3. If not `active` (at the cap, or no crystal): the hold ends and the devout bricktrons go back to work; the assignment stays and they return by themselves when the population drops below the cap
   (a dead bricktron, a lower cap). No micromanagement at the cap.
4. Energy: `k` = number of bricktrons actually standing on their spots (within 1.5 blocks). Per second the faction gets
   `E = PerPrayerPerSecond * (1 - Falloff^k) / (1 - Falloff)` energy, accumulated as a float and added in whole units (a firefly's `pureEnergy += whole`).

Numbers (config, 3.5):

| Prayers k | energy / min | of the passive 78/min (x1.3) |
|---|---|---|
| 1 | 12.0 | +15% |
| 2 | 21.6 | +28% |
| 3 | 29.3 | +38% |
| 4 | 35.4 | +45% |

(`PerPrayerPerMinute = 12`, `Falloff = 0.8`.) With the 10th bricktron costing 340 energy that is 4.4 min passive and about 3.0 min with 4 prayers; the 15th (640) 8.2 against 5.6 min. The price is four idle bricktrons
(40% of a 10-person colony): worth it while the colony is small and the next bricktron is expensive in time, not worth it late. That is the intended trade, not a free bonus.

Never past the cap: the same condition as the brew (`CanBrew`, `FireflyNest.cs:87-90`) is the only gate, and the added energy goes into the same nest, so `SpawnNamedFireflies` still refuses at the cap (`:640-641`).
Energy already stored when the cap is reached is not removed (the brew does the same). The temple's energy is not multiplied by `EnergyMultiplier` or Firefly Lore (they act when a firefly is brewed).

### 3.4 Rules in a pure class

`Temple/Logic/TempleRules.cs` (no game types; NUnit tests in `CastleStoryPlus.UnitTests/Temple/`): `Energy(k, perPrayer, falloff)`, `Whole(ref carry, add)` (fractions kept), `Active(count, cap, usesFireflies, hasNest)`,
`SlotsFree(assigned, max)`. Tests: the table above, falloff 0 and 1, `k = 0`, carry over many ticks adds up, at `count == cap` nothing, `k > max` clamps.

## 4. Houses

### 4.1 Building

| Item | Value |
|---|---|
| Key | `House` |
| Size | 2 x 2 blocks, 3 high (corner-snapping; small enough to put between other buildings) |
| Clone source | the workbench (same as the market) or the pallet; a house is walk-in-less: no `A` / `O` cells needed, one `A` cell at the door so it can be built and repaired |
| Cost | 4 planks, 2 stone blocks, 1 fabric |
| Model | `BoxModel` wood walls, a `Roof` gable, a door; the same surfaces as the market with the `WoodLight` tint, so the set looks like one village |
| Capacity | 3 bricktrons (`[Housing] HouseCapacity`); stored as a constant on the building, not on the units |
| Station | none needed; clone keeps the workbench station for the pie menu, hidden the same way; **not verified**: a house with the workbench station left in the menu would show a crafting window, so use a trivial `HouseStation` that does nothing |

### 4.2 The bonus

Per faction, on every peer (both inputs are already synced by the game: the buildings exist everywhere and `faction.UnitCount` is synced):

```
housed = min(population, sum of capacity of finished houses)
share  = housed / max(population, 1)
factor = 1 + MaxWorkSpeedBonus * share          // MaxWorkSpeedBonus 0.10
```

- "Finished" = the building, not the blueprint (`Live<House>`, as `Live<UpgradeStation>`, `UpgradeStation.cs:33`). A house under construction counts nothing; a destroyed one stops counting.
- No assignment: every bricktron of the faction gets the same factor. Population = the faction's bricktrons (units), not fireflies waiting.
- Cached per faction for 1 s, so the hot path (`DoWork` start) is a dictionary read.
- Linear in `share`: 50% housed = +5%. Capacity 3 means 5 houses house the base cap of 15, 10 houses the cap of 30. Houses beyond the population give nothing more.

The factor goes into the work animation speed (2.4), so it speeds up **all** work that uses the animation: building, mining, woodcutting, crafting, hauling at stations. It does not touch walking or combat.
Stacking: general level (up to ~+9%), tier (+20% at most), Work Methods and housing (+10%) multiply; the extreme case is about +60%. If playtests show that is too much, cap the product in `WorkSpeed.Extra` (a config `[Progression] MaxWorkSpeed`).

### 4.3 UI

- Tooltip on the house and on the "idle group" population line: "Housed 11 of 14 (79%): work speed +7.9%". A small icon over each house is not needed.
- The build menu entry has a one-line description; the bonus line appears in the colony info when at least one house exists.

### 4.4 Rules in a pure class

`Housing/Logic/HousingRules.cs`: `Share(population, capacity)`, `Factor(share, max)`. Tests: no houses = 1.0, capacity above population clamps to share 1, zero population does not divide by zero, `max = 0` = 1.0.

## 5. Implementation plan

### 5.1 Files (new folders `Temple/`, `Housing/`)

| File | What |
|---|---|
| `Temple/TempleBuilding.cs`, `TempleModel.cs`, `TempleStation.cs` | `CustomBuilding` (3.1), model, station |
| `Temple/Prayer.cs` | the host tick (3.3), spots from the layout, orders and hold |
| `Temple/TempleOrders.cs` | the UNet command, the client call |
| `Temple/Logic/TempleRules.cs` | 3.4 |
| `Housing/HouseBuilding.cs`, `HouseModel.cs`, `HouseStation.cs` | 4.1 |
| `Housing/HousingBonus.cs`, `Logic/HousingRules.cs` | 4.2 |
| `Workers/WorkerStats.cs`, `WorkerStatsSave.cs`, `WorkerStatsNetwork.cs` | `HasTemple`, `TempleX/Y/Z` |
| `WorkerAI/Logic/HoldRules.cs`, `HoldAfterOrder.cs` | `Kind.Pray` (held while active) |
| `Experience/WorkerExperience.cs`, `Upgrades/ResearchEffects.cs` | call `WorkSpeed.Extra(labor)` |
| `Core/SavedContent.cs` | two `Run(...)` lines (always on) |
| `Core/Features.cs`, `docs/Features.md`, `CHANGELOG.md`, `docs/Configuration.md`, gallery | the switches, table rows, `[ADD]` entries |
| `Editions.targets` | `Temple/**` and `Housing/**` removed in Essentials (as `Market/**`), `Assets/Temple/**` and `Assets/House/**` excluded; `UI` project files too |
| `CastleStoryPlus.UI/GameUi/TempleWindow.cs` | the window (3.2); the house has none |

### 5.2 Feature switches

`Temple` (the building's menu entry, the prayer tick, the window) and `Housing` (the menu entry, the bonus). Both default **on**; the buildings are in the factories either way (SavedContent), so a save with them loads with the
switch off, where a temple does nothing and a house gives nothing (a prayer link on a unit is then ignored and released). The research called Housing (+cap) already exists (`UpgradeLines.cs:94`); the user-facing name of
the new bonus should not repeat the word: "Homes" in the UI text, `Housing` only as the switch name (or `Homes` as the switch, to decide).

### 5.3 Config keys

```
[Temple]
MaxPrayers = 4                 # 1..8, slots per temple
PerPrayerPerMinute = 12.0      # energy per minute of the first prayer
Falloff = 0.8                  # each further prayer in a faction yields this share of the one before (0.5..1)
SpotRadius = 1.5               # blocks, how near its spot a prayer counts
[Housing]
HouseCapacity = 3              # bricktrons per house
MaxWorkSpeedBonus = 0.10       # work speed at 100% housed
```

Every machine must use the same values in multiplayer (as `ProgressionSettings`, `FORK Experience/ProgressionSettings.cs:6-8`); the host's values decide the temple (host only), housing is read on every peer, so add both to the lobby sync (`HordeSync`, id 201) if the host's
values must win.

### 5.4 Order of work (each step ends with a build, unit tests and a commit)

1. `HousingRules` + `TempleRules` and their unit tests (no game).
2. `WorkSpeed.Extra(labor)` in one place; `WorkSpeedFactor` and `WorkMethodsStartPatch` call it (no change in behaviour while it returns 1); a small `Priority.Last` postfix when both other features are off.
3. House: `CustomBuilding`, model, cost, `SavedContent`, build menu, `HousingBonus` with the tooltip. In-game: place, build, check the factor in a log line.
4. Temple building and model without behaviour (build, save, load, switch off and load again).
5. Prayer: `WorkerStats` fields (save and network), the UNet command, the host tick, `Kind.Pray`, then the window.
6. Docs: Features.md, CHANGELOG, Configuration, gallery pictures, `CustomBuildings.md` if a general lesson came out of it.
7. DevTools tests and the arena scenarios (section 6), balance pass.

## 6. Tests

### 6.1 DevTools (in-game, `CastleStoryPlus.DevTools/Tests/`)

| Test | Steps and expected result |
|---|---|
| `TempleBuildTests` | place `Temple` with `/api/blueprints/place`, workers build it; its log lines `Temple: added Blueprints.Temple`, `added ObjetsDynamiques.Temple`, `blueprint cost ...`; it survives save and load; loads with the `Temple` switch off |
| `TemplePrayerTests` | 6 bricktrons, a temple, `SetTemple` for 3 of them: they walk to distinct spots, do not take tasks for 60 s, `pureEnergy` of the nest grows by `Energy(3)` +/- 2 energy per minute; `SetTemple` for a 5th is refused |
| `TempleCapTests` | `bricktronCap` set to the population: no energy added, the devout go back to work within 5 s, below the cap again they return |
| `TempleMultiplayerTests` | (multiplayer check, like `TaskCrew`) a client assigns, the host holds and adds energy, both show the same slots; a client's `SetTemple` for another player's unit is refused |
| `HousingTests` | no houses: animation speed unchanged; 2 houses (capacity 6) with 12 bricktrons: share 0.5, factor 1.05 logged; a house deleted: factor falls within 1 s; blueprint only: no effect |

### 6.2 Arena scenarios (add to `docs/specs/self-play-arena.md`)

| Id | Setup | Score |
|---|---|---|
| A6 Temple | sandbox, 8 bricktrons, a home crystal, no enemies; run to 20 bricktrons at 20x; arms: no temple, 2 prayers, 4 prayers | game minutes to the 15th and 20th bricktron; work done by the others (blocks built per minute) |
| A7 Housing | 20 workers on one quarry plus a build task; houses for 0%, 50%, 100% of them | blocks per minute; the ratio to 0% should be 1.00, 1.05, 1.10 within noise |

The numbers in 3.3 and 4.2 are starting values; keep a change only when A6 and A7 show it beats the run-to-run noise (`docs/Performance.md`).

## 7. Unverified, to check live (small, before building much)

1. The altar's factory key, its source volume and whether `AltarEffects` can be driven by hand.
2. Whether `pureEnergy += n` on a firefly in the nest's recepteur updates the displayed energy on a client at once (SyncVar hook `SyncPurifiedCrystalLevel_Hook`, `VAN Firefly.cs:77`).
3. Whether `Kind.Pray` (an indefinite hold) can be set without the held bricktron being freed by the game's own idle search or `AssignNow` / `HoldAfterOrder` release paths (`HoldAfterOrder.cs:Release`).
4. Whether four bricktrons can stand on four `A` cells of a 4 x 4 walk-in layout and be reached by the route graph (the market and research layouts only use 1 to 2 workers).
5. Animation speed is set at the start of each work cycle: a house finished mid-cycle shows from the next cycle, and the speed reset at `StopWork` must not drop the factor (the Work Methods code solved this at `Priority.Last`).

## 8. Risks

| Risk | Mitigation |
|---|---|
| **Balance:** temple strong early, useless late; houses a flat +10% | numbers in config, A6 / A7; the temple's price is idle bricktrons, the house's is 7 blocks per 3 units; cap the product of work speed factors if needed |
| **Desync:** prayer state differs between peers | the link lives on the unit and rides its own network data; the host alone orders, holds and adds energy; clients only draw the window; housing reads synced inputs only |
| **Interference with worker AI:** a held bricktron blocks a task that needs it (a build waiting for crew) | prayers release when the population is at the cap and on a call to arms; the window shows "prays, does not work"; an optional `[Temple] ReleaseOnAlarm` |
| **Saves:** unit links to a temple that no longer exists (destroyed, switched off) | the link is a position; the tick drops a link with no temple at that anchor (log once) |
| **Performance:** a tick per second per temple, a dictionary read per work start | O(prayers), no per-frame work, no searches; the housing share cached 1 s |
| **Name clash:** the "Housing" research (+cap) and the new "Housing" bonus | different UI names (3.2 / 5.2); the research is unchanged |
| **Exploits:** a temple energy loop with the dead or with 100 temples | falloff is per faction, not per temple; energy only while below the cap and while a nest exists |
| **Art:** no third-party assets | only the mod's own generated textures (`tools/make_market_textures.py`), the game's Altar mesh and recolours of the game's textures |
