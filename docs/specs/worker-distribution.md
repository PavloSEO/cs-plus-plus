# Spec: work distribution with many workers (50-100 bricktrons)

Status: research only (code read, nothing run, nothing built; the game was never touched).
Everything marked **not verified** was derived from code reading and needs a live check (section 1.3).

Path abbreviations used below:
- `FORK` = `CastleStoryPlus/` in this repository (main).
- `VAN` = a local decompile of the vanilla game's Assembly-CSharp-firstpass (not in this repository).
- `DRAFT` = an earlier, unbuilt dispatcher draft (Hungarian solver with Off/Shadow/On modes), kept outside the
  repository; reviewed in section 2.

---

## 1. Current behaviour

### 1.1 How a bricktron picks work today

**Loop.** `Labor.LookForWorkSequence` (`VAN Brix.Game.AI\Labor.cs:535`) -> `CheckProjectForWork` (`:574`) ->
`RefreshAvailableProjects` (`:593-612`) -> `TryWorkInProject` per project until one accepts (`:614-636`). Vanilla period
is 10 ticks; the fork makes it 2 (`FORK WorkerAI\FasterWorkersPatch.cs:25,44`), waits per project 1 tick
(`TaskSearchBudget.cs:54`), and gives all searches a 3 ms/frame goal-scan budget (`TaskSearchBudget.cs`).

**What a worker may ask depends on its autonomy** (`VAN AutonomyStatus.cs`):

| Autonomy | Asks | Who gets it |
|---|---|---|
| `LockedToOperable` | its current project + current operable + Idle (`takeOrdersFromAnyOperable = false`) | a bricktron the player put on a task (crew member) |
| `FreeAgent` | current project + operable + **every** project of the faction sorted by score + Idle | a bricktron on no task; the fork makes it FreeAgent right after an order ends (`HoldAfterOrder.cs`) |
| `InstinctOnly` / `WaitForOrders` / `HoldingPosition` | nothing | fighters, held units |

So "crew assigned by the player" = Locked workers; "autonomy" = FreeAgent workers. Only FreeAgents are ever
re-distributed by the game's own scoring. **A Locked worker never leaves its project on its own**, except through
the fork's `HelpOtherGroupsPatch` (`FORK WorkerAI\HelpOtherGroupsPatch.cs:34`, see H4).

**Project order for a FreeAgent** (`Labor.cs:605-606`, `VAN ProjectPriority.cs:171-229`, `Project.cs:834-861`):
`score = -1*crewSize - 0.5*globalCrewSize + isCurrent(Build 2, others 1) - distance + manualBias`, where
`distance = floor(log2(max(dist*0.05,1)))` (buckets of 20, 40, 80 blocks...), `manualBias` = priority 0/2/4/6/8
(six levels, `FORK PriorityLevels.cs`). Harvest also `+3*hasCleanup`. `bias` has weight 0 for all work projects.
Consequences: one extra crew member = -1 = half a priority step; "stay in my current project" = +1..+2; distance only
in coarse log buckets. Scores are re-evaluated by every worker on every search with live crew counts.

**Within a project** the goal is chosen by `GoalSelector` per project type (Build local-max, Mine/Repair/Tunnel
compare-all, Harvest "good enough in type category", `docs\spec\04` "Выбор цели"). Each goal's `IsMatchFor` rejects
with a reason (`GoalTooCrowded`, `CantReach`, `BagTooFullToDig`, `NoCorrespondingStorage`, ...) into `AIErrorsStore`.
Then `Project.VerifyWorkFor` checks storage for yields and resources for inputs (`VAN Project.cs:706-722, 763-804`),
and `GetPrepareFunction` **hires** the worker at the moment the order is accepted (`Project.cs:1038-1063`).

