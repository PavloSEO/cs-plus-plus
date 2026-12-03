# Spec: co-op smoke test without the owner's game

Status: built (v0.3, branch feat/coop-smoke): `tools/coop-smoke.py`, the `/api/lobby/*` endpoints and the MCP tools `lobby_state`, `lobby_host`, `lobby_join`, `coop_smoke`; how to run it and what it checks: [DevTools](../DevTools.md#co-op-smoke-test). Not yet run on a live game. Differences from the plan below: `wave` (the first wave's target) is not automated; `population` checks the per-player base limit (the limit is not multiplied by crystals); the soak is real time (multiplayer runs at 1x); the report goes to `reports/coop-smoke-<date>/`.

## Why

On 2026-12-03 two players could not start the co-op they wanted: the co-op Invasion presets force one faction, so
the lobby offered one colour. We found it only by starting a real match. Every change that touches the lobby,
factions, sync or crystals must be checked *before* a person launches the game: "does a two-player game start, and is
it the game we asked for".

## What it does

One command runs two headless instances (`tools/run-game-tests.py --headless`, API ports 27870 and 27871, never
27860) on 127.0.0.1, without windows and without Steam:

1. Instance A hosts a LAN game with a given gamemode and preset (`invasion_coopnormal`, `COOP` conquest, ...) and the
   addon settings to test.
2. Instance B joins by address.
3. Both pick colours as a player would (the API does what the lobby UI does).
4. The host starts the match; the script waits for `GameSession.OnLevelReady` on both.
5. Assertions (each a line in the report, pass/fail with the API value):

| Check | API | Pass |
|---|---|---|
| players have different factions | `GET /api/net` on both | 2 factions, 2 colours |
| one team, allied | `GET /api/net/alliances` | relation allied both ways |
| one crystal per player, together | `GET /api/base` | 2 crystals, distance ≤ ring radius |
| settings synced | `GET /api/features` + Horde settings on B | B equals A |
| population cap | `GET /api/status` | cap = setting × crystals |
| first wave targets any player crystal | `POST /api/cheat/...` wave now, read worker trace / enemy targets | targets include B's crystal |
| no errors | `BepInEx/LogOutput.log` of both | no `Exception`, no "Lua patch … not applied" |
| no desync | 2 min at x10, compare world hash or unit counts | equal |

6. Report to `reports/castle-story/coop-smoke-<date>/` (markdown + both logs), exit code 0/1.

Matrix (nightly or before a release): {invasion coop, conquest COOP, sandbox} × {SeparateColours on/off} ×
{SharedStorage on/off}. One cell takes about 2 minutes.

## Where it runs

Its own game copy: a second, test-only install folder of the addon (built from the same Steam copy by the installer),
so the headless instances never share `BepInEx/config` or saves with the owner's game. With a separate copy it can
run while the owner plays only if CPU allows; default policy: only when the owner allows.

## MCP

The repo already has `CastleStoryPlus.Mcp` (DevTools over MCP). Add tools so an agent can drive the smoke test and
read results in one call each:

| Tool | Does |
|---|---|
| `lobby_host(gamemode, preset, settings)` | host a LAN lobby on an instance |
| `lobby_join(port, address)` | join from another instance |
| `lobby_state()` | players, colours, teams, preset limits (MaxFactions, MaxTeams) |
| `coop_smoke(matrix)` | run the whole check, return the report |
| `instances()` | list running headless instances and ports |

The lobby endpoints are the missing part in DevTools today (it can load worlds and cheat, but not host/join).

## Order

1. DevTools lobby endpoints (host, join, set colour, start) + `lobby_state`.
2. The script for one cell, run against the current build: it must FAIL on today's `invasion_coop` (one colour) —
   that proves it catches the bug — and PASS on conquest COOP.
3. The matrix, the MCP tools, then make it a release gate (v0.3 P6).
