# Shared buildings (allies build together)

Status: step 1 (see) written, not yet tried in a game; steps 2-4 open. Setting `[Horde] SharedBuildings`, lobby group
"Game", off by default.

## The problem

With "Separate colours" (or lobby teams) every player is a faction of their own. Allies then share only what the game
sends to everyone: finished blocks and buildings. Seen in a 3-player co-op Invasion game (rc2):

- The host sees every player's blueprints; the other players do not see the host's (or each other's) blueprints, only
  blocks appearing as they are built.
- Nobody can cancel, deconstruct or prioritise an ally's blueprint or building, or put their own workers on it.

Why: the game sends a blueprint to its own faction only. `Blueprint.OnRebuildObservers` adds the connection of each
user whose `faction == blueprint.faction`; the host is the server, so it has every object anyway. Task beacons do the
same (`BeaconDriver.OnRebuildObservers`: own faction, the neutral one, or `SpawnOnAllClients`). The input side checks
ownership in a few places (`Voxel` returns a blueprint only when `volume.Faction == User.LocalUser.faction`,
`IdleProject`, `LandscapeController`, `QuarryController`, `StateRenderer.ProgressOverride`: `faction.IsOwnedByMe`).

## What the setting does

On, for players that are allied (`Affiliation.IsAllied`, not AI, not spectators; the opt-out list of shared storage
does not apply here):

1. **See:** an ally's blueprints, deconstruction marks and task beacons reach every allied player, drawn as the game
   draws one's own (state colours, progress).
2. **Build together:** a worker of any allied player can take a build or deconstruct task of an ally's blueprint, with
   the materials shared storage allows (so the two settings are meant to be on together; the lobby says so).
3. **Manage:** a player can select an ally's blueprint, building or workshop and use its orders: cancel, deconstruct,
   priority, pause, recipes of a workshop (a furnace, for example).
4. **Not shared:** crystals (each player keeps their own home crystal, population and energy), bricktrons and their
   orders, soldiers, research. A crystal cannot be deconstructed by an ally.

The host decides (server side) and validates every order; a client only asks. Off: nothing changes.

## Steps

1. **Visibility** (done in `Horde/SharedBuildings.cs`): a postfix on `Blueprint.OnRebuildObservers` adds the
   connections of allied users, one on `BuildGoalProvider.ToggleMaterialVisibility` draws an ally's blueprint like one's
   own. The setting goes in the shared storage field's second bit (`HordeRules.Pack`) and the world save. The setting is
   chosen in the lobby, before any blueprint exists, so no rebuild of observers is needed. Task beacons (flags) are not
   shared yet (`BeaconDriver.OnRebuildObservers`, and `Showing` checks `IsOwnedByMe`). Check: a client sees the host's
   blueprint and its progress; 3 players.
2. **Working on an ally's blueprint:** find where a worker's build search filters by faction (`BuildGoalProvider`,
   `Project`) and allow allied blueprints the same way `SharedStorage.Nearest` allows allied stockpiles.
3. **Orders on ally's objects:** client-side ownership checks (`Voxel`, selection, the context wheel) accept allied
   objects; the order goes to the host, which applies it as the owner's. Crystals excluded.
4. **Sync and lobby** (done with step 1): a lobby row (shared storage's icon for now), `HordeSync`, the world save; tests
   in `CastleStoryPlus.UnitTests/Horde/SharedBuildingRulesTests.cs`. Open: a co-op smoke check "ally blueprint seen".

Step 2 is where a worker of one faction enters another faction's project: `Project.lua_AssignLabor` refuses a worker of
another faction ("incompatible faction"), and the goal providers, reservations and the task panel all assume one faction
per project. It needs a live test bed (co-op smoke with three players) before it goes into a game people play.

## Open questions

- Whether a deconstruct order on an ally's finished building needs the ally's consent (a toggle like "don't share my
  storage"), or whether trust between allies is enough. Default: allowed, the host logs who ordered it.
- Workshops: whose queue and output a shared furnace uses (the owner's, as now, is the default).