**CSP layers on top** (all host-only, players' factions only):

| Layer | File | Effect on distribution |
|---|---|---|
| WorkSearchBudget | `FORK Performance\WorkSearchBudget.cs` | at most 4 workers search per fixed tick; the rest wait in a FIFO |
| JobBoard (On by default) | `WorkerAI\JobBoard.cs:345` (ask patch, `Priority.Last`) | per (worker, project) memo "this ask came to nothing", skipped 1-5 s unless goals/crew/bag/routes/stockpiles change; replaces IdleSearchBackoff (`IdleSearchBackoff.cs:36`) |
| TaskPrediction | `TaskPrediction.cs:22` | on task end the worker gets the same area's next task directly; re-runs the real search only every 30 s (`RecheckSeconds`, `:40`) -> **working workers are very sticky** |
| TaskReservation | `TaskReservation.cs:10-18` | reserves chosen exclusive goal 15 s (`:32`) |
| ResourceReservation | `ResourceReservation.cs:10-20` | reserves *items to fetch*; **does not reserve storage room for deliveries** (only `StockpileConsolidation` claims room) |
| UnreachableTasks | `UnreachableTasks.cs:24-45` | unreachable goals go 10 places down the list, 2 min memory |
| StoreEveryYield / StorageCheckCache | `StoreEveryYield.cs:18`, `StorageCheckCache.cs` | dig/harvest/cleanup goals need room for *every* yield (frame-cached) |
| LoadRelief, StuckReset, BricktronRecovery | `LoadRelief.cs`, `StuckReset.cs` | rescue workers that already failed (store-or-drop after 20 s, cancel after 10 s without moving) |
| HelpOtherGroups / AssignedWork | `HelpOtherGroupsPatch.cs`, `AssignedWork.cs:32` | Locked worker helps another group only when own project has **no valid goal at all** |
| TaskCrewSize | `TaskCrewSize.cs` | crew cap 15 (vanilla 8) |
| Progression | `Experience\WorkerExperience.cs:83-95` | `Mastery(labor, slot)` tier 0-3, `MasteryBonus` 0/10/15/20 % **work speed only**; **no assignment code reads it** (grep: only Experience files reference it) |

### 1.2 Hypotheses for the 50-worker degradation

Evidence legend: **C** = code reading (file:line), **O** = owner observation this evening (problems log counts).
None is confirmed live. Rank = my estimate of share in the observed mess.

**H1 - Storage full is invisible to the task search; the failure loop (O: 42x `WorkerFailed (NoCorrespondingStorage)`).** Rank: very high.
Three code facts:
1. `TreeGoal.IsMatchFor` has **no storage check** (`VAN TreeGoal.cs:66-90`: crowded, can chop, bag not full, reachable).
   `HarvestProject.VerifyWorkFor` additionally returns `Node.Empty` whenever tree goals exist, skipping the project-level
   storage verification (`VAN HarvestProject.cs:113-119`). The fork adds no guard (grep `typeof(TreeGoal)` in FORK: only
   stump, reach and priority patches). A full-log economy therefore keeps felling trees.
2. `NatureHarvestGoal` (plants, boulders, minerals - the "harvest goals" of the owner's log) checks `CouldStore` at
   selection (`VAN NatureHarvestGoal.cs:116`) **and again every tick of the work** (`:55,157-172`); when storage fills
   between choosing and working, the task dies with exactly `NoCorrespondingStorage` (`:168-170`).
3. Storage *room* is not reserved for deliveries: with a stockpile holding room for 3 items, 11 workers all pass
   `CanTakeAndStore` (`VAN StorableGoal.cs`, frame-cached by `StorageCheckCache.cs`), walk there and all but three
   fail. Plausible thundering herd on the "last free pallet" (not verified: needs `/api/storage` free-room trace).
After the failure the worker re-searches after 10 ticks (`QuickNextTask`), the memo of JobBoard is keyed on stockpile
epoch (`JobBoard.cs:95,240-250`), so while *any* stockpile changes (50 workers constantly moving goods) the memo is
dropped and the same goal is re-asked: loop.
Live confirm: `GET /api/problems?q=NoCorrespondingStorage` (task names show Tree/NatureHarvest/Dig), `GET /api/storage`
(free room per resource at the same time), `POST /api/workertrace on=true` (rejections and the task node that threw).
Expected signal if true: failures cluster on 1-2 resource keys whose stockpile free room is ~0; failures per minute
drop to ~0 when a new stockpile for that resource is placed. If failures persist with free room > 0, it is the
herd (point 3).

**H2 - Failed pickups and litter: `LitterGoal failed: NullTarget` (O: 36x), `PathFailed (PathExecutionFailed)` on logs.** Rank: high.
`NullTarget` is thrown by the fork's own `PickUpFromFoot` when the item is no longer loose or the bag has no room
(`FORK WorkerAI\AutoCleanup.cs:497`) and by `StockpilePickup.cs:49`; two workers choose the same loose item (the
reservation is taken only once chosen, `Knowledge.ReserveUntil` at `AutoCleanup.cs:487`), or the item was just taken
by the stockpile-store of the previous worker. `PathExecutionFailed` clusters at crowded tree sites and stair cells
(see `Pathfinding\CrowdPathing.cs`, `BlockFootprintRefresh.cs` headers: the fork already fixed several causes, 50
bodies in one spot reproduce them). Logs lying loose after H1 add litter goals that nobody can store (H1 feeds H2).
Live confirm: `/api/problems?q=LitterGoal`, `/api/cleanup?unit=<id>` (why each loose item is skipped), `/api/path/stats?top=10`
(searches per source; look at failed fraction and cost per route). Expected: NullTarget bursts right after storage
changes; PathFailed positions concentrated (compare with `/api/bricktrons` positions).

**H3 - Free-agent project choice thrashes (O: "take a task, then drop it", "walk in circles").** Rank: medium-high.
The score gives one crew member -1 and "current project" only +1/+2 (`ProjectPriority.cs:46-69`), so two projects of
the same priority and similar crew size trade workers as each hire changes the other's score; distance buckets are
log2 (40 blocks = 1 bucket). The fork's TaskPrediction damps this for *working* workers (30 s recheck) but a worker
that fails (H1/H2) becomes a fresh searcher every few seconds, each time with new crew counts. Also nothing carries
cost for switching kind (a bag with logs walks to a quarry: `StoreForeignFirst` first, `TaskFlow.cs:372`).
Live confirm: `workertrace` lines "work search: <project> chosen"; count per worker project changes per 10 minutes.
Expected: many workers change project > 1x per minute with unchanged crew sizes; metric "project changes per worker-hour".

**H4 - Locked crews starve high-priority work (O: build High crew 1/15 while harvests have 9 and 11).** Rank: high, and the one the draft cannot fix.
With 50 bricktrons most are Locked to crews. A Locked worker asks only its own project (`AutonomyStatus` lockedToOperable),
and the fork lets it help elsewhere only when **no goal of its project is valid** (`AssignedWork.HasWork`
`AssignedWork.cs:32-56` counts goals as valid even when none is feasible - storage full, unreachable, reserved).
So a 11-worker harvest crew with a full stockpile stands idle (or fails in the H1 loop) forever instead of lending hands
to the High build. Also a build can have goals nobody can start because the bricks/planks are not in stock
(`VerifyWorkFor` resource check) - crew 1/15 may be "nothing to fetch" and not "nobody came".
Live confirm: `GET /api/projects` (crew, size, goals per project, priority), `GET /api/bricktrons` (activity of crew
members of the starved vs the over-staffed projects), `GET /api/storage?q=` for the build's material.
Expected: workers of the 9- and 11-crews have activity idle/"no storage"; the build's material exists in stock
(otherwise it is a supply problem, not distribution).

**H5 - Idle although tasks exist: asks are skipped or queued, not refused.** Rank: medium.
(a) `WorkSearchBudget` serves 4 searches per tick; 30 idle workers = 8 ticks per full round, a failed ask goes to the
back; with JobBoard memo skipping 1-5 s (`JobBoard.cs:78-80`) a worker whose memo is stale for a *newly appeared*
feasible goal waits up to 5 s (the memo is cleared by goal count change, but not by a goal becoming feasible through
a stockpile change of an unrelated kind: not verified). (b) `GoalSelector` budget 3 ms/frame is shared by all
workers (`TaskSearchBudget.cs:36`): a huge quarry (hundreds of voxels, compare-all) can consume it and starve the
others -> "long thinking before working". (c) At 20x the AI runs at most 2 fixed ticks per frame when fps < 25
(`Features.md` Performance row), so decisions per game second fall ~10x exactly when the owner speeds up.
Live confirm: `GET /api/frames?sort=call` rows `jobboard:` (asks, skipped, no work), `fixed: Labor`, `CSP_WORKSEARCH_LOG=1`
output (searches / put off / most-in-tick) in `BepInEx\LogOutput.log`; per worker "idle seconds" from `BepInEx\idle.log`
(`[Debug] IdleLogSeconds`). Expected: put-off count high and mean time from "became free" to "task started" > 2 s.

**H6 - No notion of "what is worth doing"; every project with goals is a candidate.** Rank: medium.
`HasWorkFor = HasGoals && HasRoomFor` (`VAN Project.cs:701`) is optimistic, so ordering and crew accounting
(`crewSize`, GlobalCrewCount) count workers that are only *walking* or failing. A project with 11 failing workers
looks "full" and repels free agents (crewSize -1 each) from help it would need: a harvest crew failing on H1 pushes
free agents toward the High build, but if those are all Locked (H4) nobody moves. The mismatch between "crew size" and
"productive workers" has no counter anywhere (not even in `/api/projects`, not verified).

**H7 - No specialization.** Rank: low as cause of the mess, high as the owner's wish. Mastery bonus is +10/15/20 %
speed (`ProgressionSettings.cs`: Apprentice 100 pts, x2.5 per tier, 4 pts per task = 25 tasks to Apprentice); nothing
steers a Master Woodcutter toward trees; every re-hire resets the "physical" context (new bag, new walk). Also the
stone-vs-ore distinction the owner wants does not exist in the mastery slots (slot `Mining` covers quarry, dig and
landscape: `WorkerExperience.cs:183-203`).

**H8 - Crowding at a single hotspot.** Rank: unknown. 50 workers on a 1-block-wide stair or one tree cluster; the
fork has `CrowdPathing`, `StuckEscape`, quarry stair work; a 15-worker crew per task (default cap) amplifies it. Not
verified whether `Quarry` with 15 workers loses throughput to crowding; the A/B should include crew caps 8 vs 15.

### 1.3 Confirmation protocol (to run later, lead only, with the game free)

All read-only calls; the order matters (cheapest first). Never run while the owner is playing.
1. `GET /api/problems?count=300`, group by `task name + reason`; baseline for H1/H2.
2. `GET /api/projects?all=false` + `GET /api/bricktrons` -> crew vs activity per project (H4, H6).
3. `GET /api/storage?empty=false&max=200` -> free room per resource and stockpile (H1).
4. `POST /api/workertrace?on=true` for 60 game seconds, then `off`; read `BepInEx\workertrace.log` (costs frame time).
5. `GET /api/frames?sort=call` (jobboard rows), `GET /api/path/stats?top=10&recent=50` (H2, H5).
6. `BepInEx\idle.log` (written by `IdleLog` with reason per refusal) for "idle with tasks present".

---

## 2. Proposed design (phased; each phase ships and is measured alone)

Principles: (1) fix feasibility before optimality: an optimal assignment on false feasibility is worse than greedy
on true feasibility; (2) every phase has `Off | Shadow | On` like JobBoard (counters visible in `/api/frames`); (3)
host only (`NetworkServer.active`, AI factions excluded) - same guard as JobBoard (`JobBoard.cs:98-110`) and
`MultiBehavior.cs:18-25` (behaviour trees only run on the server; clients receive state via SyncVar); (4) no save
format change; per-worker memory is runtime only.

### Phase 0 - Observability (no behaviour change; ~1 day)

* `GET /api/workdist` (DevTools): per project: type, priority level, crew, crew cap, goals, **productive crew**
  (workers whose current task is walking/working, not failing/idle), **feasible goals sampled** (see Phase 1), last 5
  rejection reasons with counts (from `JobBoard.DecisionError`, `JobBoard.cs:222`, already sees every `AIError`);
  per resource key: stockpile free room, loose items, last time room hit 0; per worker: idle seconds, project
  changes in last 10 min, last failure.
* Counters in the performance window (`FrameMonitor.Named`, pattern as `JobBoard.Count`): failed tasks by
  `(result, exception, goal kind)` per minute; the same breakdown surfaced in `/api/problems` as a summary line.
* Metric sampler for the A/B (section 3): `GET /api/workmetrics` returning cumulative counters (resources stored per
  key, tasks done per profession, tasks failed per reason, worker-seconds idle/walking/working, metres walked) so a
  run reads two snapshots instead of sampling `/api/bricktrons` at 5 s.

### Phase 1 - Storage-full awareness and failure backoff (~2-3 days; expected biggest win for H1/H2)

1. **Tree storage guard.** Postfix/prefix on `TreeGoal.IsMatchFor`: if the log key has no `BestRecepteurToStore`,
   `errorDestination.AddDecisionError(NoCorrespondingStorage)` and return false (same pattern as `NatureHarvestGoal.cs:116`).
   Use `StorageCheckCache` for the frame cache. How to get the asset key of a tree's log: not verified (read
   `NatureData` / `TreeRegistry` in `Brix.Game`).
2. **Project-level guard.** Postfix on `HarvestProject.VerifyWorkFor`: do not take the `TreeGoals > 0` shortcut when
   no log storage exists. Cheaper: the JobBoard memo then records the storage thought (`JobBoard.cs:242`) and the ask
   is skipped until stockpile content changes.
3. **Storage-room claims.** Extend `ResourceReservation` to reserve *room* in the chosen stockpile when a worker sets
   out to store (claim = bag amount, expiry = arrival+10 s or task end); `ClosestStorageWithRoomFor` (already patched
   by `PickupSearchOrder.cs:65`, `BaseArea.cs:513`, `SharedStorage.cs:168`) subtracts claims. Removes the herd (H1.3).
4. **"Storage full" signal for the player.** Per resource key, hysteresis: set when free room < 1 bag for 5 s, clear
   when > 2 bags for 10 s. Show on the resource list (red tag), a toast once per 2 min, and on the affected harvest /
   quarry / cleanup task row ("storage full: logs"). Reuse the game's "you need more empty stockpiles" thought
   (`LoadRelief.cs` header). The player action is "build a stockpile / unlock EmptyStockpile"; AI must not pretend.
5. **Failure cooldown per goal and per kind** (new `FailureBackoff`): on `WorkerFailed` with `NoCorrespondingStorage`
   / `NullTarget` / `BagTooFull` the goal gets a cooldown 5 -> 10 -> 20 -> 60 s (reset by success or by a stockpile
   change of that key); on `PathFailed` the existing `UnreachableTasks` mark (2 min) is applied *after the first*
   failure when the failure position is the same twice. A worker that failed 3 times in 60 s on the same project is
   removed from that project's candidates for 30 s (JobBoard memo already supports per (worker, project)).
6. **"Take then drop" guard.** Do not hire at the prediction/selection moment; hire at first productive tick (after
   arrival). Not verified how much of this is possible: `GetPrepareFunction` hires at accept (`Project.cs:1049-1063`).
   Alternative: the worker keeps the hire but `crewSize` for scoring counts only productive crew (`productive crew`
   from Phase 0) via a `Project.PriorityInput` postfix on `crewSize`.

Acceptance: failures per minute in categories H1/H2 down >= 80 % on the storage-full scenario; no new idle workers
(idle % no worse than baseline); `jobboard: skipped` share up, `fixed: Labor` ms/frame no worse.

### Phase 2 - Locked crews must not starve (~2 days; owner's explicit complaint)

* **`HasWork` -> `HasFeasibleWork(project, worker)`** in `HelpOtherGroupsPatch.CanHelpOtherProjects`
  (`HelpOtherGroupsPatch.cs:34`): instead of "any valid goal", require "at least one goal not rejected for this worker
  in the last N s" using JobBoard memo (`JobBoard.WouldSkip(labor, project)`, `JobBoard.cs:126`). A Locked worker whose
  own project has been refusing it for >= 10 s (not 0) may help other groups, as today by priority and returning
  home as soon as home has work (`HomeProjects`, `HelpOtherGroupsPatch.cs:28`). Fixes "11 idle workers on a full
  harvest while the High build has 1".
* **Opt-in understaffing balancer** (`[WorkerAI] CrewBalance` Off/Shadow/On, default Off until A/B): every 5 s, per
  faction, find projects with priority level >= 4 whose productive crew < min(cap, feasible goals) and whose
  materials/goals are feasible (Phase 1 data); take donors only from projects with level <= target-2 or from projects
  with 0 feasible goals; lend workers (reuses `HomeProjects`, so they go home when the home project gets work).
  Never touch workers under `AssignNow`, `DirectTask`, `HoldAfterOrder`, or a player move. Never exceed `crew cap`.
  Surface each lend in the task row tooltip ("2 helpers from Quarry 1"). This is a *soft crew*: the player's crew is
  the baseline, the balancer only lends idle or low-priority hands. Open question Q1.

### Phase 3 - Specialization via mastery (~2-3 days after Phase 2)

* Implement `ISkillMastery`/`SkillMastery.Provider` from DRAFT with a real provider:
  `profession(project)` = Building for Build/Repair project; Mining for Mine/Tunnel/Landscape; Woodcutting when the
  project's goal mix is mostly `TreeGoal`, Hauling for Harvest-cleanup/CleanUp (project-level mapping of
  `WorkerExperience.ProfessionOfGoal`, `WorkerExperience.cs:183-203`; workshop stations by `ProfessionOfStation`
  `:166-181`). Mixed Harvest projects: weight by goal counts (cached per project, 5 s).
