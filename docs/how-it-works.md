# How ExitReady works

This document explains the systems behind ExitReady v3: how a course is laid out in the real
room, how routes are found, how fire and smoke behave, how the virtual occupant and the pet
move, what each drill changes, what a run records, the overall architecture, and what headset
testing taught us. For setup and controls, see the
[README](../README.md).

All the gameplay code is in `Assets/ExitReady`. `StudyWorld` is split across several files as
C# partial declarations (`StudyWorld.cs`, `DrillEffects.cs`, `Drills.cs`, `LocalDrills.cs`,
`AdaptiveDrills.cs`), and `QuestStudyRig` is split the same way (`QuestStudyRig.cs`,
`AutomaticSetup.cs`). Each file compiles into one type with shared fields.

---

## 1. The course: a small route graph

Every drill runs on the same graph, defined in `Assets/ExitReady/Resources/FixedScenario.json`
and loaded by `Scenario.cs`:

```
                 ┌── Route A (direct) ──┐
Start room ── Hall junction             Exit door
                 └── Route B (alternate)┘
```

| Node | Role |
| --- | --- |
| `start` (Start room) | Where the participant stands for the countdown |
| `junction` (Hall junction) | The decision point. It also anchors the alarm and the occupant |
| `direct` (Route A) | The shorter branch. By default the fire is here |
| `alternate` (Route B) | The second branch. By default the extinguisher is here |
| `exit` (Exit door) | The finish, with the door pad |

Edges join `start–junction`, `junction–direct`, `direct–exit`, `junction–alternate` and
`alternate–exit`. Each edge can be **blocked**. Each node has a detection **radius**: the
participant "reaches" a waypoint when their head is within that horizontal distance of it.

The same file locks the study condition: the fire starts at 0 s, poses are sampled at 10 Hz,
and a trial ends after 120 s. `Scenario.Validate` refuses to load a graph with duplicate or
missing nodes, bad timings, or no traversable route from start to exit.

### Where the nodes are

- **Desktop preview:** the `x`/`z` coordinates in the JSON, in a simulated two-room building.
- **Quest, manual setup:** the participant stands on each spot and presses A. Points are stored
  relative to the MRUK room anchor (room UUID plus local position), so the layout is
  re-anchored to the same physical room on the next launch.
- **Quest, guided setup:** the planner below generates all the points from one exit placement.

On Quest, each waypoint's detection radius is shrunk to fit the calibrated spacing:
`radius = min(default radius, 0.45 × distance to the nearest other waypoint)`. This keeps two
waypoints from ever overlapping, even in a small room.

## 2. Route finding

### Shortest route (`Scenario.FindOptimal`)

The reference route is found with **Dijkstra's algorithm** over the graph:

- The edge cost is the **horizontal distance** between the two waypoints (`x` and `z` only), so
  differences in floor height or headset height don't affect it.
- **Blocked edges are skipped.**
- It stops as soon as the exit is settled, then walks the predecessor chain back to the start.
- It returns the node sequence and its length in metres, or an empty route if the exit can't be
  reached.

The graph is tiny (five nodes), so a simple linear-scan Dijkstra is plenty.

### Blocking a branch (`StudyWorld.Block`)

Blocking a node marks every edge touching it as blocked, and unblocks every other edge. The
`Scenario` object is shared with the world, so a closure is visible to every later route
calculation in that run.

- **Normal drills:** the fire's branch (Route A) is blocked when the route is configured, so the
  reference route goes through Route B.
- **Custom fire location:** when the fire is moved to a table or floor spot, both branches stay
  open, because the fire is no longer on a branch node.
- **Blocked Exit:** both branches start open. The fire node is chosen as whichever branch is
  third on the current shortest route (that is, the shorter branch). When the hazard starts,
  that branch is closed and the shortest route is recomputed, so the reference becomes the
  detour.
- **Door Check:** the hot decoy goes on one branch (random in manual mode, Route A in guided
  mode), and that branch is blocked.

At the end of setup, `CloseRoute` blocks the fire branch and stores the optimal route and its
length in the run record. Every efficiency metric is measured against that.

