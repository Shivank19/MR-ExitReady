# ExitReady

**Fire evacuation readiness assessment in mixed reality, on Meta Quest 3.**

ExitReady turns the room you are standing in into a fire drill. It uses the Quest's saved Space
Setup scan to place a simulated fire, smoke, an alarm, an extinguisher and two routes to an
exit in your real space, seen through passthrough. You then run the drill on foot. The app
records what you do (route, timing, posture in smoke, alarm and door checks), scores the
attempt, and lets you replay it on a 2D map or as a ghost in the original room.

CSCI 5629: AI Enabled Mixed Reality, final project. Built by Devansh Thakkar, Shivank Sapra
and Samuel Bhat. See [Team and acknowledgements](#team-and-acknowledgements).

**How it works:** route finding (Dijkstra on the route graph, BFS for the occupant and pet),
the guided-setup planner, fire spread and suppression, posture tracking, each drill's rules and
the run metrics are explained in [docs/how-it-works.md](docs/how-it-works.md).

### Demo videos

- [Standard run](https://drive.google.com/file/d/1-NhLx_TXQ7A9y1f3rm5LZxpLwXUru6eY/view?usp=sharing)
- [Replay on the map](https://drive.google.com/file/d/14js2OblPndtmZcfPlO1RxTLqJDhpV6D0/view?usp=sharing)
- [Replay as an MR ghost](https://drive.google.com/file/d/1RoqjOYYenj9EIJdHWI9zRTs4x4ba8H05/view?usp=sharing)

---

## Contents

- [How it works (detailed)](docs/how-it-works.md)
- [What it does](#what-it-does)
- [Repository layout](#repository-layout)
- [Requirements](#requirements)
- [Running the desktop preview](#running-the-desktop-preview)
- [Building and installing on Quest 3](#building-and-installing-on-quest-3)
- [Using ExitReady on Quest](#using-exitready-on-quest)
- [Scoring](#scoring)
- [Telemetry, replay and run comparison](#telemetry-replay-and-run-comparison)
- [Safety and limitations](#safety-and-limitations)
- [Project history](#project-history)
- [Team and acknowledgements](#team-and-acknowledgements)

---

## What it does

- **Built from your room.** The app reads the existing MRUK (Mixed Reality Utility Kit) scene
  data for a physical, single-floor layout. It works in a single room or across connected
  rooms. You confirm the start, a hall junction, two routes and the exit, either by pointing
  at the floor (guided setup) or by standing at each spot (manual setup).
- **Eight drills.**

  | Drill | What it tests |
  | --- | --- |
  | Standard Assessment | Reach the marked exit, with the alarm and extinguisher available (default) |
  | Kitchen Grease Fire | A virtual pan on a real table or a virtual range: choose LID, OFF or WATER, signal the alarm and exit |
  | Electrical Fire | A sparking breaker cabinet with a fast spread interval: signal the alarm and exit |
  | Smoke Corridor | Pass two smoke gates (press X at each), with smoke coming down twice as fast |
  | Blocked Exit | The shorter branch closes at the junction, so you take the detour |
  | Assist an Occupant | Alert a virtual person by pointing at them, then exit; they make their own way out |
  | Pet Rescue | Single room only: get Scout the dog to follow you, but exit first |
  | Door Check | Check a door pad for 3 s, find the cool door and avoid the hot decoy |

- **Simulated hazards.** Fire with growth and suppression, smoke that spreads in the fire room
  and comes down over 20 s, a pull station and siren, and a carryable extinguisher with a
  limited charge.
- **Route planning.** The course is a small graph (start, junction, two branches, exit).
  Dijkstra's algorithm finds the reference route and recomputes the detour when a branch
  closes. The occupant and Scout find their own way with a breadth-first search on a 25 cm
  floor grid, avoiding furniture and the fire. If the fire cuts every route to the exit for
  2 s, the run ends as *trapped*.
- **Debrief and review.** A score and grade after each run. Every run is saved as JSON and can
  be replayed on a 2D map or in mixed reality, and compared with an earlier attempt.

## Repository layout

| Path | What it holds |
| --- | --- |
| `Assets/Scenes/QuestStudy.unity` | The Quest scene (the only scene in the build) |
| `Assets/Scenes/SampleScene.unity` | The desktop preview with a simulated two-room building |
| `Assets/ExitReady/EvacuationStudy.cs` | The run cycle: reads the active input, snapshots waypoint positions, starts the timer, applies interactions, records samples and finishes the run |
| `Assets/ExitReady/QuestStudyRig.cs` | The headset menu, setup and room scans, controller interactions, run history and replay. It also turns MRUK anchors into world positions for the waypoints |
| `Assets/ExitReady/Scenario.cs` | The route graph: nodes, edges, the reference route and shortest paths (horizontal distances, blocked links skipped) |
| `Assets/ExitReady/StudyWorld.cs`, `DrillEffects.cs`, `Drills.cs`, `LocalDrills.cs`, `AdaptiveDrills.cs` | World building, as C# partial declarations of one type: scene and props; heat, spray and smoke effects; drill choices and objectives; kitchen controls, the pet and grid search; route switching, gates and occupant movement |
| `Assets/ExitReady/DoorCheck.cs`, `PullStation.cs`, `OccupantMotion.cs` | Door Check pads, the alarm pull station, and the occupant's movement |
| `Assets/ExitReady/StudyRun.cs`, `QuestReplay.cs`, `RunComparison.cs`, `StudyDashboard.cs`, `DrillReview.cs` | The saved run record, MR replay, comparing two runs, the run dashboard and the debrief |
| `Assets/ExitReady/AutomaticSetup.cs` | Guided setup: placing the exit by pointing and planning both routes against the scan |
| `Assets/ExitReady/Editor/QuestBuild.cs` | *ExitReady > Configure Quest project* and *ExitReady > Build Quest APK* |
| `Assets/ExitReady/Resources/FixedScenario.json` | The locked study condition (timings, trial length) |
| `ImportModels.py` | Extracts the licensed Asset Store models into the git-ignored `Assets/ExitReady/Licensed` folder |
| `Install-*.cmd` | Windows helpers that install a built APK on a connected Quest over USB |

## Requirements

- **Unity 6000.6.0f1** with Android Build Support (SDK, NDK and OpenJDK modules).
- **Meta Quest 3** with developer mode enabled, plus Meta Quest Developer Hub or `adb`.
- Key packages (installed automatically from `Packages/manifest.json`): Meta MR Utility Kit
  205.0.0, URP 17.6, OpenXR 1.16.1, AI Navigation 2.0.14.

### Assets you need to get separately

These are licensed through the Unity Asset Store and are **not** in the repository.

1. **Particle Pack | Starter Assets** (required). Without it the drill effects don't
   initialize. In Unity's Project window, copy the URP materials `MediumFlame01`, `SmokeLight`
   and `SmokeySteam01`, with the textures they reference, into
   `Assets/ExitReady/Resources/PackFX`. Keep the three material files directly inside that
   folder and check their Base Map textures. The original selection includes
   `MediumFlame01.tif`, `MediumFlame01Emission.tif`, `SmokePuff.png`, `SmokePuffNormal.tif` and
   `smokeysteam.tif`. `StudyWorld.ApplyPack` loads the materials by name at runtime.
2. **Fire Extinguisher Realistic** and **Survivalist character** (optional, for the improved
   extinguisher and the animated occupant). Download both in Package Manager, close Unity, and
   run `python ImportModels.py` from the project folder. This uses the default Unity Asset Store
   cache. It extracts the selected models, materials, textures and animation clips into
   `Assets/ExitReady/Licensed` and adapts the materials for URP. Don't commit the raw packages.
   Without these, the Poly Haven extinguisher and the procedural person are used instead.

A prebuilt APK, with all effects bundled, is supplied separately with the release.

## Running the desktop preview

1. Open this folder (the one with `Assets`, `Packages` and `ProjectSettings`) in Unity
   6000.6.0f1 and let Package Manager finish importing.
2. Open `Assets/Scenes/SampleScene.unity`, enter Play Mode, and select **Begin evacuation**.
3. Walk with **WASD** and look with the **mouse** or **arrow keys**. Press **E** for the alarm,
   or hold **E** to carry the extinguisher and hold the **left mouse button** to spray. **Esc**
   stops the run.
4. The review screen shows the outcome, the route, event times, movement metrics and a
   scrubbable replay. To review a run exported from the headset, go back to the briefing screen
   and paste its JSON path into **Open a saved study run**.

The preview starts in Room A. A hall opens into Room B through two doorways: the direct door is
closed, and the alternate door leads to the exit zone in Room B. In the preview, reaching the
exit zone is enough to finish. On Quest you have to open the exit (see below).

## Building and installing on Quest 3

1. Choose **ExitReady > Build Quest APK**. If Unity switches the build target to Android, wait
   for the import to finish and select the menu item again. The build uses
   `Assets/Scenes/QuestStudy.unity` and writes `Builds/Quest/ExitReady.apk`.
2. Install it with Meta Quest Developer Hub, or run
   `adb install -r Builds/Quest/ExitReady.apk`.

**Named builds.** When Unity runs in batch mode, `QuestBuild.cs` accepts an optional flag such
as `-exitReadyCompare`, `-exitReadyAssist`, `-exitReadyModels`, `-exitReadyGuided`,
`-exitReadyAuto`, `-exitReadyBeam` or `-exitReadyCore`. The flag doesn't change what's in the
app. It names the output (for example `Builds/Quest/ExitReady-Compare.apk`) and turns on extra
build-time self-checks for the drills, replay and, with `-exitReadyModels` or later, the
licensed models. `-exitReadyCompare` runs every check.

On Windows, `Install-Compare.cmd`, `Install-Assist.cmd`, `Install-Models.cmd`,
`Install-Guided.cmd`, `Install-Auto.cmd` and `Install-Beam.cmd` install the matching APK from
`Builds/Quest` over USB. They use the `adb.exe` that ships with Unity 6000.6.0f1 and ask you to
confirm the device before installing.

## Using ExitReady on Quest

Allow spatial-data access when prompted. On the home screen, move the left stick up and down
and press **A** to select.

### Home menu

- **Mode** switches between **Single room** (default) and **Multi-room**. Each mode keeps its
  own calibration. Multi-room needs at least two MRUK rooms, with Start and Exit in different
  rooms. Redrawing the Quest boundary doesn't define rooms.
- **Single room / point to exit** and **Manual setup / saved layout** are the normal ways to
  start. Both read the existing scan without opening Space Setup.
- **Scan a new room** and **Rescan existing space** open Quest Space Setup. Use them only when
  the room is missing or has changed. Press **A** after saving a scan, or **B** if you
  cancelled.
- **Drill** opens the drill list (left stick, **A** to confirm, **B** to cancel). Switching
  drills keeps your calibration. Standard Assessment is the default.
- **Run dashboard** and **Replay runs** open the run browser (see
  [Telemetry, replay and run comparison](#telemetry-replay-and-run-comparison)).

### Guided setup (point to exit)

Stand at the start. Point the right controller at clear floor 1.7 to 8 m away inside the
current room, leaving space before the physical door, and press the right trigger to place the
virtual exit. Nearby detected door frames can supply orientation and size only. The planner
checks both routes against the scanned floor and furniture, and puts the alarm and
extinguisher near the start.

Check every marker and the Quest boundary visually. **B** lets you aim again, **Y** switches to
manual setup and **X** returns home. **A** accepts the preview. Then review the fire location,
face the junction and press **A** again. At the first marker in Single room, the left index
trigger previews a course facing forward, sampling the floor footprint and rejecting detected
obstructions.

### Manual setup and calibration

Stand at each spot and press **A** to record it on the scanned floor. **B** undoes the last
point, **Y** starts over and **X** returns home.

1. **Start room** and **Hall junction** set the start location and heading.
2. **Route A** and **Route B** are waypoints on two paths from the junction to the same exit.
   Blocked Exit can close either branch, Door Check puts a hot decoy on one, and Smoke Corridor
   uses the junction and Route B as gates.
3. **Exit door** marks the finish. When placing it, **A** uses your current position, and the
   right index trigger suggests a point 0.85 m inside the nearest scanned door frame.
4. **Virtual alarm** and **Virtual extinguisher** place optional interactions. Put them in clear
   spots away from real safety equipment.

Keep the five route waypoints at least 0.75 m (2.5 ft) apart. In Single room, place every
marker in one scanned room and treat the hall and doors as virtual decision points on clear
floor. The layout is saved against the room's anchors and reused on the next launch. If you
rescan or an anchor moves, check the markers again.

### Fire location

Standard, Kitchen, Assist and Pet prefer a scanned table within 1.6 m of Route A. Electrical
uses the floor. Otherwise the app samples nearby floor spots in the same room, checking room
edges, furniture and marker spacing, and falls back to Route A. Check the FIRE preview before
starting. The left index trigger shuffles floor positions, and the right index trigger picks a
table within 3 m (or resets to Route A when aimed away).

### Running a drill

Press **A** at the start, facing the junction, and stay there for the 3-second countdown. The
fire starts immediately. Smoke spreads in the fire room and comes down over 20 seconds.

| Action | How |
| --- | --- |
| Pick up the extinguisher | Hold either grip near or aimed at it. Release to put it on the floor. To hand it over, grip with the other hand and release the first (if both grab at once, the right hand wins) |
| Spray | Index trigger on the hand holding the extinguisher |
| Pull the alarm / alert the occupant | Aim the free hand and press its index trigger (works while spraying) |
| Open the exit | Hold a free controller within 30 cm of the exit pad for 3 s with the grip released. When it shows **COOL**, press the index trigger near the pad |
| Stop the run | **B** |

Arriving at the exit is never enough on Quest: you have to check the pad and open it. In
Door Check, the hot decoy stays blocked.

**Drill details**

- **Kitchen Grease Fire:** a virtual pan and a 12-second spread interval. On the ready screen,
  you can point the right controller at the centre of a clear, large, horizontal table in the
  fire room and press the trigger to put the pan there. Otherwise a virtual range is used.
  During the drill, point at the virtual LID, OFF or WATER choice and press the index trigger.
  There is no extinguisher in this drill, and you can always evacuate.
- **Electrical Fire:** a sparking breaker cabinet with a 5-second spread interval.
- **Smoke Corridor:** two X-button gates, faster radial growth, and smoke coming down in 10 s
  instead of 20.
- **Blocked Exit:** the shorter branch closes at the junction or after four seconds.
- **Assist an Occupant:** the person waits in the start room, facing you, at a clear spot to
  the side of both routes (or at the junction if there's no such spot).
  Aim at them and press a free trigger to alert them. You can leave while they are still moving.
- **Pet Rescue:** aim at Scout near the junction and press either index trigger to toggle
  follow and wait. Scout avoids detected obstructions and the fire. The drill ends when *you*
  exit, so keep going even if Scout is blocked.
- **Door Check:** manual mode puts a HOT decoy on a random branch and the COOL door at the exit
  (guided mode uses a virtual branch door). Door letters change between runs. There is no fire
  or equipment in this drill.

Posture: the headset counts ducking when your eye height drops 19% below where you started,
and releases at 13%. Start in your usual upright posture. Only lower your head if it's
comfortable, and keep the floor and obstacles in view.

## Scoring

The debrief scores each attempt out of 100:

| Points | For |
| --- | --- |
| 40 | Opening the exit |
| 20 | Checking the cool pad |
| 25 | The drill objective |
| up to 15 | Completing the run, minus rounded seconds in smoke |

The drill objective is the alarm for Standard, Kitchen and Electrical. For the others it is
both gates (Smoke Corridor), visiting the detour (Blocked Exit), alerting the occupant
(Assist), the pet's arrival (Pet Rescue), or no early or hot attempts (Door Check).

An unfinished attempt is **Incomplete**, and an exit with a missed objective is **Retry**.
Otherwise the grade is **A** from 95, **B** from 90, and **C** below 90. These thresholds are
experimental. The `exit-trigger-v3` protocol keeps comparisons separate from earlier runs.

## Telemetry, replay and run comparison

- **The study condition** is locked in `Assets/ExitReady/Resources/FixedScenario.json`. The fire
  starts immediately, poses are sampled at a nominal 10 Hz (actual times are recorded), and the
  trial ends at 120 s if nothing else ends it first.
- **Each run's JSON** holds run, condition and layout IDs, time-stamped head poses and
  directions, room transitions, waypoints reached, action events and the final event. Newer
  Quest runs also store room IDs and poses, both controllers, the extinguisher and nozzle, fire
  intensity per front, and the smoke layer. Each file has a random run ID, which links it to
  questionnaires and debrief notes collected separately.
- **Metrics:** time to exit is shown only for completed evacuations. The route baseline is the
  shortest path in the waypoint graph (horizontal distances between calibrated points). Path
  length uses horizontal headset movement, backtracks count A–B–A waypoint sequences, and
  stationary time counts each still period after its first second.
- **Where files are:** on Windows, `Application.persistentDataPath/ExitReadyRuns` (the review
  screen shows the path). On Quest, pull them with
  `adb pull /sdcard/Android/data/edu.csci5629.exitready/files/ExitReadyRuns ./QuestRuns`, then
  open one in the desktop preview.

**Reviewing on Quest.** **Run dashboard** and **Replay runs** open the same browser, newest
first. Select a run with the left stick, then press **A** for the 2D map, **X** for the MR ghost
in the original scanned space, or **B** to go back. During playback, **A** pauses, resumes or
restarts, the left stick scrubs, and **X** cycles 1×, 2× and 0.5×. The mint line is your
recorded path and the gold line is the optimal route. The map is schematic and doesn't
redraw walls. The ghost's posture is estimated from head height. Orange markers show fire
intensity, a disc shows smoke height and spread, and a tapered beam shows head direction (not
eye tracking). Old recordings support head path and events only. MR replay needs the same room
UUIDs and tracking, and won't request a new scan. If it's unavailable, use the map.

**Comparing attempts.** In the dashboard, select a run and press **Y**. The app looks through
saved history in both directions, preferring runs with matching conditions. Up and down change
only the second run, and **Y** returns to the selected one. Differences are *selected minus
comparison*. Score differences need the same drill, platform, room mode and scoring protocol,
with grades on both. Exit time needs two completed exits. Other pairs are shown as
"context only".

## Safety and limitations

- These are simulated evacuation tasks. Charge, range, growth and suppression rates are game
  parameters, not models of real fire equipment, and the common suppression model doesn't teach
  which extinguisher to use. The headset simulates temperature, and it can't detect real heat.
  Kitchen choices are simulated, so don't use real water or touch cookware or furniture.
- Ducking, smoke exposure and posture are simulation metrics. They aren't measurements of air
  quality or a reliable posture classification.
- The fire placement and reference route don't model fire spread after the start.
- A saved layout may need recalibrating after a rescan.
- For participant sessions: use a spotter, keep a clear walking area, keep passthrough and the
  system boundary on, keep all interactions away from real doors and people, check stop and
  tracking-loss behaviour beforehand, and keep consent, opt-out and debrief procedures in place.
  Treat exported spatial data as private.

## Project history

This branch is the final version (v3). Earlier versions are kept on their own branches:

| Branch | What it is |
| --- | --- |
| `feature/v1` | v1: a single room-exit fire drill built on MRUK, with a readiness score and debrief |
| `feature/v2` | The v2 plan: named phases from groundwork to real props |
| `v2/demo-sprint` | v2: a scenario catalogue with five drills, runtime NavMesh room navigation, surprise ignition, and reworked smoke and HUD |
| `test/mruk-baseline` | The first MRUK scene setup and debug tools |

v3 was rebuilt in a new project layout. It keeps the v2 design: the drill list, the alarm,
extinguisher and door checks, and the exit-first scoring. What we planned, decided and fixed
in v2 is written up in [docs/after-v1.md](docs/after-v1.md). The full v2 plan
(`docs/v2-plan.md`) is on the `feature/v2` branch.

## Team and acknowledgements

**Team**

| Team member | Focus | Project work |
| --- | --- | --- |
| Devansh Thakkar | Prototype and core mechanics | Initial setup, room scanning and early interaction design, core mechanics, scenario implementation and debugging |
| Shivank Sapra | Quest implementation and refinement | Drill logic, scenario implementation, replay system, asset integration, testing and debugging |
| Samuel Bhat | Scenarios, scoring and testing | Designing and testing scenarios, dashboard feedback, scoring mechanics and debugging |

**Platform**

- Unity 6 (URP)
- OpenXR
- [Meta MR Utility Kit (MRUK)](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-gs/)
  for Quest 3

**Fire, smoke and particle effects**

- [Particle Pack | Starter Assets](https://assetstore.unity.com/packages/vfx/particles/particle-pack-starter-assets-127325)
  published by Unity Technologies, obtained from the Unity Asset Store (Asset Store EULA). It
  provides the fire, smoke and discharge materials and animation sheets. The raw pack is not
  distributed.
- The crackle, hiss and siren sounds are generated in the project.

**3D models and assets**

- [Fire Extinguisher Realistic](https://assetstore.unity.com/packages/3d/props/fire-extinguisher-realistic-230711)
  published by AK Studio Art, obtained from the Unity Asset Store (optional import, not
  distributed).
- [Survivalist character](https://assetstore.unity.com/packages/3d/characters/survivalist-character-181470)
  published by Slayver, obtained from the Unity Asset Store (optional import, not distributed).
- [Korean Fire Extinguisher 01](https://polyhaven.com/a/korean_fire_extinguisher_01) by UM
  JOORIN, Poly Haven (CC0). This is the default extinguisher in the repository: its FBX and the
  body, glass and paper colour maps.
