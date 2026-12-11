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
- **A5** (branch `assignment/a5`, on top of A4; local to Devansh, not pushed) is a talking dog:
  voice → LLM with a multi-round tool loop → voice. The dog reads the MRUK room, walks on a
  runtime NavMesh built from the scan, and builds voxel models on real tables. The navigation
  and placement code is ported into `RoomNav` (phase 1); the dog and the voice parts are not
  used in v2. See
  [reference/a5-talking-dog.md](reference/a5-talking-dog.md).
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
| Object detection on passthrough frames (inspired by A4) | A5's voxel building (assignment-specific) |
| Room navigation from A5 (`RoomNav`) | |
| Occlusion with Environment Depth | |
| Multi-room evacuation routes | |
| More scenarios and equipment | |
| Reporting and exports | |
| User testing and score tuning | |

---

## Final project deadlines (Dec 15 and Dec 23)

v2 is also our course final project, and it has two deadlines:

- **Dec 15: demo video and presentation.** The build has to be demo-ready by the evening of
  **Dec 13** (feature freeze), so Dec 14 is free for recording, editing and rehearsing.
- **Dec 23, 11:59 pm: technical report, code and evaluation.** Work after Dec 15 goes into the
  report and the code submission, not the video.

That leaves about two and a half days of build time before the demo, so every phase has a **cut**
in the [status table](#status):

- **Dec 15 must**: in the demo build by Dec 13, or the video and presentation don't hold together.
- **Dec 23**: built Dec 16–20, for the report, the evaluation and the code submission.
- **stretch**: only if everything else is done. Otherwise it goes in the report and video as
  future work.

### Deliverables

| Deliverable | Points | Due | Owner | What it needs from the build |
| --- | --- | --- | --- | --- |
| Technical report (PDF, >1500 words, screenshots) | 12 (incl. 4 for code) | Dec 23 | Shivank | Architecture notes and screenshots from Devansh |
| ↳ Motivation and goal | 2 | Dec 23 | Shivank | Reuse [v1-pitch.md](v1-pitch.md) |
| ↳ Design and implementation write-up | 3 | Dec 23 | Shivank, Devansh reviews | Diagrams of `AppFlow`, `RoomNav`, scoring; user experience section from Samuel's user guide |
| ↳ Code: GitHub repo and README for running it | 4 | Dec 23 | Devansh | Clean `main` and README |
| ↳ Reflection: work split (plan vs. actual) | 0.5 | Dec 23 | Shivank | This doc's status table and owners are the record |
| ↳ Reflection: evaluation (≥3 people new to the project) | 1.5 | Dec 23 | Shivank | The Dec 13 demo build, or a later one if it's stable |
| ↳ Acknowledgements and citations | 1 | Dec 23 | Samuel | Asset/model/code list (see below) |
| Demo video | 8 | **Dec 15** | Samuel | Devansh records headset footage |
| ↳ Working demo and use cases | 4 | **Dec 15** | Samuel | Dec 13 demo build |
| ↳ Failure cases and limitations | 2 | **Dec 15** | Samuel | Devansh lists known failures (e.g. room-load refusal, no occlusion) |
| ↳ Narrative: voice-over and annotations | 2 | **Dec 15** | Samuel | — |
| Presentation slides (pass/fail; required) | — | **Dec 15** | Samuel | Title, updates since FP2, demo, reflection, acknowledgements |
| Presentation run-sheet and rehearsal | — | **Dec 15** | Samuel | Who says what, timings (2 / 5 / 3 min), hand-offs |
| Live demo in the presentation (bonus) | +1 | **Dec 15** | Devansh | A known-good room and a fallback video |

**Running acknowledgements list:** anyone who adds an asset, model, dataset, package, tutorial
or code snippet adds a line to `docs/acknowledgements.md` the same day. Samuel owns the file and
turns it into the final slide and the report section.

**Updates since FP2:** Samuel keeps a short list in `docs/fp2-updates.md` of FP2 feedback and
what we changed for it. It feeds the slides and the report.

**User guide:** Samuel writes `docs/user-guide.md`, a plain-language guide for a first-time
player: putting the headset on, Space Setup, controls, what each scenario asks, and how to read
the score. The evaluation sessions, the video narration and the report's user-experience section
all reuse it.

### Who does what

This is the general split, not a wall: everyone helps across all of it (testing on the headset,
reviewing the report, rehearsing the demo). The owner of an item leads it and makes sure it
lands. Devansh leads the technical build. Shivank leads the report, the evaluation and the data
side. Samuel leads the presentation, the video and the user-facing guides.

| Person | Build work | Deliverables |
| --- | --- | --- |
| **Devansh** | Phases 0, 1, 2, 3, 5 (and 4, 6 if there's time): A4/A5 import, secrets, `RoomNav`, real-room loading, `AppFlow`, detection, new scenario | Code repo and README, headset footage, live demo, technical review of the report |
| **Shivank** | Phase 8: study protocol, questionnaires, running sessions, analysis. Phase 7 light: CSV/JSON export of `DrillRecord` (Devansh provides `DrillRecord`). Phase 9 light: find free models and sounds (extinguisher, alarm, fire audio) with licences and import them into Unity | Technical report (owner and editor), evaluation chapter |
| **Samuel** | In-app text: briefing and tip wording for each scenario, debrief wording, menu labels (Devansh wires them in) | Slides, presentation run-sheet and rehearsal, demo video (storyboard, voice-over, edit, failure-case segment), user guide, participant pre-brief script for the evaluation, acknowledgements, FP2 updates list |

### Schedule

**Sprint to Dec 15 (video and presentation)**

| Dates | Devansh | Shivank | Samuel |
| --- | --- | --- | --- |
| Dec 11–12 | Phase 0 (keys out of tracked files, A5 code in); Phase 1 real-room load or labelled fallback; `RoomNav` placement | Report outline; evaluation protocol; find a few models and sounds | FP2 updates list; slide skeleton; video storyboard and script; user guide draft |
| Dec 13 | `SmokeFilledRoomScenario`; the two-drill select on the briefing panel; on-headset fixes. **Feature freeze in the evening** | Import assets by noon if ready (otherwise skip); pilot test with 1 person, note what breaks | Voice-over draft; scenario briefing text; acknowledgements list |
| Dec 14 | Record headset footage, including failure cases; set up the live demo in a known-good room | Film third-person footage of someone playing; write the reflection points for the slides | Edit the video; finish the slides; presentation run-sheet; full team rehearsal in the evening |
| Dec 15 | **Live demo**; fallback: the video | Present own section | **Video and slides done; present** |

**After the presentation, to Dec 23 (report, code, evaluation)**

| Dates | Devansh | Shivank | Samuel |
| --- | --- | --- | --- |
| Dec 16–18 | Phase 7 `DrillRecord`; Phase 3 extinguisher detection (if feasible); fixes from presentation feedback | Run ≥3 evaluation sessions (Samuel pre-briefs); `DrillRecord` export | Participant pre-briefs; user-experience section for the report; acknowledgements section |
| Dec 19–21 | Code cleanup; README; architecture notes and screenshots for the report | Write the report; evaluation results | Review the report for readability; captions and figures |
| Dec 22 | Technical review of the report | Final report PDF | Check every link opens |
| Dec 23 | Check the repo link | **Submit all four links** (video and slides from Dec 15) | Check that the instructor and TAs can open each link |

---

## How to use this plan

1. **Three parallel tracks, one owner per phase** (see the Owner column). Within a track, go in
   order. Phases marked *stretch* wait until the *must* phases are done.
2. **When a phase starts**, write `docs/phases/<nn>-<name>.md` (for example
   `docs/phases/01-solid-ground.md`) with the detailed design, tasks and decisions. That doc goes
   in depth; this one stays short. Add it to [docs/README.md](README.md).
3. **Branches:** `feature/v2` is the integration branch. Each phase gets `v2/<name>` (for example
   `v2/solid-ground`) off `feature/v2`, merged back by PR when its *Done when* is met.
4. **Update the status table below** when a phase starts and ends.
5. Names in **bold code** (`LikeThis`) are the planned class or module names. Rename them if
   needed, but update this doc when you do.

### Status

| # | Phase | Owner | Cut | State | Phase doc |
| --- | --- | --- | --- | --- | --- |
| 0 | Groundwork | Devansh | Dec 15 must (keys out, A5 in; scene split can wait) | in progress (`v2/demo-sprint`) | — |
| 1 | Solid Ground (+ `RoomNav`) | Devansh | Dec 15 must (real room or labelled fallback) | in progress: `RoomNav` built, needs headset test | — |
| 2 | Front Door | Devansh | Dec 15: two-drill select panel only; rest Dec 23 | in progress: drill select built | — |
| 3 | Eyes | Devansh | Dec 23, if feasible (extinguisher only) | not started | — |
| 4 | Hidden Fire | Devansh | stretch | not started | — |
| 5 | New Drills | Devansh | Dec 15 must (`SmokeFilledRoomScenario`) | in progress: smoke-filled room tested; small fire, trapped, multi-room built, need headset test | — |
| 6 | Many Rooms | Devansh | stretch | not started | — |
| 7 | Debrief+ | Devansh (`DrillRecord`), Shivank (export) | Dec 23 (record and export only) | not started | — |
| 8 | Field Test | Shivank | Dec 23 (≥3 people; 1 pilot by Dec 13) | not started | — |
| 9 | Real Props | Shivank (sourcing and import), Devansh (swap-in) | stretch (a few assets by Dec 13 if ready) | not started | — |

**Order rationale:** first make the drill work in the *real* room (1), then build the shell that
everything else plugs into (2). Then add the headline new capability, detection (3), followed by
realism (4), content (5, 6) and evaluation (7, 8). A light Field Test pass after phase 2 is
encouraged, so feedback arrives early. `RoomNav` (from A5) is built in phase 1 because phases 1,
5 and 6 all use it.

---

## Phase 0: Groundwork

**Goal:** a clean v2 branch that holds the v1 drill code, the A4 code and the reusable A5 code,
with no secrets and with docs everyone can find.

**Scope**
- **A4 code: moved to phase 3.** Cherry-picking `c0f9655` adds `com.unity.ai.inference`, whose UI
  dependency switches the Android activity. That's too risky before the Dec 15 demo and nothing in
  the demo needs the camera. Phase 3 brings it in as `Assets/Script/Vision/CameraFeed.cs`.
- **A5 code: ported, not copied.** Its navigation and placement became `RoomNav`
  (`Assets/Script/Rooms`). The dog, its voice pipeline and the voxel tools are not part of v2.
- **Assignment leftovers:** `A3TalkingCube` and the A1 `TemplateInteraction` script are deleted;
  their inactive scene objects are removed with *ExitReady > Remove Assignment Leftovers*.
- **Manifest:** add `horizonos.permission.HEADSET_CAMERA` (needed by A4's camera code; v2 lacks
  it). A5 also switched the activity to `AppUIGameActivity`, pulled in by the Inference Engine
  package's UI dependency. Test on the headset before keeping that change.
- **Secrets:** rotate the leaked gateway key. Move keys into a git-ignored `AppSecrets` asset
  (or a file under `StreamingAssets/` listed in `.gitignore`), and never into serialized scene
  fields. Done: `MRExitReady.App.AppSecrets` reads `Assets/Resources/AppSecrets.asset`
  (git-ignored). Rotating the leaked key is still a manual step.
- **Scenes:** split `SampleScene` into `Boot` (rig, passthrough, MRUK, app flow) and `Drill`
  (or keep one scene with clear roots; decide in the phase doc). Delete the inactive
  assignment leftovers listed in the README once the history note is kept.
- **Folder layout:** create `Assets/Script/{App,Vision,Drill,Scenarios,Rooms,Reports}` (see
  [Cross-cutting](#cross-cutting)).
- **Repo hygiene:** check that `.gitignore` covers `.utmp/`, `Library/` and the build output,
  and note in the README that the project should not live in an iCloud-synced folder, because
  evicted files stall git.

**Builds on:** `README.md`, `.gitignore`, `Assets/Script/AIGatewayHelpers.cs`, A5's `A5DogWorld.cs`.

**Done when:** `feature/v2` builds and runs the v1 drill on the headset, the A4 camera preview
works, and no key is in a tracked file.

**Open questions:** one scene or two? (Decided: no talking cube, no dog; the gateway helper stays
for phase 3.)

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
- **`RoomNav`** (from A5's `A5DogWorld`): one shared module in `Assets/Script/Rooms` for
  - a NavMesh built at runtime with MRUK `SceneNavigation` (floors walkable, furniture as
    obstacles),
  - safe-spot search: a floor point that is in the room and not inside a furniture volume
    (A5's `TryFindSpawn`),
  - approach points: a reachable spot beside an object, trying 8 directions (A5's `TryFindPath`),
  - tabletop pose and size for a table or counter (A5's `TryGetTabletop`).

  Use it to fix the placement edge cases above (cluttered floors, props inside furniture), so
  phases 5 and 6 inherit it.
- **On-headset tuning:** frame rate, particle counts, panel readability and comfort.

**Named modules:** `RoomLoadDiagnostics` (structured load report shown in the HUD and logs),
`RoomNav`.

**Builds on:** `Assets/Script/MRUK/StartupRoomScan.cs`, `Assets/Script/Drill/RoomGeometry.cs`,
`Assets/Script/Drill/RoomExitScenario.cs`, `Assets/Script/Drill/RoomVisuals.cs`,
[scene-fixes.md](scene-fixes.md), A5's `A5DogWorld.cs`.

**Done when:** the drill loads the real room on at least one of our headsets without the
fallback, placement looks right in 3 rooms, and `RoomNav` returns a path from the user to each
exit door.

**Open questions:** if the refusal turns out to be device- or account-specific, do we document a
workaround and move on? For the Dec 15 demo, a labelled sample-room fallback is acceptable
if the real room still won't load; it then goes in the video's limitations segment.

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
  hazard summary in the Room Check screen. Text only, no voice coach. Give the LLM the room as
  structured data too: A5's `get_scene_candidates` already turns MRUK anchors into IDs,
  distances, positions relative to the user and nearby-object relations, so extend it with
  `RealObjectRegistry` detections.
- **Final cut (Dec 23, after the demo):** fire extinguisher class only, detected during Room Check. The rest of
  the class list is future work.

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
  the lid or the fire blanket, then leave. The pan sits on a real table or counter using
  `RoomNav`'s tabletop pose.
- **`SmokeCorridorScenario`**: heavy smoke from the start. Stay low, feel your way along the
  wall, and count the doors.
- **`BlockedExitScenario`**: the nearest exit is blocked, so the user must choose the
  secondary route.
- **`AssistPersonScenario`**: a virtual person needs help or must be told to leave. This tests
  whether the user alerts others. A person walking on the `RoomNav` NavMesh needs only a follow
  behaviour, not a new navigation system.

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
`Assets/Script/Drill/ExitDoor.cs`, `RoomNav` (phase 1).

**Done when:** at least 3 scenarios are selectable and playable end to end, each with its own
scoring rules and tips.

**Final cut (Dec 15 demo):** one new scenario, **`SmokeFilledRoomScenario`** (the plan's
smoke scenario, in one room): the same layout as the room exit drill, but the fire is already too
big to fight and the smoke banks down below head height in about 10 seconds, so the user has to
crouch the whole way out. It's a subclass of `RoomExitScenario` (hooks: `AdjustSettings`,
`OnTick`), listed in `ScenarioCatalog` (`Assets/Script/Scenarios`), and picked with the thumbstick
on the briefing panel.

**Added Dec 11 (pending headset test):** three more drills, all in `ScenarioCatalog`:
- **`SmallFireScenario`** ("Small fire: fight or flee"): the fire starts small and grows slowly.
  Putting it out is a pass (`DrillOutcome.PutOut`) and so is leaving. Spraying with the exit in
  front of you costs a debrief line.
- **`TrappedScenario`** ("Trapped: the door is hot"): every door is hot and the fire is outside the
  room. Block the door gap with a towel, call 911 on a phone (hold it to your ear), and signal at a
  real or drawn window, then wait. Rescue gives `DrillOutcome.Rescued`; opening a hot door fails.
- **`EvacuateScenario`** ("Multi-room evacuation"): needs two or more scanned rooms joined by a
  door. The user's nearest way out is blocked, so they go through the next room(s) to an EXIT sign.
  Internal doors are propped open, the door to a fire room is hot, and each room has its own smoke.
- Shared pieces: `Grabbable` (pick up with grip), `ExitDoor.Seal`, `SmokeLayer.Rate`, and the
  `DrillScorer` additions `Finish`/`AddLine`/`TimeoutLabel`. `RoomExitScenario` gained the
  `OnFireOut` and `OnFreeze` hooks.

**Open questions:** which two scenarios come first? Should the kitchen scenario require a
kitchen-like room (detected counter or appliance)?

---

## Phase 6: Many Rooms

**Goal:** evacuation across connected scanned rooms, from the room you are in to a real exit.

**Scope**
- **`RoomTracker`**: knows which room the user is in, based on
  [mruk-multiroom.md](mruk-multiroom.md). It handles doorway drift with hysteresis.
- **`EvacuationRoute`**: extends `RoomNav`'s NavMesh (phase 1, from A5) across rooms, linked
  through doors. It computes the primary and secondary routes to the exit.
- **Route efficiency score**: compare the path the user walked with the shortest route. Done
  early for a single room: the debrief shows "Direct route out" or "Long way round" (no points)
  from `RoomNav.PathLength`.
- **`RouteGuidance`**: optional floor arrows and exit signs. They are turned off in assessed
  runs and on in practice runs.
- **Cross-room hazards**: fire in one room and smoke spreading into the next, with a hot door
  between them.
- Finish the measurement procedure that `mruk-multiroom.md` left pending.

**Builds on:** [mruk-multiroom.md](mruk-multiroom.md), `Assets/Script/MRUK/StartupRoomScan.cs`,
`Assets/Script/Drill/RoomGeometry.cs`, `Assets/Script/Drill/ExitDoor.cs`, `RoomNav`.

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
- **Final cut (Dec 23):** `DrillRecord` (Devansh) and the CSV/JSON export (Shivank), so the
  evaluation sessions produce data. The History screen is future work.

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
- 5–8 participants, ideally in their own rooms. **Final cut (Dec 23):** at least 3 people who
  don't know the project (the course minimum), run Dec 16–18 on the demo build (one pilot by Dec 13). Samuel
  runs the pre-brief with the user guide; Shivank runs the task, questionnaires and analysis. The
  score retuning below is future work unless the data clearly calls for it.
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
- Final presentation and demo video (Samuel). Reuse the structure of
  [v1-presentation.md](v1-presentation.md) and follow the course structure in
  [Deliverables](#deliverables).
- **Final cut:** only if ready by noon Dec 13 for the demo; otherwise after Dec 15. Shivank sources and imports a few real models and sounds (extinguisher,
  alarm, fire crackle), and lists each one in `docs/acknowledgements.md`. Everything else in this
  phase is future work.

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
  | `Assets/Script/Rooms` | `MRExitReady.Rooms` | `RoomNav`, `RoomTracker`, `EvacuationRoute`, `RouteGuidance` |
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

- AI voice coach or any talking character (spoken briefing, debrief Q&A, coaching during the
  drill). Decided against for v2.
- Multiplayer or instructor-led drills (an instructor spawns hazards live).
- A5's voxel building and table tools: assignment-specific. The navigation, placement and
  tool-loop parts moved into phases 0, 1, 5, 6 and 7.
- Building-scale scans beyond what Space Setup supports.
