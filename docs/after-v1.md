UPDATE 2: ExitReady v2, from a single drill to an app

Notes: v1 worked as a demo of the core idea (your room, your doors, one fire, a score out of 100), but in the v1 presentation we listed a lot of open problems. The headset kept refusing our app's room query, so most demos ran in MRUK's sample room and the fire didn't line up with the real furniture. There was only one scenario, all the props and effects were placeholders built in code, nothing was hidden behind real objects, the scoring weights were guesses, and nobody outside the team had tried it. v2 was about turning that demo into an actual application and working through that list in a planned order. The v3 we're submitting was rebuilt on top of the design we landed on here.


Planning v2:
Before writing any code we wrote a full plan (docs/v2-plan.md) and gave every phase a name, so all three of us could talk about the same thing without confusion:
0. Groundwork: clean up the repo, get API keys out of tracked files
1. Solid Ground: get the drill running in the real room, reliably
2. Front Door: an actual app around the drill (menu, drill select, settings)
3. Eyes: object detection on the passthrough camera (e.g. find the real extinguisher)
4. Hidden Fire: occlusion, so fire hides behind real furniture
5. New Drills: more scenarios and equipment
6. Many Rooms: evacuation across connected rooms
7. Debrief+: saving runs and exporting them
8. Field Test: testing with people outside the team
9. Real Props: real models and sound

Each phase had a goal, the classes we expected to write, the v1 files it builds on, and a "done when" check. The idea was to keep the structure fixed but plan each phase in detail only when we actually started it. We also added a docs index so anyone picking the project up on another machine could find everything.

We then sequenced the phases against the two milestones: everything the demo and presentation depend on first (Dec 15), then what the report and evaluation need (Dec 23), with polish and research features like occlusion as stretch goals.


Key Decisions:
1. Work split: Devansh leads the build, Shivank leads the report, evaluation and data side, Samuel leads the presentation, video and user guide. Everyone helps test on the headset.
2. No talking character. We had talked about an AI voice coach for the briefing and debrief, but decided it wasn't the point of the project and parked it.
3. Object detection on its own track. Nothing in the core drill needs the camera, and the Inference Engine package we'd use for detection changes the Android activity the app launches with. So we kept detection separate from the drill build, to be tested on its own instead of mixed into everything else.
4. A labelled sample-room fallback. The app always tries the real room first. If a device can't provide one, it runs in MRUK's sample room and says so on the briefing, so the drill is never blocked and it's always clear which mode you're in.
5. Every new drill goes through the existing scenario interface (IDrillScenario) instead of being written as a separate mode, so it gets the same scoring, HUD and debrief for free.


What we built:

Groundwork
- API keys now load from a git-ignored AppSecrets asset instead of a field in the scene.
- Removed old leftovers from the scene (test cube, old canvas, unused building blocks), with an editor menu item that does the cleanup.

Knowing the room (RoomNav)
We wrote RoomNav, one shared helper that every drill can use. It builds a NavMesh at runtime from the MRUK scan (floor is walkable, furniture is an obstacle) and answers questions like "where's a clear patch of floor?", "where can I stand next to this door?" and "how long is the shortest way out?". Two things used it right away: the extinguisher always lands on open floor now, and the debrief compares the route you actually walked with the shortest NavMesh route ("Direct route out" vs "Long way round").

More drills
We added a ScenarioCatalog and a drill picker on the briefing panel (flick the thumbstick left/right), and four new drills on top of the original room exit:
- Smoke-filled room: same layout, but the fire is already too big to fight and the smoke drops below head height in about ten seconds, so you crouch the whole way out.
- Small fire, fight or flee: the fire starts small and grows slowly. Putting it out passes, leaving also passes, but spraying with the fire between you and the exit costs you a line in the debrief.
- Trapped, the door is hot: every door is hot. Block the gap with a towel, call 911 on a phone, signal at the window and wait for rescue.
- Multi-room evacuation: needs two or more scanned rooms. Doors are matched across rooms, the nearest exit is blocked, and you go through the next room to an EXIT sign, with separate smoke per room.
To support these we added a general Grabbable (pick things up with grip), sealing a door, smoke that fills at different rates, and two new outcomes in the scorer (Put out, Rescued).

