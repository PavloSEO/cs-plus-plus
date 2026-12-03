# Spec: co-op Invasion (faction model, crystal respawn, defeat)

Status: partly built. `LastCrystalStanding` (v0.2.0) is built and loads without Lua patch errors; it has not been seen
in a real defeat yet. Everything else here is proposed.

## 1. Which faction model do we play?

The game's co-op Invasion presets (`Info/Lua/Gamemodes/invasion/Presets/invasion_coop*.json`: coopeasy, coopnormal,
coophard, cooplightsout) set `MP_MaxTeams: 1`, `MP_MaxFactions: 1`, `MP_AllowSharingTeam/Faction: true`; the other
invasion presets are single player only (`__PLAYABLECONTEXT: 1`). Confirmed in the lobby on 2026-12-03: the players
cannot pick different colours, everyone is one team and one faction. So `CrystalsTogether`, `SharedStorage` and
`LastCrystalStanding` never apply in the game's own co-op Invasion. Consequences:

| Topic | One shared faction (game preset) | Separate allied factions |
|---|---|---|
| Stockpiles, racks | already shared (`Affiliation.BelongsToMe` is true for all) | needs `SharedStorage` (built in v0.2.0) |
| Crystals | one home crystal (to verify: does each player get one?) | one per team; `CrystalsTogether` puts them in a ring |
| Bricktrons | any player can hire any worker (`Project.CanHire` has no owner check) | each player has their own |
| Population cap | one cap for the faction | per faction |
| Defeat | one crystal, one defeat | `LastCrystalStanding`: lose when the last player crystal falls |

**Proposed feature "Separate teams" (lobby switch, host only):** co-op Invasion presets get `MP_MaxTeams` and
`MP_MaxFactions` raised to the player count when the switch is on (patched where the preset is read; to find: the
preset loader or a Lua/JSON patch), players pick colours, factions are allied (`/api/net/alliances` shows how CSP
sets relations), each player gets a crystal (the invasion script already creates one per faction with an owner,
`invasion.lua:20-29`), and the v0.2.0 horde features take effect.

**Decision needed (owner):** keep the game's one-faction co-op, or play separate allied factions. Recommendation:
measure the first session (which model the lobby actually produced: `GET /api/net` shows factions per player), then
decide. If one faction: add "own units" (below). If separate: the v0.2.0 features apply as built.

## 2. Own units in a shared faction (proposed)

- A bricktron remembers the player who spawned it (server side, when its occupation is first set; idea from
  CommonFront `UnitsPatch.cs:89-147`).
- `Project.CanHire` postfix: a player's project hires only that player's bricktrons, unless the owner allows sharing
  (a lobby switch "share workers").
- Ownership is synced (host decides) and saved.

## 3. Crystal respawn (proposed, owner's idea)

When a player's crystal falls but an ally still stands (`LastCrystalStanding`), the fallen player gets a new crystal
after a delay instead of sitting out the rest of the game.

- Delay: `[Horde] CrystalRespawnSeconds` (default 120; 0 = off), host's value, shown in the lobby.
- Where: the fallen crystal's position if free, else the nearest free spot by `CrystalRingRules` (already used by
  `CrystalsTogether`).
- How: the invasion script creates crystals with `fy_Crystal:New(faction, position)` (`invasion.lua:23`) and sets
  `isFireflyHome`, `doCrystalBrew`, `crystalBrewInterval`, `crystalFillingPerFirefly`; the respawn repeats that on the
  host from `_InvasionTrack` (host only), then reconnects `hk_OnExplosion` to `PlayerLost` on every peer.
- Cost: optional energy or dark crystals penalty (`[Horde] CrystalRespawnCost`, default 0).
- Waves aim at a random crystal of the allied faction (`invasion.lua:180`); a respawned crystal joins that pool.

## 4. Defeat (built in v0.2.0)

`CastleStoryPlus/Invasion/LastCrystalStanding.cs`: `PlayerLost` returns while any player crystal stands; the host's
`_InvasionTrack` starts the defeat when none is left. Open points:

- `_InvasionTrack` runs on the host only (`serverside.lua:32` connects `SlowUpdate`); whether a client sees the defeat
  dialog depends on the game's own sync (`message.lua:221` sets `_isGameOver`). Not verified on a client.
- Test plan: two instances, separate factions, `POST /api/cheat/enemies?count=50&level=10` at one crystal, check
  that the game goes on, then at the other, check that the defeat dialog appears on both.

## 5. Population cap leak (known bug, not fixed)

`FireflyNest.FeedQueuedFireflies` (`FireflyNest.cs:621`, decompiled) spawns queued fireflies into bricktrons without
checking the cap, so the cap can be exceeded by a few units. Fix: prefix that drops the queue when the faction is at
the cap. Low priority.