### Guided setup: planning a course from the scan (`AutomaticSetup.cs`)

In **Single room / point to exit**, the participant only places the exit. The planner builds the
rest of the course around it, using MRUK to check that every point and path is clear:

1. **Placing the exit.** The right controller's ray is intersected with the floor. The target
   must be 1.65 to 8 m away and inside the current room. If a scanned `DOOR_FRAME` is within
   1.5 m, roughly facing the target and within 0.5 m sideways of it, the planner borrows its
   orientation and size (width clamped to 0.7–1.6 m, height to 1.85–2.5 m). The frame only
   supplies *shape*. A semantic label can't establish which door is the real exit.
2. **"Clear" test.** A point is clear if it's inside the room, if points 0.24 m to each side
   are also inside the room (a margin from the walls), and if there is no scanned furniture
   volume at knee height (0.38 m) or chest height (1.1 m), within a 0.22 m radius.
3. **Clear segments.** A path between two points is clear if every sample along it, every
   0.24 m, passes the clear test.
4. **Junction.** The planner puts the junction 32% of the way from the start to the exit
   (clamped to 0.81–1.45 m from the start). If the segment there isn't clear, it tries shifting
   sideways by 0, ±0.55 m and ±1.1 m.
5. **Two branches.** From the midpoint between the junction and the exit, it searches to the
   left and right at offsets of 0.84, 1.18, 0.62 and 1.6 m for a branch point. A branch point
   must be at least 0.8 m from the start, the junction and the exit, with clear segments to
   both the junction and the exit. It needs one branch on each side.
6. **Alarm and extinguisher.** Both are placed on the start side of the course, about 0.35 m
   forward and 0.66–0.68 m to the side. The planner tries one side and then the other. Each
   must be clear, reachable in a straight line from the start, at least 0.5 m from every route
   point, and the two at least 0.6 m apart.
7. If any step fails, the participant is told "No clear routes" and asked to aim elsewhere (or
   switch to manual setup).

The result is seven points (start, junction, Route A, Route B, exit, alarm, extinguisher),
stored relative to the room anchor like a manual layout. An editor check
(`CheckAutomatic`) tests the planner at several angles, makes sure the five route points are at
least 0.75 m apart, and makes sure it fails correctly when a wall blocks the course.

### Example: Blocked Exit, step by step

With the illustrative distances below, the search picks Route A (7 m). When the hazard starts,
Route A is closed, and the same search now returns Route B (10 m). The gold line in replay shows
whichever route was selected after closure.

```
Before closure                         After closure
S ─2─ J ─3─ A ─2─ E   = 7 m  ✓         S ─2─ J ─3─ A ✕ ─2─ E   (closed)
      └──5── B ──3──┘ = 10 m                 └──5── B ──3──┘  = 10 m  ✓
```

During testing we varied the branch lengths and checked that closing either branch selects the
other one.

### Trapped check (`DrillEffects.Trapped`)

Every frame after ignition, the app checks whether the participant can still get out:

1. It floods outward from the exit along graph edges that are not blocked and have no active
   flames on them, to find every waypoint still connected to the exit.
2. It finds the route segment(s) nearest the participant's head (within 0.25 m of the closest
   one), so a participant standing mid-link is handled too.
3. If the head has a flame-free line to an end of one of those segments that is still
   connected, they're not trapped.

If the participant stays trapped for 2 continuous seconds, the run ends with the outcome
`trapped`.

### Moving characters: grid search (`LocalDrills.cs`, `AdaptiveDrills.cs`)

The occupant (Assist an Occupant) and Scout the dog (Pet Rescue) walk on their own. They use a
**breadth-first search on a 0.25 m floor grid**, built lazily around the character's spawn
point:

- A cell is walkable if its point is inside one of the navigation rooms and not inside a
  scanned furniture volume. The clearance is 0.22 m for the occupant and 0.13 m for the pet.
  Results are cached per cell.
- Neighbours are the four grid directions, and a step is allowed only if the segment between
  the two cells is clear of obstacles, including the simulated fire.
- The search stops when a cell is within 0.46 m of the goal, or after 1,400 cells. The path is
  then rebuilt from the parent links.