Making it feel like a real fire
- Surprise ignition: the drill says "Drill armed", then nothing for a random 5 to 15 seconds, then the fire breaks out. The clock and scoring start at ignition.
- Less on screen: just a small timer low in your view and a one-line warning when needed. Instructions and the checklist moved to the left wrist (B/Y to show).
- Better smoke: wispy smoke particles, a rolling edge along the bottom of the smoke layer, haze that thickens as it comes down, and a tint that gets darker the deeper your head is in it.


What went wrong, and how we fixed it:
1. The fire gave itself away. In v1 the fire was there the moment you pressed start, so people already knew where to look and what to do. Fix: surprise ignition. The whole scenario stays dormant (nothing can be pulled, opened or scored) until the fire actually starts.
2. Props spawning inside furniture. The extinguisher sometimes ended up inside a couch or table in cluttered rooms. Fix: RoomNav's safe-spot search, which rejects anything outside the room or inside a furniture volume.
3. The Guardian grid kept popping up mid-drill, which completely breaks the moment. Fix: the app asks the system to hide the boundary while it runs (it's a passthrough app, so you can still see the real room).
4. Debug panels opening by accident. The MRUK debug views opened on a stick click, which happened all the time while flicking the stick to pick a drill. Fix: they now need a one-second hold (HoldButton).
5. The HUD was blocking the view. The big warning strip and instruction panel covered exactly what you needed to see in smoke. Fix: timer-only HUD, everything else on the wrist.
6. Smoke looked like a flat grey sheet. Fix: procedural puff texture and the rolling fringe/haze described above.
7. Room-load refusal on the test headset. On that device the system refused our room query even with permissions granted. Instead of letting that block the drill, we made the startup handle it cleanly: load the stored room, open Space Setup if that fails, retry, and otherwise switch to the labelled sample room. This is also what pushed v3 towards placing the exit and route markers directly on the floor.


Key Files in ExitReady v2:
- DrillGameManager.cs: owns the whole drill flow, from waiting for the scan, briefing and drill select, "armed", the calm period before ignition, the active drill, the slow-motion ending, to the debrief. It also builds the NavMesh once per room and hides the boundary.
- IDrillScenario.cs and ScenarioCatalog.cs: the contract every drill implements (setup, tick, objectives, ignite, freeze, teardown) and the list the drill picker reads from. Adding a drill is one class plus one line in the catalog.
- RoomExitScenario.cs: the original v1 drill, now also the base class for the smoke-filled and small fire drills through hooks (AdjustSettings, OnTick, OnFireOut, OnFreeze).
- TrappedScenario.cs and EvacuateScenario.cs: the two biggest new drills. Evacuate handles matching doors between rooms and placing smoke and fire per room.
- RoomNav.cs: runtime NavMesh, safe-spot search, approach points next to objects, shortest path length, and tabletop poses for later drills that need a real table.
- DrillScorer.cs: score out of 100, outcomes (Escaped, Hot door, Timed out, Put out, Rescued), timeline, measurements and tips for the debrief.
- SmokeLayer.cs and FireHazard.cs: the smoke volume coming down from the ceiling and the layered fire that grows and shrinks when sprayed.
- StartupRoomScan.cs: loads the stored room, opens Space Setup if that fails, retries, and falls back to the sample room.


What carried into v3:
v3 was rebuilt in a fresh project layout rather than continuing this codebase, but it keeps the v2 design. The drill list comes from this plan (kitchen grease fire, smoke corridor, blocked exit, assist an occupant, plus new ones), the core loop is the same (alarm, extinguisher, hot/cool doors, stay low in smoke, +40 for getting out), and the later phases of the plan are built out there: real models and fire effects (Real Props), saved runs with replay and run comparison (Debrief+), and the study setup with telemetry for evaluation (Field Test). Point 7 is also why v3 has you point at the floor to place the exit and route markers, instead of depending on MRUK finding the doors.