* **Affinity = tier + stickiness**, expressed in the game's own currency so it works without the dispatcher:
  `Project.PriorityInput` postfix adds to `manualBias` (weight 1 in all work tables, `ProjectPriority.cs:46-109`)
  `affinity = TierPoints[tier(profession)] + (Practising == profession ? Sticky : 0) + (LastKind == kind ? KindSticky : 0)`.
  Defaults: TierPoints 0 / 0.5 / 1.0 / 1.5, Sticky 1.0, KindSticky 0.5. A priority step is 2 points, so affinity
  **breaks ties within a priority level and mildly biases across 1 step; it never overrides 2+ steps**. `crewSize`
  (-1 per member) keeps balance (without it all Masters would pile into one task).
* `Practising` is saved in `WorkerStats` (`ExperiencePatches.cs:159-175`); `LastKind` (e.g. Mining:stone vs
  Mining:ore, Woodcutting:tree type) is a small runtime dictionary (`Labor -> (slot, resourceKey, time)`) updated in
  `Goal.EndWork` (the same hook XP uses, `docs\spec\04` table row "XP за цель"); decays after 10 min idle. This gives
  the owner's "who chops stone keeps chopping stone" without changing the 10-slot save format.
* Cost: `PriorityInput` is a hot path (per project per searching worker). Cache `(worker, projectKind)` affinity
  per `decisionFrame`/tick; no allocations; never scene lookups (`docs\spec\04` "Горячие пути").
