# ExitReady

## Compare saved attempts

Run Install-Compare.cmd to update the Quest. In Run dashboard select a run and press Y. The app searches saved history in both directions, preferring matching conditions. Up/down changes only the second run. Press Y to return to the selected run. Differences are selected minus comparison. Context-only comparisons may differ in hazard, layout, mode or drill. Score differences require the same drill, platform, room mode and scoring protocol with grades on both records. Exit time requires two completed exits. The dashboard needs two readable run files.

## Assist an Occupant update

Use Install-Assist.cmd for the latest occupant placement build. The waiting character faces the headset. The planner prefers a clear side position away from both route branches in the start room and falls back to the junction when no candidate qualifies. Aim at the character and press a free controller trigger to alert them. This earns the 25 objective points. The dashboard tracks their arrival separately. The participant can leave while the character is still moving.

## Quest build with updated models

Run Install-Models.cmd to install Builds/Quest/ExitReady-Models.apk over USB. Try Standard Assessment to check the extinguisher and Assist an Occupant to see idle and walking animation. The grid planner controls movement, with root motion disabled.

For a source checkout on Windows, download [Fire Extinguisher Realistic by AK STUDIO ART](https://assetstore.unity.com/packages/3d/props/fire-extinguisher-realistic-230711) and [Survivalist character by Slayver](https://assetstore.unity.com/packages/3d/characters/survivalist-character-181470) in Unity Package Manager. Close Unity and run `python ImportModels.py` from this folder with the default Unity Asset Store cache. This extracts selected models, materials, textures and clips under the ignored Assets/ExitReady/Licensed folder and adapts the materials for URP. Do not commit the raw packages. Without these assets, the earlier model and procedural person remain available. The `-exitReadyModels` build flag requires both replacements.

## Building from a source checkout

Use Unity 6000.6.0f1 with Android Build Support, SDK, NDK and OpenJDK. Open the folder containing Assets, Packages and ProjectSettings.

Before running or building, obtain [Particle Pack Starter Assets](https://assetstore.unity.com/packages/vfx/particles/particle-pack-starter-assets-127325) through Unity. The source repository excludes the raw pack. In Unity's Project window, copy the URP materials MediumFlame01, SmokeLight and SmokeySteam01 and their referenced textures to `Assets/ExitReady/Resources/PackFX`. Keep the three material files directly inside that folder and verify their Base Map textures. The original selection includes MediumFlame01.tif, MediumFlame01Emission.tif, SmokePuff.png, SmokePuffNormal.tif and smokeysteam.tif. StudyWorld.ApplyPack loads the materials by name at runtime. Missing materials prevent the drill effects from initializing.

For a prebuilt demonstration, use the APK supplied separately with the release. The app bundles the required effects.

ExitReady offers eight Quest drills including Standard Assessment. The desktop preview uses a simulated building. Quest uses passthrough and saved Meta Quest Space Setup data for a physical, single-floor layout.

## Guided setup on Quest

Run Install-Guided.cmd. Stand at the start and select **Single room / point to exit** to reuse the saved scan. After a new scan the app also enters this mode. Point the right controller at clear floor 1.7 to 8 m away inside the current room. Leave space before the physical door. Press the right trigger to place the virtual exit there. Nearby detected frames can supply orientation and size only.

The planner checks both routes against the scanned floor and volumes. The alarm and extinguisher sit near the start. Confirm all markers and the Quest boundary visually. B lets you aim again, Y switches to manual setup and X returns home. A accepts the preview. Review the fire location, face the junction and press A again. Manual multi-room calibration remains separate.

## Quest exit interaction and classroom setup

Use the Core build (Unity batch flag `-exitReadyCore`). Start from a saved layout or place points normally. At the first marker in Single room, the left index trigger previews a course facing forward. It samples the floor footprint and rejects detected obstructions. Review both routes, the real surroundings and the Quest boundary before saving with A. Use Y to discard the preview and place manually. Saving replaces that mode's previous calibration.

During manual Exit placement, A uses your current position. The right index trigger instead suggests a point 0.85 m inside the nearest scanned door frame in the current room. If no frame qualifies, use a clear virtual exit location. Keep all interactions away from real doors and people. Multi-room requires Start and Exit in distinct MRUK rooms.

Press A at Start facing the junction and remain there for the three-second countdown. In every Quest drill, hold a free tracked controller within 30 cm of the exit pad for three continuous seconds. Keep the grip released. After COOL, press the index trigger near the pad in the exit room. Release and press again if you held the trigger early. Arrival alone never completes a Quest drill. The desktop preview still uses proximity.

In manual mode, Door Check adds a HOT decoy at one randomly selected branch, with the COOL door at the exit. Guided mode uses a virtual branch door for the hot decoy. Door letters vary between runs. It uses no live simulated fire or equipment. A hot trigger attempt stays blocked. The headset simulates temperature, it cannot detect real heat. Review the path and recorded interactions in replay.

### Prototype debrief

The local score awards 40 for opening the exit, 20 for checking the cool pad, 25 for the drill objective and up to 15 for completed runs minus rounded seconds in smoke. Standard, Kitchen and Electrical use the alarm objective. The other objectives are both gates, a detour visit, an occupant alert, pet arrival or no premature or hot attempts in Door Check. An unfinished attempt is Incomplete. An exit with a missed objective is Retry. Otherwise A starts at 95, B at 90 and C below 90. These are experimental thresholds. The exit-trigger-v3 protocol keeps comparisons separate from earlier runs.

Multi-room requires at least two MRUK rooms and different room IDs at Start and Exit. Redrawing the Quest boundary does not define study rooms. A saved layout may need recalibration after a rescan.

## Desktop preview

1. Open this Unity project in **6000.6.0f1** and let Package Manager finish importing the dependencies.
2. Open `Assets/Scenes/SampleScene.unity` and enter Play Mode. Select **Begin evacuation**.
3. Walk with **WASD**, look with the **mouse** or **arrow keys**, press **E** for the alarm, or hold **E** to carry the virtual extinguisher and hold **left mouse** to spray. **Esc** stops the run.
4. The review screen shows the run outcome, route, event times, movement metrics, and a scrub-able replay. To review an exported run, return to the briefing screen and paste its JSON path into **Open a saved study run**.

The preview starts in Room A. The hall opens into Room B through two doorways. The direct door is closed, and the alternate door leads to the exit zone inside Room B.

## Build for Quest 3

1. Install Unity Android Build Support with its SDK, NDK, and OpenJDK modules. Enable developer mode on the headset.
2. Choose **ExitReady > Build Quest APK**. If Unity changes the active build target to Android, wait for the import to finish and select the menu item again. The build command uses `Assets/Scenes/QuestStudy.unity` and writes `Builds/Quest/ExitReady.apk`.
3. Install the APK on Quest 3 with Meta Quest Developer Hub or `adb install -r Builds/Quest/ExitReady.apk`.
4. Allow spatial-data access when prompted. On the Quest home screen, move the left stick up/down and press **A** to select. Select **Mode** to toggle between **Single room** (default) and **Multi-room**. Each mode saves its own calibration.
5. Select **Single room / point to exit** or **Manual setup / saved layout** for normal runs. This reads existing MRUK data without requesting Space Setup. **Scan a new room** and **Rescan existing space** open Quest Space Setup. Only use those when the room is missing or has changed. Press **A** after saving a scan, or **B** if cancelled. The system boundary is separate from the saved room. Setup displays furniture labels when the scan provides them.

Start in your usual upright posture. The simulated fire starts immediately. Smoke spreads in the fire room and descends over 20 seconds. The headset estimates ducking from a 19% drop in starting eye height, with a 13% release threshold. The dashboard distinguishes time ducking anywhere from time ducking under a threatening layer and time in simulated smoke. These are simulation metrics, not measurements of air quality or reliable posture classification. Only lower your head if comfortable and keep the floor and obstacles visible.
6. **Run dashboard** and **Replay runs** open the same run browser, newest first. Move the left stick up/down to select a saved run. **A** opens the 2D map. **X** requests the MR ghost in the original scanned space. **B** returns home. A dash marks an event with no recorded time.

### Reviewing a run on Quest

During playback, **A** pauses, resumes or restarts at the end. Move the left stick horizontally to scrub and pause. **X** cycles 1×, 2× and 0.5×. **B** returns to the selected run. The mint line traces recorded movement and the gold line connects optimal waypoints. The map is schematic. It does not reconstruct walls.

New Quest runs store room identifiers and poses, controller, extinguisher and nozzle transforms, per-front intensity and smoke-layer data alongside head samples. The translucent ghost approximates posture from head height. Orange markers show recorded fire intensity, and a capped disc indicates smoke-layer height and spread. Spray direction uses a fixed-length line. These are reconstructions, not video. Review while stationary with clear space. No live drill or score runs during replay.

Old records support head-path and event review only. MR replay requires matching room UUIDs, consistent relative poses and tracking. It does not request a new scan. If unavailable, open the map instead. Treat exported spatial data as private.

### Calibrate the study space

In single-room mode, place all seven markers in one scanned room. Treat the hall and door labels as virtual decision points on clear floor. In multi-room mode, use connected rooms on one floor with distinct start and exit rooms. Keep both routes clear. Press **X** during setup to return home. Stand at each spot and press **A** to record it on the scanned floor.

1. **Start room** and **Hall junction** establish the start location and heading.
2. **Route A** and **Route B** are intermediate waypoints on two paths from the junction to the same exit. Their saved IDs remain direct and alternate. Blocked Exit can close either branch. Door Check places a hot decoy on one branch. Smoke Corridor uses the junction and Route B as gates.
3. **Exit door** marks the finish. Hold a free controller within 30 cm of the simulated pad for three seconds, then press its index trigger after COOL appears.
4. **Virtual alarm** and **Virtual extinguisher** place optional interactions. Use clear locations away from real safety equipment.

Keep the five route waypoints at least 0.75 m (2.5 ft) apart. The app fits the waypoint detection zones to the calibrated spacing. Press **B** during calibration to undo the last point or **Y** to start over.

Walk the space and check the setup markers before pressing **A** to save. The headset reuses this layout against the same room anchors on the next launch. If Space Setup is rescanned or an anchor moves, verify the markers again before starting.

### Select a drill

On the start screen choose **Drill**, use the left stick up/down, then **A** to confirm or **B** to cancel. Choose automatic or manual setup. Switching drills preserves calibration. The menu selection lasts for this app session. Standard Assessment is the default.

- **Kitchen Grease Fire** uses a virtual pan and a 12-second spread interval. During the ready screen, optionally point the right controller at the centre of a clear MRUK table and press the index trigger. Aim away from tables and press the right trigger to restore Route A. The fallback is a virtual range. Only large, horizontal tables in the fire room away from the start and exit qualify. During the drill, point either free controller at the virtual LID, OFF or WATER choice and press its index trigger. These choices are simulated. Do not use real water or touch cookware or furniture. The generic extinguisher is absent in this drill. Evacuation is always available.
- **Electrical Fire** adds a sparking breaker cabinet with a five-second spread interval and an alarm objective.
- **Smoke Corridor** uses two X-button gates, increases radial growth and reduces smoke descent time from 20 seconds to 10. Exposure is timed.
- **Blocked Exit** closes the shorter branch at the junction or after four seconds and checks the remaining branch.
- **Assist an Occupant** places a virtual person at the junction. Aim at the person and press the free index trigger to alert them. The person attempts to navigate independently to the exit.
- **Pet Rescue** is single-room only. Aim at Scout near the junction and press either index trigger to toggle follow/wait. Scout uses a local, sampled floor grid and avoids detected obstructions and simulated fire. Near the exit Scout targets the marked exit zone. Keep exiting even if Scout is blocked. The drill ends at the participant's exit. The purple replay marker is Scout. No voice, cloud API, or assignment files are required.

Opening the checked exit ends the Quest drill. Review the secondary objective in the scored debrief. These are simulated evacuation tasks. The common suppression model does not teach agent selection or real-world firefighting procedures.

### Fire location and playback

Run Install-Guided.cmd on the development PC with the Quest connected over USB. The update uses adb install -r.

Standard, Kitchen, Assist and Pet prefer a qualifying scanned table within 1.6 m of Route A. Electrical uses floor placement. Otherwise the app samples nearby floor locations in the same room, checking room edges, scanned volumes and marker spacing. If none qualify it uses Route A. Verify the FIRE preview and Quest boundary before starting. Left index trigger shuffles floor positions. Right index trigger selects a qualifying table within 3 m or resets to Route A when aimed away. The route graph leaves both branches open for a relocated fire. The reference route does not model subsequent spread. Location comparisons use room coordinates rounded to 10 cm.

Replay uses a tapered beam for recorded headset direction in both the map and room views. It does not measure eye movement.

### Controllers

At the start marker, face the alarm waypoint and press **A**. Both Touch controllers work independently. Hold either side grip near or aimed at the extinguisher. Use that same hand's index trigger to spray. Aim the other hand and press its index trigger to activate the alarm or alert a virtual occupant, even while spraying. For a handoff, grip near the handle with the receiving hand and release the current grip. If both hands grab at once the right hand takes priority. Release to place the tank on the calibrated floor. **B** stops the run.

New recordings include both controller poses and the acting hand on interaction events. The MR replay shows the left controller in blue and the right controller in mint. Older recordings have no left-hand data.

The simulated charge, range, growth and suppression rates are game parameters. They do not model real fire equipment. Use a spotter, maintain a clear walking area, keep passthrough and the system boundary active, and verify stop and tracking-loss behavior before participant sessions. Retain consent, opt-out and debrief procedures.

### Asset credits

The [Korean Fire Extinguisher 01](https://polyhaven.com/a/korean_fire_extinguisher_01) by UM JOORIN is from Poly Haven (CC0). This project uses its FBX and body, glass and paper color maps. The crackle, hiss and siren are generated in the project.

Fire, smoke and discharge use selected URP materials and animation sheets from Unity Technologies' [Particle Pack | Starter Assets](https://assetstore.unity.com/packages/vfx/particles/particle-pack-starter-assets-127325) under the Unity Asset Store EULA. The imported assets are in `Assets/ExitReady/Resources/PackFX`. Do not distribute the raw pack separately.

## Telemetry and replay

- The locked condition is `Assets/ExitReady/Resources/FixedScenario.json`. Fire begins immediately, pose uses a nominal 10 Hz sampling rate, and the trial ends at 120 seconds if there is no earlier outcome. The app records actual sample times.
- The JSON contains run, condition and layout IDs, time-stamped poses, head orientation and forward direction, room transitions, observed waypoints, action events, and the terminal event. Forward direction is a head-direction proxy. Each file has a random run ID for linking to externally collected questionnaires and debrief notes.
- Time to exit is shown only for completed evacuations. The route baseline is the shortest traversable path in the authored waypoint graph, using horizontal distances between calibrated points. Path length uses horizontal headset displacement. Backtracks count A–B–A waypoint sequences. Stationary time counts the portion of each below-threshold interval after its first second.
- On Windows, files live in `Application.persistentDataPath/ExitReadyRuns`. The review screen shows the saved path. On Quest, retrieve the JSON with `adb pull /sdcard/Android/data/edu.csci5629.exitready/files/ExitReadyRuns ./QuestRuns` and import a file in the desktop preview.

[Meta MRUK setup documentation](https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-gs/)