- Characters **replan every 0.55 s (pet) or 0.65 s (occupant)**, so they react to fire spread
  and to the participant moving. If the next step is no longer clear, the path is dropped and
  recomputed. The label then shows "Replanning · Keep exiting" or "Route blocked · Keep exiting".
- The occupant walks at 1.12 m/s and counts as safe within 0.57 m of the exit. Scout walks at
  1.28 m/s and follows the participant (stopping 0.88 m behind). When the participant is within
  1.65 m of the exit, Scout heads for the exit itself and counts as safe within 0.78 m.

The character models use the grid planner for movement, with root motion turned off on the
animations.

### Where the occupant waits

The occupant spawns in the start room. The planner looks for a clear spot to the side of the
start-to-junction direction, away from both route branches, and faces the person toward the
headset. If no candidate qualifies, it falls back to the junction.

## 3. Fire placement and spread

### Choosing where the fire starts (`QuestStudyRig.PickSource`)

- **Tables first** (all drills except Electrical). A scanned `TABLE` qualifies if:
  - its top surface is horizontal,
  - both horizontal sides are at least 1.1 m,
  - it is 0.45 to 1.25 m above the floor,
  - it is inside the fire room,
  - it is clear of the route markers (1.25 m from the start and exit, 0.72 m from the others).

  Automatically, the closest qualifying table within 1.6 m of Route A is used. Manually, the
  right trigger picks a table within 3 m and 15° of where you're pointing.
- **Otherwise, the floor.** The app samples up to 64 random points 0.65 to 1.45 m from Route A.
  A point must be inside the room, have 0.36 m of room on every side, sit outside furniture
  volumes, and keep the same spacing from the markers. A shuffle never repeats a spot within
  0.5 m of the previous one.
- **Otherwise, Route A** itself.

Fire locations are compared between runs in room coordinates rounded to 10 cm.

### Spread (`DrillEffects.cs`)

A fire has up to **five fronts**. When the hazard starts, the app lays out candidate fronts
around the origin, angled away from the exit (at ±75°, ±26°, ±105°, 0° and ±48°, 0.64 m out for
the first ones and 1.05 m after that). A candidate is kept only if:
- it is in the fire room (on Quest),
- there's no obstacle in a straight line from the origin,
- it isn't within 0.44 m of another front.

The first front starts at heat 0.78 (0.32 for the kitchen pan), and each later front starts at
0.38. A new front ignites every **spread interval**: 12 s for Kitchen, 5 s for Electrical, 9 s
for Smoke Corridor and 6 s for the others. Growth time only advances while the fire isn't
being hit by the extinguisher (or covered).

### Suppression

Fire intensity is a **heat value from 0 to 1** per front. An unsprayed front gains 0.036 heat
per second, up to 1.

While the trigger is held, the extinguisher drains its charge, and the app scores the **aim
quality** (0 to 1) for each burning front:
- The front must be in front of the nozzle, less than 3 m away, with nothing in between.
- Quality falls off with the sideways distance between the spray line and the flame. The
  tolerance is 0.43 m plus 0.09 m per metre of range, so aiming at the centre of a flame
  scores higher.

Only the **best-aimed front** receives each frame's spray, so you have to work through the
patches one by one. That front's heat changes by `0.036 − 0.32 × quality` per second:

| Aim | Time to put out one front starting at 0.78 heat |
| --- | --- |
| No spray | Never: it grows to 1.0 |
| 50% aim quality | 6.29 s |
| Perfect aim | 2.75 s |

The tank can run dry. The HUD shows the remaining charge, "SPRAYING" or "ON TARGET", and
"EMPTY". In the first prototype, two clicks put the fire out without any aiming. Continuous
spray with a limited supply makes the participant decide when to stop fighting and leave.
These rates are game parameters, not real extinguisher data.

### Smoke and posture

Smoke spreads in the fire room and comes down over 20 s (10 s in Smoke Corridor). Each sample
records whether the head is inside the smoke layer, and whether the participant is ducking
under a threatening layer.