* Specialization must also respect `crew cap`, `Locked` workers (only affects FreeAgent ordering and Phase 2 donor
  choice: prefer lending *non*-specialists of the donor project) and a **rest-of-world escape**: a worker never refuses
  feasible work for a different kind if nothing of its kind is feasible (it just scores lower).
* Mastery speed bonus is only +20 % at the top (Grandmaster), and 25 tasks buy the first tier. Do not expect big gains
  from skill; most of the gain comes from reduced switching and reduced walking (fewer new-context searches).

### Phase 4 - Global assignment (dispatcher) - review of the DRAFT and recommended shape

**What the DRAFT does** (`AssignmentRules.cs`, `JobDispatcher.cs`): every 0.25 s, for free workers (searching at
`TryWorkInProject index==0`, autonomy `TakeOrdersFromAnyOperable`) x project places (min(room, goals, 4)) compute
`gain = (10+bias) * mastery - 0.1*walk - 0.5*queue (+2 if kept 12 s)`; solve exactly by the Hungarian method;
the result is *only an ordering hint*: the given project is moved to the front of the worker's list and the game's
search continues as before. Modes Off/Shadow/On; settings TravelWeight, QueueWeight, KeepSeconds. Not built, tests
not run (`proposal.md` "Не сделано").

**What is good:** correct exact solver with a free column; fallback to vanilla when it does not fit; "ordering hint"
keeps all vanilla/CSP checks (reservations, JobBoard, reach) as a safety net; hysteresis (KeepSeconds + KeepBonus);
Shadow mode; host-only; deterministic tie-break; unit-testable pure logic. Keep all of this.

