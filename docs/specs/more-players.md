# Co-op for 5-8 players with their own colours (issue #11)

## Where it stands

- `MaxPlayers` already lets up to 8 players into a hosted game (`[Multiplayer] MaxPlayers`).
- `SeparateColours` gives each player a faction of their own in co-op Invasion, but the mode has four colours
  (Invasion's `factions.lua`), so a fifth to eighth player shares one.
- The horde's strength per player already has a ceiling: `HordeStrengthRules.MaxEffective` is 6, so 8 players at the
  top settings do not reach 24x. Tested for 5 and 8 players.

## Done (step 1): picking the extra colours

`CastleStoryPlus/Horde/Logic/FactionColourRules.cs`, tested in `CastleStoryPlus.UnitTests/Horde`.

- `ExtraNeeded(players, colours)`: the colours to add, up to 8 in all.
- `PickExtra(taken, candidates, count, minDistance)`: colours from a list in the config, in its order, each at least
  `minDistance` (CIE76 delta E, 25 by default) from the colours taken (the mode's own and the enemy's) and from each
  other. When the list has too few such colours, the farthest of the rest fill in, so there are always enough.
- The default list (`DefaultCandidates`): orange, purple, teal, yellow, pink, brown, cyan, grey. It is a setting, not
  code: `[Multiplayer] ExtraColours`, comma separated `#RRGGBB`.

## To do on the PC (needs the game)

1. Read the mode's faction colours and the enemy's at run time (the faction infos `GameParam` builds from
   `factions.lua`), then add `ExtraNeeded` faction infos with the colours from `PickExtra`. Better Than Castle does the
   same (`BtcColors.cs`, `GameParamGetMaxFactionsPatch.cs`, GPL-3.0): credit it in `CREDITS.md`.
2. The lobby's colour picker and slots for the new factions.
3. Check each new colour on the minimap, the banners, the bricktrons' tint and the crystal.
4. Crystals together (`CrystalRingRules`) with 8 crystals: the ring is wide enough and every crystal is reachable.
5. Save and load a game with 8 colours; a co-op smoke run with 5 and 8 instances.