Posture comes from headset height as a share of the eye height measured at the start. Two
thresholds (hysteresis) stop small head movements from flipping it back and forth:

| Headset height | Posture |
| --- | --- |
| ≥ 87% of starting eye height | Standing |
| 81% to < 87% | Keeps the previous posture |
| < 81% | Ducking |

So at 84%, lowering from standing still counts as standing, and rising from a crouch still
counts as ducking. This is a simulation metric, not a reliable posture classifier.

### Door checks and haptics

Checking a door means holding a free controller within 30 cm of its pad for 3 s with the grip
released. The controller vibrates to give the result: a strong buzz for HOT and a softer one
for COOL. Only a cool door opens, with the index trigger near the pad. We tested interrupting
the hold, switching hands and pressing the trigger too early. An early press has to be released
and pressed again, and a trigger on the hot door is blocked and recorded.

## 4. The drills

All eight drills share the course, the fire, the smoke and the exit interaction (hold a free
controller near the pad for 3 s, wait for COOL, then trigger). `Drills.cs` defines the names,
goals and outcome rules. The drill-specific objects come from `Drills.cs`, `LocalDrills.cs` and
`AdaptiveDrills.cs`.

| Drill | Setup changes | Objective (25 points) | Outcome if missed |
| --- | --- | --- | --- |
| **Standard Assessment** | Fire on Route A (or a table or floor spot near it), alarm and extinguisher available | Signal the alarm | — (exit is the task) |
| **Kitchen Grease Fire** | Virtual pan on a qualifying table, or a virtual range. 12 s spread interval. No extinguisher | Signal the alarm | `exit_reached_alarm_missed` |
| **Electrical Fire** | Sparking breaker cabinet, always on the floor. 5 s spread interval | Signal the alarm | `exit_reached_alarm_missed` |
| **Smoke Corridor** | Gates at the junction and Route B, with corridor haze. Smoke comes down in 10 s. 9 s spread interval | Press X within 0.7 m of each gate, in order | — |
| **Blocked Exit** | The shorter branch closes when the hazard starts | Visit the detour branch | `exit_reached_detour_missed` |
| **Assist an Occupant** | A person waits in the start room | Aim and trigger to alert them | `exit_reached_occupant_not_alerted` |
| **Pet Rescue** | Scout waits near the junction (single room only) | Get Scout to the exit zone | `exit_reached_pet_outside_exit_zone` |
| **Door Check** | HOT decoy door on one branch, COOL door at the exit. No fire or equipment | Check a pad and open the cool door, with no early or hot attempts | `exit_reached_door_missed` |

**Kitchen Grease Fire choices.** Three virtual buttons on the range:
- **OFF** turns the burner off.
- **LID** slides a lid over the pan. If the fire has already spread to a second front, or after
  water, it reports "Fire has spread · Exit" instead. Covering the pan holds its heat at a
  minimum of 0.08 unless the burner is also off.