**Critical gaps (these decide whether it helps at 50 workers):**

| # | Gap | Why it matters | Fix |
|---|---|---|---|
| D1 | Feasibility = `GoalCounts() > 0` and `room > 0` | At H1/H4 the Hungarian happily sends 4 workers to a harvest with a full stockpile; each falls through to vanilla after a failed ask -> same loop, now "optimally" chosen | Feasibility from JobBoard memo (`WouldSkip`) per (worker, project) and Phase 1 storage flags: infeasible cell = excluded; project with 0 feasible places gets 0 columns |
| D2 | Free = `TakeOrdersFromAnyOperable` only | Locked crews (the owner's actual setup: "no idle workers left") are not touched | Phase 2 (lending) feeds the pool; optional "soft crew" mode: Locked workers join the match with a `+LockBonus` for their own project |
| D3 | Cap 24 workers / 64 places (`AssignmentRules.cs` `Fits`) | At 50-100 workers a burst of > 24 free workers makes the whole match fall back to vanilla = exactly the scale where it is needed | Replace Hungarian-over-places by an auction / transportation solve over **areas with convex queue cost** (areas <= ~16), warm-started prices kept between matches; or chunk workers by 24 and carry area prices between chunks |
| D4 | `Walk` = `2*straight line` when no `RouteDistance` field is cached (`JobDispatcher.cs` `Walk`) | A bad distance model is worse than none: the gain differences (0.1/block) are tiny against `2x line` error across cliffs | Use `RouteDistance` only when the field exists; otherwise rank areas by the game's own log2 distance bucket and do not trade distance at all |
| D5 | Gain is area-priority-centric; no cost to switch kind, no carry cost | A worker with a log bag goes to a quarry and must store first (`StoreForeignFirst`, `TaskFlow.cs:372`) | Add `switchCost` (kind change + bag content) and affinity term from Phase 3 |
| D6 | Sees only workers calling `TryWorkInProject` | Workers on TaskPrediction chains (`TaskPrediction.cs`) are invisible for up to 30 s | OK for stickiness; but add "pre-emption" only via Phase 2 balancer, not via the matcher |
| D7 | Time base: `Time.time` 0.25 s and `FrameMonitor` buckets | At 20x speed a match runs about every frame (4x per real second at 1x pace -> 60/s) | Gate by `Time.unscaledTime` (<= 4 matches per real second) and keep game-time hysteresis |
| D8 | `SkillMastery.Provider` has no implementation; the draft progression interface describes a different API (`Mastery` enum, `Tier()`, `MasteryMultiplier()`) than the repo's actual `WorkerExperience.Mastery(Labor, int slot)` / `MasteryBonus` | Compile/integration mismatch | Bind to the repo's real API (section 1.1) |
| D9 | Project order only; per-goal choice stays vanilla | Fine (goal-level matching of 1000 voxels is infeasible) but means the dispatcher cannot stop two workers choosing neighbouring goals in a crowded spot (H8) | Out of scope; Phase 1 reservations already cover it |
| D10 | Cost `O(n^2 m)` with n = 24, m = 88 ~ 50k ops: trivial; with n = 100 and 200 columns ~ 4M: 10-20 ms in Mono, not acceptable on one frame | Scale | Auction/flow solve as D3; budget below |

**Recommended hook points** (where the existing code already knows what the matcher needs):
* Candidates and feasibility: `JobBoard` memo + `JobBoard.DecisionError` (`JobBoard.cs:222`); add an accessor
  `JobBoard.Feasible(labor, project)`.
* Where to apply: keep the DRAFT's prefix on `Labor.TryWorkInProject` (index 0) because JobBoard's ask patch runs at
  `Priority.Last` (`JobBoard.cs:345`) and reads `projects[0]` after the front-insert; the DRAFT's default priority
  runs before it - **verify ordering with a unit test of the patch order** (not verified).
* Do **not** replace `Labor.RefreshAvailableProjects` a second time: `HelpOtherGroupsPatch` already replaces it
  (prefix returns false, `HelpOtherGroupsPatch.cs:40-86`); two replacers would conflict.
* Hysteresis state per worker: `(area, since, lastGain, lastKind)`; leave an area only if the new gain is better by
  `Hyst = max(2 points, 15 %)` **or** the current area has no feasible goal for this worker (hard exit, no waiting
  `KeepSeconds`), minimum dwell 20 s, maximum 1 reassignment per worker per 20 s.

**Verdict:** ship Phases 1-3 first. The matcher pays only after feasibility data (Phase 1) and the Locked-crew path
(Phase 2) exist; then wire it as Phase 4 in Shadow, compare its predictions against the vanilla choice in
`workertrace`, and enable only if the A/B shows a gain over Phases 1-3 alone. A greedy "best skill first" is exactly
what the owner does *not* want; the target objective is `sum(priority*affinity - travel - switch - queue)` with
hysteresis, solved by the auction.

### Phase 5 - Budget for 50-100 workers

| Item | Budget | Mechanism |
|---|---|---|
| Matcher (Phase 4) | <= 0.3 ms/frame average, <= 2 ms worst frame | <= 4 matches/real second; chunk 32 workers; area prices persisted; no allocation after warm-up (arrays reused, as DRAFT) |
| Feasibility sampling (Phase 0/1) | <= 0.2 ms/frame | per project, 1 sample goal per 5 s, round-robin; reuse `StorageCheckCache` |
| Storage claims | O(workers) dictionary, expiry sweep 1/s | only claimed rooms |
| Balancer (Phase 2) | one pass per 5 s | O(projects x workers) |
| Existing budgets stay | `WorkSearchesPerTick` 4, `TaskSearchBudget` 3 ms | revisit `WorkSearchesPerTick` to scale with worker count: `clamp(workers/10, 4, 12)` (open question Q4) |

### Multiplayer and determinism

* Decisions run only on the host (`MultiBehavior.cs:18-25`: `NetworkServer.active` else `Node.Forever`); clients
  receive `operable`, `thoughtId`, `autonomyID` SyncVars (`docs\spec\04` "Сеть"). No new network messages are needed
  for Phases 1-4; the "storage full" flag (Phase 1.4) is presentation-only: send it as a host-computed SyncVar or a
  small message if the client's resource list must show it (id range: spec 30 warns that 70-74 collide with another mod;
  use 90 or >= 121).
