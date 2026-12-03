# SpiderHead Addon roadmap

What SpiderHead Addon plans on top of Castle Story Plus. The upstream plans stay in [Roadmap.md](Roadmap.md); this file
is the fork's own list. Each item links to its spec in [specs/](specs/) and to its GitHub issue. Nothing listed as
"proposed" is built.

Ground rules for every item:

- A feature is a `[Feature]` class with a config switch; off means no patches (see [Development.md](Development.md)).
- Pure decision logic goes in `<Area>/Logic/*Rules.cs` with unit tests.
- Multiplayer: the host decides, clients follow; anything random or AI-driven runs on the host.
- Done means verified in the running game (DevTools API, screenshots at 1920x1080 and 2560x1440, log free of errors),
  not only built.

## Status (v0.2.0)

| Area | Built | Verified live |
|---|---|---|
| Branding, separate exe, installer, Setup.exe | yes | yes |
| Horde lobby settings (cap 15–30, crystals together, shared storage, strength) | yes | cap and strength yes; co-op parts no |
| Horde strength (wave budget, health, damage, second front) | yes | yes (single player) |
| Crystals together | yes | no (needs two players) |
| Shared storage and racks between allies | yes | no (needs two players) |
| Two-layer progression (general level, profession and combat mastery) | yes | no |
| Co-op defeat only when the last player crystal falls | yes | loads, not seen in a real defeat |

## Next: playability

| # | Item | Why | Spec | State |
|---|---|---|---|---|
| 1 | Work distribution at scale (50–100 workers) | workers loop on failing goals, idle while work exists, no specialisation | [worker-distribution](specs/worker-distribution.md) | proposed |
| 2 | See your people: hover info, population panel, people tree | progression is invisible; no overview of 30+ workers | [ui-and-people](specs/ui-and-people.md) | proposed |
| 3 | Menus that fit (main menu duplicate labels, lobby panel, 1440p scale) | menus overlap and look patched together | [ui-and-people](specs/ui-and-people.md) | proposed |
| 4 | Co-op Invasion: faction model, own units, crystal respawn | decide one shared faction vs allied factions; a fallen player should come back | [coop-invasion](specs/coop-invasion.md) | partly built |
| 5 | Furnace fuel choice (auto / coal / crystal) | keep coal for steel | [furnace-fuel-choice](specs/furnace-fuel-choice.md) | proposed |
| 6 | Self-play arena: headless games score and tune the worker AI (path search, task choice, walk to a far stockpile or build one) | make workers smart by measurement | [self-play-arena](specs/self-play-arena.md) | proposed |
| 7 | v0.3 quality plan: separate colours in co-op Invasion, settings per mode, native lobby settings, perf gate | feel built in, not bolted on | [v0.3-plan](specs/v0.3-plan.md) | planned |
| 8 | Co-op smoke test without the owner's game: two headless instances host/join and check colours, alliance, crystals, sync before anyone launches | the one-colour co-op bug was found only in a real match | [coop-smoke](specs/coop-smoke.md) | proposed |

## Later

| Item | Notes |
|---|---|
| Smarter raids | waves that probe weak walls, split, retreat when outnumbered; only after measuring how vanilla + CSP raids behave with strength 2–3 |
| Performance at 100+ units | path search limit, graph rebuild budget, fewer allocations in path checks (drafts exist, not built); measure with `/api/benchmark` and `/api/frames/raw` first |
| Population cap leak | `FireflyNest.FeedQueuedFireflies` ignores the cap ([coop-invasion](specs/coop-invasion.md) §5) |
| Visual polish | consistent panel style, readable fonts at 1440p, optional Russian UI text (`[Ui] Language`) |
| Updates from this fork's releases | `UpdateCheck` points at this repo; the Setup.exe build script still hardcodes the version in `tools/setup/setup.cmd` |

## Known issues

- Main menu: after PLAY, three non-clickable labels appear above the real submenu (also in upstream CSP 0.11.2).
- The defeat dialog for clients under `LastCrystalStanding` is not verified.
- Full stockpiles make harvest goals fail in a loop (`NoCorrespondingStorage`); the player gets no clear warning.
