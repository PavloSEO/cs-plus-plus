# Spec: furnace fuel choice

Status: proposed. Not built.

## Problem

The `Metallurgy` feature (`CastleStoryPlus/Metallurgy/CoalFuel.cs`) makes the furnace burn coal before orange crystal,
always. A player who wants to keep coal for steel (the forge makes steel from iron and coal; the steel tier of the
smithy and armoury upgrades costs steel) has no control. The only workarounds today are indirect: a quarry limit of 0
for coal, or a coal stockpile outside the furnace's fetch range. Players with a large orange crystal stock (a common
case in mid game) burn the coal they need for steel.

## Behaviour today (for reference)

| Step | Where | What |
|---|---|---|
| Fuel search | `CoalFuelFindPatch` (prefix on `CraftingStation.CanFetch`) | records whether the worker can find coal |
| What to fetch | `CoalFuelFetchPatch` (`StuffToFetch`) | coal when found, else orange crystal |
| Burn order | `CoalFuelBurnPatch` | coal held by the furnace burns before crystal |
| Menu slot | `ShownFuel` (C# menu), Lua patch on `LUI/Menus/GameMenu.lua` | shows coal when coal will burn |

## Proposal

A per-furnace fuel mode: **Auto** (today's behaviour, coal first), **Coal only**, **Crystal only**.

- Stored per station, keyed like other per-workshop settings (see `WorkshopPriority` and `WorkshopFetchRange` for the
  pattern: a C# menu row at the bottom of the workshop window, saved with the world, host decides in multiplayer).
- `Crystal only`: `CoalFuelFindPatch` reports "no coal" and `CoalFuelBurnPatch` skips coal; coal already inside is
  carried out like the charcoal surplus (`CoalFuel.Reserve` logic) so it is not stranded.
- `Coal only`: the fetch never falls back to crystal; the workshop waits for coal (shows the coal slot, and the
  existing "Waiting for" list names coal).
- Default for new furnaces: a config value `[Metallurgy] DefaultFuel = Auto | Coal | Crystal`.
- Pure logic in `Metallurgy/Logic/FuelRules.cs` (mode + stock → what to fetch, what to burn), unit tests.

## Multiplayer

The mode is part of the station's state: host writes, clients read. Reuse the message and save path of the existing
per-workshop settings; no new net message if `WorkshopPriority`'s channel can carry one more byte (to check).

## Acceptance

1. Furnace on iron with mode Crystal only, coal in stock: no coal is fetched or burnt (`GET /api/storage` coal count
   unchanged after 5 recipes at x20).
2. Coal only, no coal in stock: the furnace waits; adding coal (`POST /api/cheat/items?key=Coal`) resumes it.
3. Auto: identical to today (regression check).
4. Save/load keeps the mode; a client sees the host's mode.

## Open questions

- One global switch instead of per furnace? Per furnace is more useful (one furnace for glass on crystal, one for
  iron on coal) but needs menu space. Recommendation: per furnace.