- **WATER** flares the pan to full heat and brings the next spread forward ("Water worsened the
  fire · Exit").

All three are simulated. Evacuating is always available.

**Smoke Corridor gates.** The gate labels show `GATE 1`, `GATE 2` and switch to `COUNTED`. The
objective line shows `Gates n/2 · X near the next gate`. The area within 1.35 m of a gate, or
0.85 m of the line between the two gates, counts as the corridor.

**Blocked Exit.** The objective line goes from "Primary branch: Route A/B" to "Route closed ·
Use Route B/A" to "Detour reached · Exit". Closing the route is logged as a `route_closed` event,
and reaching the detour as `detour_reached`.

**Door Check.** Door letters change between runs. A trigger on the hot door is blocked and
recorded. The headset simulates temperature: it can't detect real heat.

## 5. A run, start to finish (`EvacuationStudy.cs`)

1. **Setup:** the drill configures the route (blocking, fire node, detour node), prepares gates
   or doors, and places the fire.
2. **Countdown:** the participant presses A at the start, facing the junction (within 38° of
   the start-to-junction direction), and holds still for 3 s.
3. **Ignition:** the fire starts immediately in every drill except Door Check (no fire) and
   Blocked Exit, which closes its route at ignition. A `fire_started` event records where it
   started (`table`, `floor` or the node).
4. **Sampling:** head pose, direction, room, controllers, extinguisher and nozzle, fire
   intensity per front, and the smoke layer, at about 10 Hz with real timestamps. Reaching a
   waypoint, alarm, door checks and interactions are logged as events.
5. **Finish:** opening the cool exit door, stopping with B, or hitting the 120 s limit. The run
   is saved as JSON in `ExitReadyRuns`.

### Metrics

| Metric | How it is measured |
| --- | --- |
| Time to exit | From the start to opening the exit. Only shown for completed evacuations |
| Optimal route and length | `FindOptimal` after `CloseRoute`, in metres between calibrated points |
| Path length | Horizontal headset movement only |
| Backtracks | Each A–B–A sequence in the waypoints reached |
| Stationary time | Time below the motion threshold, counting only after the first second of each still period |
| Smoke time / below-smoke time | Time with the head inside the layer, and time ducking under a threatening layer |
| Event times | Alarm, door checks, closure, detour, occupant alerted, pet safe, exit |

### Scoring

The score is out of 100: 40 for opening the exit, 20 for checking the cool pad, 25 for the drill
objective, and up to 15 for a completed run minus rounded seconds in smoke. An unfinished
attempt is **Incomplete**, and an exit with a missed objective is **Retry**. Otherwise the grade
is A from 95, B from 90 and C below that. The thresholds are experimental, and each run stores
its scoring protocol (`exit-trigger-v3`) so runs scored differently aren't compared directly.

### Comparing runs (`RunComparison.cs`)

When you compare two runs, the app ranks candidates by how well the conditions match:

1. same drill, platform, room mode, scoring protocol, layout and fire location;
2. a different fire location ("context only");
3. a different layout.

Score differences are shown only for fully compatible runs with grades on both, and exit-time
differences only when both runs completed. Everything else is labelled "context only".

### Replay (`QuestReplay.cs`)

Replay reads only what was recorded: head and controller poses, the extinguisher and nozzle,
fire intensity per front, and smoke-layer frames. It doesn't rerun the hazard code, so old
runs stay reviewable even after the fire or smoke code changes. The MR ghost needs the same room
UUIDs, otherwise the 2D map is used. The map is schematic: the mint line is the recorded path,
the gold line connects the optimal waypoints, and a tapered beam shows head direction.

## 6. Architecture

```
 Headset tracking                    Room setup and input
 (Quest 3, OpenXR poses)             (MRUK anchors, controller actions)
            └───────────────┬───────────────┘
                   Evacuation controller
             (EvacuationStudy: runs the drill,
               validates each action)
        ┌───────────────────┼───────────────────┐
  Route planning      World simulation      Run recording
  (Scenario: detour   (StudyWorld: fire,    (StudyRun: poses and
   after closure)      doors, people)        events, saved locally)
```

The dashboard, the replay and the comparison all read the same run recording, so the score is
always explained from the data that produced it.

## 7. What we tested and learned

A successful build still left questions that only a headset test could answer:

- **Route selection:** we varied the branch lengths and checked that closing either branch
  selects the other route.
- **Door checks:** we interrupted the hold, switched hands and pressed the trigger too early.
- **Visual feedback:** the crackling was audible before the flames were visible, so we checked
  sound and visuals separately.
- **Physical alignment:** we tested in an apartment, a classroom and a lounge. All three exposed
  problems with automatic placement.

What changed because of it:

| Problem | What we changed |
| --- | --- |
| Wrong objects were treated as doors. We assumed a door label would identify the way out | The intended exit is chosen by the participant. A nearby scanned door frame only supplies orientation and size |
| Equipment placed in the wrong spot. A fixed offset from the door put the alarm outside a window | The alarm and extinguisher are placed near the start and previewed, so they're within reach before the drill |
| Partially scanned play area. Large scans were inconsistent and sometimes ran the headset out of memory | Both routes are fitted inside the Quest boundary and checked in person before a run |
| Two clicks made the fire disappear | Continuous spray, aim quality and a limited tank (see [Suppression](#suppression)) |