* Determinism across peers is not required (the host's choice is state). Determinism **within a host** matters for
  tests and replays: iterate workers by `Labor` instance id (not `Dictionary` order), break ties by index, no
  `Random` (draft already does this for the solver).
* Co-op shared storage (`Horde\SharedStorage.cs:168`) must be honoured: feasibility must call the game's
  `BestRecepteurToStore` (already patched) and never read stockpiles directly.
* AI factions and enemies excluded (`!faction.isAI`).

---

## 3. Acceptance metrics and A/B plan (run later by the lead, game free)

### 3.1 Metrics (per arm, per run, 10 game-minutes after a 2-minute warm-up)

| Metric | Source | Target (vs baseline) |
|---|---|---|
| Resources stored per real/game minute, per key | `/api/workmetrics` (Phase 0) or `/api/storage` deltas | >= +15 % total |
| Idle share (worker-seconds idle / total, only non-military) | `/api/workmetrics` or `/api/bricktrons` sampled every 5 s | <= half of baseline |
| Idle-with-feasible-work share | idle workers while `/api/workdist` shows feasible goals | < 3 % |
| Failed tasks per minute by `(result, reason)` | `/api/problems` counts, `workdist` | `NoCorrespondingStorage` and `NullTarget` <= -80 %, `PathFailed` <= -30 % |
| Distance walked per delivered resource | position deltas (sampler) or `workmetrics` | <= -20 % |
| Project changes per worker-hour (free agents) | `workertrace` / `workmetrics` | <= -50 % |
| High-priority projects: crew vs min(cap, feasible goals), time to reach it | `/api/projects` | >= 80 % within 60 s |
| Time from "free" to "task started" (median, p95) | `workertrace` | p95 <= 2 s |
| Frame cost: `fixed: Labor`, `jobboard:`/`jobdispatcher:` rows, p99 frame | `/api/frames` | no worse than +0.3 ms avg |

### 3.2 Scenarios (same save, same camera; N = 3 runs per arm because the game's `Random` is not seeded: not verified)

| Id | Save / setup | Tests |
|---|---|---|
| S1 baseline mixed | `CSP Benchmark` save (`POST /api/benchmark/build`, 70 bricktrons, harvest + quarry + keep) with 50 builders kept | general throughput, idle %, walked |
| S2 storage full | S1 with all log/stone stockpiles filled (`/api/testworld` fills 2x2 and 3x3 stockpiles of every resource; or fill via debug menu) | H1, H2, Phase 1 |
| S3 starved High build | create via `POST /api/projects/create`: 2 harvest crews (9 + 11), a High build with crew cap 15; assign crews (see Q3) | H4, Phase 2 |
| S4 many free agents | all 50 FreeAgent, 4 projects of equal priority | H3, Phase 3/4 hysteresis, project changes/hour |
| S5 20x | S1 at `POST /api/speed?speed=20` for 10 game-minutes | H5, budget, D7 |

### 3.3 Arms

A0 baseline (current `main`), A1 Phase 1, A2 A1 + Phase 2, A3 A2 + Phase 3, A4 A3 + Phase 4 (Shadow, then On).
Each arm is a build with a config flag; compare **A(n) against A(n-1)** (not all against baseline) so every phase
justifies its code. Report median and range; reject a phase whose gain is inside the run-to-run spread.

### 3.4 Procedure per run (scriptable via `CastleStoryPlus.Mcp` / `tools/start-game.sh`)

1. `POST /api/world/load?name=<save>`; poll `GET /api/status` until loaded; `POST /api/speed?speed=20&forSeconds=<n>`.
2. `POST /api/workertrace on=true` only in a separate diagnostic run (it costs frame time and would bias metrics).
3. Snapshot `GET /api/workmetrics` at t0 and t0+10 game minutes, `GET /api/problems?count=500`, `GET /api/frames`.
4. Restore speed; archive JSON per arm under `outputs\worker-distribution\<arm>-<date>\`.

---

## 4. Risks and open questions

### Risks

| Risk | Mitigation |
|---|---|
| Storage guard rejects goals the game would have completed because a stockpile frees up a moment later (thrashing "idle") | JobBoard memo already invalidates on stockpile change; claim-based room; Shadow counters |
| Storage room claims leak when a worker dies/is reassigned | expiry 10-30 s, release on `Goal.UnassignWorker` (patched in `JobBoard.cs:465`), release on `Labor.OnDestroy` |
| Balancer overrides player's intent (crews are explicit player choice) | opt-in, lends only from projects with no feasible work or >= 2 priority steps lower, auto-returns, visible in the task row, never touches `AssignNow`/`DirectTask`/held workers |
| `PriorityInput` postfix cost with 100 workers | cache per `(worker, kind, tick)`; no scene lookups; compare in `/api/frames` |
| Patch-order conflict (dispatcher prefix vs JobBoard `Priority.Last`, HelpOtherGroups prefix that returns false) | unit test of ordering; keep dispatcher an ordering hint after `RefreshAvailableProjects` only |
| Mono `float` Hungarian numerics (draft uses double potentials) | fine; but verify with the 200-case random test of the draft |
| Specialization makes the economy brittle (all woodcutters busy, planks starve) | affinity bounded (< 1 priority step), `crewSize` balance, escape rule |
| Draft code never compiled | treat as reference, port into the repo test project first (`CastleStoryPlus.UnitTests`) |
| Per-worker state grows (100 workers x memo per project) | existing `JobBoard` sweeps; cap lists at 256 as `AssignedWork.Cache` does |

### Open questions (need the owner or a live look)

* **Q1 (owner)** How much may the AI override player crews? Recommendation: opt-in "Auto balance helpers" (Phase 2),
  default off for one release; the owner decides after the A/B.
* **Q2 (live)** Is the 42x `NoCorrespondingStorage` from `NatureHarvestGoal` mid-work (`:168`) or from another node? The
  `workertrace` names the task; decides whether Phase 1.1 or 1.3 is the main fix. Not verified.
* **Q3 (tooling)** There is no DevTools endpoint to put N workers on a project (`/api/projects/crew` sets only the size,
  `docs\DevTools.md:100`). Needed for S3; add `POST /api/projects/assign?id=&count=&from=` in Phase 0. Not verified that
  the game's Lua `AssignLabor` path can be called directly.
* **Q4** Should `WorkSearchesPerTick` scale with worker count? Depends on H5 numbers.
* **Q5** Whether tree-felled logs drop on the ground when no storage exists (so H1 feeds litter/H2) - not verified.
* **Q6** `HasGoals`/`GoalCounts` cost (`Project.cs:680`) and exact definition of "feasible goal sample" per project
  type (Build: blueprints with materials; Mine: voxels reachable; Harvest: goals passing storage) - needs a design pass.
* **Q7** Which of the sources of "walks in circles" are `PathFailed` bursts vs real far-away storage (nearest stockpile
  full -> worker walks across the map): compare `path/stats` average route length to the base radius. Not verified.
* **Q8** Mastery numbers (+10/15/20 %) may be too small to matter for assignment; consider letting tier raise the
  *gain* in Phase 4 only through affinity points (section Phase 3), not through the speed bonus.
* **Not read:** `CastleStoryPlus\Horde\` (only `SharedStorage.cs` referenced via grep), `BricktronRecovery.cs`,
  `BuildWatchdog.cs`, `StockpileConsolidation.cs` details; `Brix.Game` tree/nature data for the log key.

### Source map (read for this spec)

`FORK WorkerAI\{JobBoard,IdleSearchBackoff,TaskSearchBudget,HelpOtherGroupsPatch,AssignedWork,TaskFlow,TaskPrediction,
TaskReservation,ResourceReservation,StoreEveryYield,StorageCheckCache,LoadRelief,StuckReset,PriorityLevels,
FasterWorkersPatch,AutoCleanup}.cs`; `FORK Performance\WorkSearchBudget.cs`; `FORK Experience\{WorkerExperience,
ProgressionSettings}.cs`, `Logic\ProgressionRules.cs`; `FORK Diagnostics\SystemLog.cs:165-190` (problem line format:
`<name>: <task> failed: <TaskResult> (<ExceptionType>)`); `docs\{Features,DevTools,Performance}.md`;
`CastleStoryPlus.DevTools\Endpoints\DiagnosticsEndpoints.cs:31-35` (`/api/workertrace`, not in `docs\DevTools.md`);
`VAN Brix.Game.AI\{Labor,Project,ProjectPriority,AutonomyStatus,StorableGoal,TreeGoal,NatureHarvestGoal,DigGoal,
CleanUpGoal,LitterGoal,HarvestProject,Exceptions}.cs`, `MultiBehavior.cs`; engine reference `docs\spec\04-*.md`;
DRAFT `proposal.md`, `new\...\{AssignmentRules,JobDispatcher,SkillMastery}.cs`, `progression\INTERFACE.md`.
