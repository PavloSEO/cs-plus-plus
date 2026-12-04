# Spec: HaulMore (a master hauler carries two or three blocks per trip)

Status: proposed. Step 1 (the pure rule `Experience/Logic/HaulRules.cs` and its tests) is done; nothing in the game
uses it yet. Research from the mod's code only: the game's decompile was not at hand, so everything marked
**not verified** needs a look at the game's code or a live check (section 6).

## 1. Idea

| Hauling mastery | Hand items per trip (default) |
|---|---|
| Novice, Apprentice | 1, as today |
| Master | 2 (`[HaulMore] MasterItems`) |
| Grandmaster | 3 (`[HaulMore] GrandmasterItems`) |

"Hand items" are what a bricktron holds in its arms: blocks, logs, planks. What goes in the bag (raw iron, crystals,
coal, ...) keeps its own capacity with the general level's bonus, as today. The feature switch `HaulMore` is **off by
default** until the live checks and the arena (section 6) show it helps.

## 2. What the game and the mod do today

| Fact | Where |
|---|---|
| A bricktron carries what fits its own storage: `labor.recepteur._baseCapacity`, a capacity per resource type (`Description.DicoAdjectif`: type to `Adjectif` with a `quantifiable.valeur`) | `CastleStoryPlus/Experience/ProgressionData.cs:186-245` (`SyncCarry`, `SetCapacity`) |
| The general level already scales that capacity for every resource but tools, on every peer, once a second, and puts the original back when the level changes | same, `SyncCarry`; the bonus is `ProgressionRules.GeneralBonus` (+1% a level, at most +9%) |
| With a capacity of 1 that bonus never adds a second block: `floor(1 * 1.09 + 0.5) = 1` | `HaulRulesTests.TheGeneralBonusAloneNeverAddsASecondBlock` |
| **Precedent:** a giant bricktron gets `Carry` (2.5) times every capacity, so 1 block becomes 3, and "takes that much more per trip" | `CastleStoryPlus/Giant/GiantBricktron.cs:371-405` (`ScaleCarry`); `SyncCarry` leaves giants alone (`stats.Tier > 0`) |
| What goes in the bag is the set `Apparence.BagStuff` / `Apparence.BagKeys`; everything else is carried in the hands | `CastleStoryPlus/Metallurgy/Metallurgy.cs:232-241` (`GoesInBag`) |
| The hauling mastery exists: slot `ProgressionRules.Hauling` (7), points from harvest, clean-up, litter and store/pick-up instructions; tier from `WorkerExperience.TierOf(stats, ProgressionRules.Hauling)` | `Experience/Logic/ProgressionRules.cs:17`, `Experience/WorkerExperience.cs:23, 94, 197, 239` |
| Builders already take a full armful for a blueprint and the ones near it and deliver them on one trip | `docs/Features.md` (`BuildJobs`), `WorkerAI/BuildJobsPatch.cs` |

## 3. Design

1. **Capacity, one place.** `SyncCarry` works out each resource's capacity with
   `HaulRules.Capacity(original, inBag, generalBonus, haulTier, masterItems, grandmasterItems)`:
   the general bonus as today, then for hand items at least `HandItems(tier)`. A template capacity above that is never
   lowered; bag resources and tools are not touched; giants keep their own `ScaleCarry`. `SyncCarry` re-runs when the
   hauling tier changes as well as the level (its `Carried` record keeps both).
2. **Nothing new to save or send.** The capacity is derived from `WorkerStats`, which are saved and synced already;
   every peer works it out the same way, as `SyncCarry` does today.
3. **The AI.** No new task: the game fills the storage it has. **Not verified:** that a hand item pick-up, a stockpile
   store and a blueprint delivery each take or give more than one item when the capacity allows it (the giant suggests
   yes). If one of them takes one at a time, patch that one place; `BuildJobs`' armful logic is the model for
   deliveries to several blueprints.
4. **Looks.** **Not verified:** how the game shows a giant holding three blocks. If the extra blocks are not drawn,
   draw them stacked in the arms, else on the back; never invisible (the player must see why a hauler is slow to drop
   its load).
5. **Death and drops.** **Not verified:** that a killed or recalled bricktron drops every item it holds (as for a giant).

## 4. Config

```
[HaulMore]
MasterItems = 2        # hand items per trip at Master (1..4)
GrandmasterItems = 3   # at Grandmaster (1..4, never fewer than MasterItems)
```

Every machine must use the same values in multiplayer, as the other `[Progression]` values.

## 5. Order of work

1. `HaulRules` and its tests. **Done.**
2. Feature `HaulMore` (off) and the two config values; `SyncCarry` calls `HaulRules.Capacity` and tracks the tier.
3. Live checks of section 6; patch the AI or the looks where they fail.
4. Arena A/B, then decide the default.
5. Docs: `docs/Features.md`, `docs/Configuration.md`, `docs/Editions.md` (Out, with `Experience/**`), CHANGELOG.

## 6. Checks (in the game, on the PC)

| Check | How | Pass |
|---|---|---|
| Capacity | DevTools: a bricktron set to Grandmaster hauling (cheat), `GET /api/bricktrons` shows its storage | stone block capacity 3, bag resources unchanged |
| Pick-up and store | a clean-up area with 9 loose stone blocks, one Grandmaster hauler | 3 trips, not 9; all 9 stored |
| Blueprint delivery | 6 stone blueprints side by side, one Grandmaster builder | fewer trips than a Novice; every blueprint built |
| Looks | screenshot of the hauler carrying 3 | three blocks visible |
| Death | kill the hauler carrying 3 | 3 items on the ground |
| Multiplayer | host and client, the hauler of the host's faction | same capacity on both; no desync |
| Arena | A1/A2 at 15 and 30 workers, switch off against on | stored per minute up, no stuck haulers |
