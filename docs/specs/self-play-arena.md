# Spec: self-play arena for smarter workers

Status: proposed. Not built.

## Idea

Make the workers smarter by measurement, not guesswork: run many short games without windows, each with the same
scripted scenario, let the worker AI play them under different settings, score the result, and keep the settings that
score best. The game plays itself; we tune the rules (path search, task choice, storage choice) between runs. This is
parameter search over the mod's own heuristics, not a neural network: the rules stay readable and deterministic
enough for multiplayer (the AI runs on the host only, `MultiBehavior.cs:18-25`).

## What already exists

| Piece | Where |
|---|---|
| Headless players (`-batchmode -nographics`), several at once on their own API ports (27870 and up, never 27860) | `tools/run-game-tests.py --headless --workers N`, [Testing.md](../Testing.md), [DevTools.md](../DevTools.md) |
| Scripted worlds and commands: new world, place blueprints, create harvest/quarry/build projects, set crews and priorities, spawn workers and items, speed up to 20x | DevTools API (`/api/world/new`, `/api/blueprints/place`, `/api/projects/*`, `/api/cheat/*`, `/api/speed`) |
| In-game tests with plots in parallel | `/api/tests/run?parallel=` |
| Measurements | `/api/frames/raw`, `/api/path/stats`, `/api/problems`, `/api/storage`, `/api/bricktrons`, worker trace (`/api/workertrace`, `BepInEx/workertrace.log`) |

## Scenarios (first set)

| Id | Setup | Score |
|---|---|---|
| A1 Far storage | 10 workers, a forest 120 blocks from the only stockpiles, wood in the build menu | logs stored per minute; walking distance per log |
| A2 Full storage | stockpiles nearly full, harvest + build (pallets) projects | time until the pallets are built; failed goals per minute |
| A3 Mixed economy | 30 workers, quarry + forest + workshops + build | resources per minute weighted by need; idle share |
| A4 Crowd | 60 workers on one big build | build blocks per minute; path searches per second; p99 frame time |
| A5 Two allies | two factions, shared storage on, bases 40 and 130 blocks apart | each side's stock growth; cross-map trips |

Each scenario is a script against the API, seeded (`/api/world/new` with a fixed map; the game's `Random` seeding is
to verify), run at 20x for a fixed game time, three repetitions.

## Decisions to tune (parameters)

| Decision | Parameter (config, host) | Now |
|---|---|---|
| Walk to a far stockpile, or build one near the work | `StorageBuildDistance`: when the nearest stockpile with room is farther than this from a busy work area, place and build a stockpile there (option "auto stockpiles", off by default) | not built; the player places stockpiles |
| How far to use an ally's stockpile | `[Horde] SharedStorageRange` | 48 blocks (v0.3 branch) |
| Distance vs priority vs mastery in task choice | weights of the assignment score ([worker-distribution](worker-distribution.md)) | vanilla greedy |
| Retry after a failed goal | backoff seconds per failure kind | none |
| Path search effort | search limit, heuristic weight | CSP defaults |

## Search loop

1. Baseline: all parameters at today's values, every scenario, 3 runs: the reference score.
2. One parameter at a time over a small grid (e.g. 5 values), then a few combined runs around the best.
3. Keep a change only if it improves the weighted score by more than the run-to-run noise (measure the noise first:
   `Performance.md` reports up to 30% spread between frame runs) and costs no more frame time.
4. Results go to `reports/arena/<date>/` as CSV + a short summary; winning values become the defaults.

## Where it runs

On the Windows PC, only when nobody plays: 2 headless players at once on a 16-core / 32 GB machine
(`run-game-tests.py` picks the count from cores and memory). A scenario of 10 game minutes at 20x takes about 30 real
seconds plus loading; a full grid is an overnight job.

## Order

1. Scenario scripts A1-A2 and the scorer, on today's build (no AI changes): baseline.
2. Ship the simple fixes from [worker-distribution](worker-distribution.md) (storage awareness, backoff) and compare.
3. Auto stockpiles (the "build or walk" choice) behind a switch, tuned on A1/A2/A5.
4. The assignment dispatcher in shadow mode, then tuned weights.

## Risks

- Headless players skip rendering; anything that depends on it (some physics drops) may behave differently.
- Over-fitting to five scenarios: keep a held-out scenario and check real play.
- Determinism: if the game's randomness is not seeded, more repetitions are needed.
