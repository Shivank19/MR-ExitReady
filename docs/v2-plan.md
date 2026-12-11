# ExitReady v2: plan

*From a one-room fire drill to a full mixed-reality fire-readiness application on Quest 3.*

This is the shared plan for v2. It names every phase and module so we all use the same words,
and it says what each phase is for. Each phase is planned in depth only when we start it (see
[How to use this plan](#how-to-use-this-plan)), so the structure is fixed but the details stay
flexible.

---

## Where we are

- **v1** (branch `feature/v1`, the base of this branch) is a room-exit fire drill. It scans the
  room with Space Setup, loads it through MRUK, starts a fire next to a door, and gives a
  readiness score out of 100. See [v1-presentation.md](v1-presentation.md) and
  [v1-pitch.md](v1-pitch.md).
- **A4** (branch `assignment/a4`, based on `main`) captures passthrough camera frames and sends
  them to an LLM. It also adds `com.unity.ai.inference` for object detection. See
  [reference/a4-camera-llm.md](reference/a4-camera-llm.md).
- **Open problems from the v1 presentation** (section 7 of the v1 notes):
  - The test headset refuses the app's room query, so demos run in the MRUK sample room and the
    fire, doors and furniture don't line up with the real space.
  - Fire and smoke are not occluded by real furniture.
  - Props, fire, smoke and audio are code-generated placeholders.
  - There is one scenario in one room, the scoring weights are first guesses, and nobody has
    tested it.
  - A leaked gateway key is still in git history (see the README security note).

## Vision

Put the headset on in any room or building and you can practise getting out, in the space you
actually live or work in. Real equipment, a choice of scenarios, routes across rooms, and a
record of how ready each person is.

## Scope

| In scope for v2 | Out of scope (see [Parking lot](#parking-lot)) |
| --- | --- |
| Fix the v1 problems first, in the real room | AI voice coach / conversational briefing |
| Full app shell: menu, scenario select, settings, history | Multiplayer or instructor-led drills |
| Object detection on passthrough frames (inspired by A4) | A5 content |
| Occlusion with Environment Depth | |
| Multi-room evacuation routes | |
| More scenarios and equipment | |
| Reporting and exports | |
| User testing and score tuning | |

---

## How to use this plan

1. **One phase at a time, in order** (phases 7 and 8 can overlap with earlier ones).
2. **When a phase starts**, write `docs/phases/<nn>-<name>.md` (for example
   `docs/phases/01-solid-ground.md`) with the detailed design, tasks and decisions. That doc goes
   in depth; this one stays short. Add it to [docs/README.md](README.md).
3. **Branches:** `feature/v2` is the integration branch. Each phase gets `v2/<name>` (for example
   `v2/solid-ground`) off `feature/v2`, merged back by PR when its *Done when* is met.
4. **Update the status table below** when a phase starts and ends.
5. Names in **bold code** (`LikeThis`) are the planned class or module names. Rename them if
   needed, but update this doc when you do.

### Status

| # | Phase | State | Phase doc |
| --- | --- | --- | --- |
| 0 | Groundwork | not started | — |
| 1 | Solid Ground | not started | — |
| 2 | Front Door | not started | — |
| 3 | Eyes | not started | — |
| 4 | Hidden Fire | not started | — |
| 5 | New Drills | not started | — |
| 6 | Many Rooms | not started | — |
| 7 | Debrief+ | not started | — |
| 8 | Field Test | not started | — |
| 9 | Real Props | not started | — |

**Order rationale:** first make the drill work in the *real* room (1), then build the shell that
everything else plugs into (2). Then add the headline new capability, detection (3), followed by
realism (4), content (5, 6) and evaluation (7, 8). A light Field Test pass after phase 2 is
encouraged, so feedback arrives early.

---

## Phase 0: Groundwork

**Goal:** a clean v2 branch that holds the v1 drill code and the A4 code, with no secrets and
with docs everyone can find.

**Scope**
- Bring the A4 code in: cherry-pick `c0f9655` from `assignment/a4` (it touches
  `A3TalkingCube.cs`, `A4CameraFrameProvider.cs` and `Packages/manifest.json`), then move the
  camera code to `Assets/Script/Vision/CameraFeed.cs` under the `MRExitReady.Vision` namespace.
- **Secrets:** rotate the leaked gateway key. Move keys into a git-ignored `AppSecrets` asset
  (or a file under `StreamingAssets/` listed in `.gitignore`), and never into serialized scene
  fields.
- **Scenes:** split `SampleScene` into `Boot` (rig, passthrough, MRUK, app flow) and `Drill`
  (or keep one scene with clear roots; decide in the phase doc). Delete the inactive
  assignment leftovers listed in the README once the history note is kept.
- **Folder layout:** create `Assets/Script/{App,Vision,Drill,Scenarios,Rooms,Reports}` (see
  [Cross-cutting](#cross-cutting)).
- **Repo hygiene:** check that `.gitignore` covers `.utmp/`, `Library/` and the build output,
  and note in the README that the project should not live in an iCloud-synced folder, because
  evicted files stall git.

**Builds on:** `README.md`, `.gitignore`, `Assets/Script/AIGatewayHelpers.cs`, `A4CameraFrameProvider.cs`.

**Done when:** `feature/v2` builds and runs the v1 drill on the headset, the A4 camera preview
works, and no key is in a tracked file.

**Open questions:** one scene or two? Keep `A3TalkingCube` at all, or keep only the gateway helper?

---

## Phase 1: Solid Ground

**Goal:** the v1 drill runs in the user's real scanned room, reliably, on our headsets.

**Scope**
- **Room load refusal:** find out why the system refuses this app's room queries (MRUK returns a
  generic failure, and Space Setup won't open from the app, while other apps load the room). Check the
  `USE_SCENE` / `USE_ANCHOR_API` permission flow, the manifest, scene model V1 vs V2, the
  Horizon OS and SDK version, the boundary mode, and a second headset. Record every finding in
  the phase doc.
- **`StartupRoomScan` robustness:** a clear user-facing state for each failure, and a retry path
  that doesn't require restarting the app. Keep the sample-room fallback, but label it in the UI.
- **Real-room alignment:** verify that the fire, alarm, extinguisher and doors land on real
  surfaces in 3+ different real rooms. Fix `RoomGeometry` and `RoomExitScenario` placement edge
  cases (small rooms, doors in corners, cluttered floors).
- **On-headset tuning:** frame rate, particle counts, panel readability and comfort.

**Named modules:** `RoomLoadDiagnostics` (structured load report shown in the HUD and logs).

**Builds on:** `Assets/Script/MRUK/StartupRoomScan.cs`, `Assets/Script/Drill/RoomGeometry.cs`,
`Assets/Script/Drill/RoomExitScenario.cs`, `Assets/Script/Drill/RoomVisuals.cs`,
[scene-fixes.md](scene-fixes.md).

**Done when:** the drill loads the real room on at least one of our headsets without the
fallback, and placement looks right in 3 rooms.

**Open questions:** if the refusal turns out to be device- or account-specific, do we document a
workaround and move on?

---

## Phase 2: Front Door

**Goal:** turn the single-drill demo into an application with a home screen and a flow.

**Scope**
- **`AppFlow`**: a state machine: Boot → Room Check → Home → Scenario Select → Briefing → Drill →
  Debrief → History / Settings → Home. `DrillGameManager` becomes the Drill state instead of
  owning the whole app.
- **`MainMenu`**: head-following home panel built on `HeadFollowPanel` and `TextPanel`, with
  controller ray or poke selection.
- **`ScenarioSelect`**: lists scenarios from `ScenarioCatalog` (one entry until phase 5).
- **`SettingsStore`**: difficulty (time limit, fire growth), comfort (reduced strobe, haptics
  strength), handedness for the wrist panel, and audio volume. Persisted locally.
- **`PlayerProfile`**: a name or ID attached to each drill, for reports (phase 7).
- **Room Check screen**: shows what was loaded (rooms, doors, furniture count) before a drill,
  using `RoomDebugHud` data.

**Builds on:** `Assets/Script/Drill/DrillGameManager.cs`, `Assets/Script/Drill/DrillHud.cs`,
`Assets/Script/Common/HeadFollowPanel.cs`, `Assets/Script/Common/TextPanel.cs`,
`Assets/Script/Drill/ControllerInput.cs`.

**Done when:** a user can launch the app, pick the drill, change a setting, run it, see the
debrief and return home without restarting.

**Open questions:** do we want hand tracking for menus in v2, or controllers only?

---

## Phase 3: Eyes (inspired by A4)

**Goal:** the app sees the real room as well as the scan. It finds real safety equipment and
hazards with object detection on passthrough camera frames, and the drill uses what it finds.

**Scope**
- **`CameraFeed`**: from A4's `A4CameraFrameProvider`. It reads Passthrough Camera Access
  frames: a GPU texture for inference, and a CPU snapshot when needed.
- **`ObjectDetector`**: Unity Inference Engine (`com.unity.ai.inference`) running a YOLO-class
  ONNX model on the GPU every N frames. Classes of interest: fire extinguisher, exit sign, fire
  alarm, door, smoke detector, plus hazards (space heater, power strip, clutter blocking a door).
  Model choice (COCO vs a fine-tuned safety set) is decided in the phase doc.
- **`DetectionProjector`**: turns a 2D box into a 3D world point, using the camera pose and
  intrinsics plus an MRUK raycast against the room (later, Environment Depth from phase 4).
- **`RealObjectRegistry`**: merges detections over time into stable, labelled real objects
  with confidence, and de-duplicates them against MRUK anchors.
- **Drill use:**
  - Place the drill's extinguisher and alarm on the *real* ones when they are found, and fall
    back to virtual placement when not.
  - Score "went to the real extinguisher / real alarm".
  - A pre-drill **Room Safety Check** lists what was found and what is missing ("no
    extinguisher seen in this room").
- **Stretch:** send one snapshot to the LLM through `AIGatewayHelpers` for a short written
  hazard summary in the Room Check screen. Text only, no voice coach.

**Builds on:** `A4CameraFrameProvider.cs` (on `assignment/a4`), `AIGatewayHelpers.cs`,
`Assets/Script/Drill/RoomGeometry.cs`, `Assets/Script/Drill/FireExtinguisher.cs`,
`Assets/Script/Drill/FireAlarmStation.cs`.

**Done when:** a real extinguisher in view is detected, anchored within ~20 cm, and used as the
drill's extinguisher position, at a frame rate that stays comfortable on Quest 3.

**Open questions:** which model and input size fit the frame budget? Do we run detection only
during the Room Check, or also live during the drill?

---

## Phase 4: Hidden Fire

**Goal:** virtual fire, smoke and props are hidden correctly behind real furniture and people.

**Scope**
- **`OcclusionSetup`**: enable Meta Environment Depth (`EnvironmentDepthManager`), with
  hard or soft occlusion. The choice is made in the phase doc.
- Occlusion-aware materials for the particles (fire, smoke, embers), props and room visuals.
  Code-generated materials in `ProceduralAssets` need occlusion shader variants.
- Reuse depth in `DetectionProjector` (phase 3) for better 3D placement.
- Performance pass: depth plus particles plus detection within the frame budget.

**Builds on:** `Assets/Script/Drill/ProceduralAssets.cs`, `Assets/Script/Drill/FireHazard.cs`,
`Assets/Script/Drill/SmokeLayer.cs`, `Assets/Script/Drill/Atmosphere.cs`.

**Done when:** fire behind a real couch is hidden by the couch in the headset view, with no
visible flicker at the edges that would break the illusion.

**Open questions:** do we also occlude the user's hands and body?

---

## Phase 5: New Drills

**Goal:** several scenarios and more equipment, all through the existing `IDrillScenario`
contract.

**Scope: scenarios**
- **`KitchenGreaseFireScenario`**: a pan fire. Using water makes it worse; the right move is
  the lid or the fire blanket, then leave.
- **`SmokeCorridorScenario`**: heavy smoke from the start. Stay low, feel your way along the
  wall, and count the doors.
- **`BlockedExitScenario`**: the nearest exit is blocked, so the user must choose the
  secondary route.
- **`AssistPersonScenario`**: a virtual person needs help or must be told to leave. This tests
  whether the user alerts others.

**Scope: equipment**
- **`FireBlanket`**, **`EmergencyLighting`** (lights that come on as the room darkens),
  **`RefugePoint`** (a wait point when no exit is possible), and **`HoseReel`** (optional).

**Scope: framework**
- **`ScenarioCatalog`**: a registry of scenarios with title, difficulty, room requirements and
  "can this room host it?" checks. It feeds `ScenarioSelect` (phase 2).
- **Scoring per scenario**: `DrillScorer` gains scenario-specific rules, while keeping one score
  out of 100 and one debrief layout.
- Pull hazard pieces shared between scenarios out of `RoomExitScenario` where needed.

**Builds on:** `Assets/Script/Drill/IDrillScenario.cs`, `Assets/Script/Drill/RoomExitScenario.cs`,
`Assets/Script/Drill/DrillScorer.cs`, `Assets/Script/Drill/FireHazard.cs`,
`Assets/Script/Drill/ExitDoor.cs`.

**Done when:** at least 3 scenarios are selectable and playable end to end, each with its own
scoring rules and tips.

**Open questions:** which two scenarios come first? Should the kitchen scenario require a
kitchen-like room (detected counter or appliance)?

---

## Phase 6: Many Rooms

**Goal:** evacuation across connected scanned rooms, from the room you are in to a real exit.

**Scope**
- **`RoomTracker`**: knows which room the user is in, based on
  [mruk-multiroom.md](mruk-multiroom.md). It handles doorway drift with hysteresis.
- **`EvacuationRoute`**: a NavMesh built at runtime on the MRUK floors
  (`com.unity.ai.navigation` is already installed), linked through doors. It computes the primary
  and secondary routes to the exit.
- **`RouteGuidance`**: optional floor arrows and exit signs. They are turned off in assessed
  runs and on in practice runs.
- **Cross-room hazards**: fire in one room and smoke spreading into the next, with a hot door
  between them.
- Finish the measurement procedure that `mruk-multiroom.md` left pending.

**Builds on:** [mruk-multiroom.md](mruk-multiroom.md), `Assets/Script/MRUK/StartupRoomScan.cs`,
`Assets/Script/Drill/RoomGeometry.cs`, `Assets/Script/Drill/ExitDoor.cs`.

**Done when:** in a two-room scan, the user starts in room A and the drill ends correctly when
they leave through the exit in room B.

**Open questions:** how do we mark which door is the building exit (user picks it in Room Check,
or detected exit sign from phase 3)?

---

## Phase 7: Debrief+

**Goal:** every drill leaves a record, and people (or an organisation) can see progress over
time.

**Scope**
- **`DrillRecord`**: score, outcome, timeline, measurements, scenario, room summary, profile
  and app version. It is the serialisable form of v1's `ScoreReport`.
- **`DrillHistory`**: local JSON store under `Application.persistentDataPath`.
- **History screen**: past drills, a score trend, and the weakest skill ("you rarely check doors").
- **`ReportExporter`**: JSON and CSV export, pulled with `adb` or shared from the headset.
- **Later:** an optional web dashboard for an organisation (it would need a backend, so it is
  decided in the phase doc).

**Builds on:** `Assets/Script/Drill/DrillScorer.cs` (`ScoreReport`), `Assets/Script/Drill/DrillLog.cs`,
`PlayerProfile` (phase 2).

**Done when:** after three drills the History screen shows all three with a trend, and an
export file opens in a spreadsheet.

**Open questions:** what privacy rules apply to storing names? Is a profile ID enough?

---

## Phase 8: Field Test

**Goal:** evidence that the drills teach the right behaviour, and score weights tuned from data.

**Scope**
- **Study protocol** (`docs/phases/08-field-test.md`): consent, a pre-brief, the task script,
  questionnaires (SUS, presence, and a short fire-knowledge quiz before and after), and an
  interview.
- **Session logging toggle**: a detailed telemetry export per participant (built on phase 7
  records).
- 5–8 participants, ideally in their own rooms.
- Retune `ScenarioSettings` (fire growth, smoke timing) and the `DrillScorer` weights. Then
  record the before and after values with the reasoning.

**Done when:** the study is run, the findings are written up, and the tuned weights are merged.

**Open questions:** is ethics or IRB approval needed for the course or for publication?

---

## Phase 9: Real Props (polish)

**Goal:** it looks and sounds like a finished product.

**Scope**
- Replace the `ProceduralAssets` placeholders with real models, textures and audio (fire,
  extinguisher, alarm, siren, crackle). Gameplay code must not change.
- **Accessibility and comfort:** reduced flashing, subtitles for audio cues, seated mode and
  colour-safe danger cues.
- Release build settings, app icon and a store-style description.
- Final presentation and demo video. Reuse the structure of [v1-presentation.md](v1-presentation.md).

**Done when:** a release build is installed on a clean headset and the full demo runs end to end.

---

## Cross-cutting

- **Folder and namespace layout:**

  | Folder | Namespace | Holds |
  | --- | --- | --- |
  | `Assets/Script/App` | `MRExitReady.App` | `AppFlow`, `MainMenu`, `SettingsStore`, `PlayerProfile` |
  | `Assets/Script/Vision` | `MRExitReady.Vision` | `CameraFeed`, `ObjectDetector`, `DetectionProjector`, `RealObjectRegistry` |
  | `Assets/Script/Drill` | `MRExitReady.Drill` | manager, scorer, hazards, equipment (as in v1) |
  | `Assets/Script/Scenarios` | `MRExitReady.Scenarios` | `IDrillScenario` implementations, `ScenarioCatalog` |
  | `Assets/Script/Rooms` | `MRExitReady.Rooms` | `RoomTracker`, `EvacuationRoute`, `RouteGuidance` |
  | `Assets/Script/Reports` | `MRExitReady.Reports` | `DrillRecord`, `DrillHistory`, `ReportExporter` |
  | `Assets/Script/MRUK`, `Common` | as in v1 | scan, debug and shared UI helpers |

- **Built at runtime:** keep the v1 rule of building props from code against the scanned room,
  with no hand-placed scene objects that have to match a room.
- **Logging:** use `TaggedLog` with one tag per area (`ExitReady-Scan`, `ExitReady-Drill`,
  `ExitReady-Vision`, …), readable with `adb logcat`.
- **Performance budget:** hold 72 fps on Quest 3. Each phase doc states its cost (detection,
  depth and particles are the big ones).
- **Testing:** test in the Editor with the MRUK sample room (Mock HMD / XR Simulator). Every
  phase is checked on a real headset before merging.
- **Secrets:** never in serialized fields or tracked files (see phase 0).
- **Versions** are pinned in the README (Unity 6000.3.25f1, Meta XR SDK 207, MRUK 207.0.1,
  URP 17.3). Upgrade them only in a dedicated PR.

## Parking lot

Ideas we discussed that are deliberately *not* in v2. Move one into a phase only by editing this
doc.

- AI voice coach: a spoken briefing and debrief, built on the A3/A4 talking-cube pipeline.
- Multiplayer or instructor-led drills (an instructor spawns hazards live).
- A5 content: there is no A5 branch yet. Revisit if one lands.
- Building-scale scans beyond what Space Setup supports.
