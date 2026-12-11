// Copyright (c) MR-ExitReady contributors.

using Meta.XR.MRUtilityKit;
using MRExitReady.Debugging;
using MRExitReady.Rooms;
using MRExitReady.Scenarios;
using UnityEngine;

namespace MRExitReady.Drill
{
    /// <summary>
    /// Runs one drill as a match: wait for the room scan, show the briefing, count down, run the
    /// scenario against a timer, then show the readiness score. A restarts from the debrief.
    ///
    /// Put this on one GameObject in the scene and assign the three materials in
    /// Assets/Script/Drill/Materials (the references also make sure their shaders are in the build).
    /// </summary>
    public class DrillGameManager : MonoBehaviour
    {
        private enum Phase
        {
            WaitingForScan,
            Briefing,
            Armed,
            Calm,
            Active,
            Ending,
            Debrief,
        }

        [Header("Materials (Assets/Script/Drill/Materials)")]
        [SerializeField] private Material particleAdditive;
        [SerializeField] private Material particleAlpha;
        [SerializeField] private Material propMaterial;

        [Header("Match")]
        [Tooltip("Seconds the user has to get out.")]
        [SerializeField] private float timeLimit = 90f;

        [Tooltip("Seconds the 'Drill armed' message stays up after start is pressed.")]
        [SerializeField] private float armedSeconds = 3f;

        [Tooltip("Random wait (min, max seconds) after that before the fire breaks out.")]
        [SerializeField] private Vector2 ignitionDelay = new(5f, 15f);

        [Tooltip("Real-time seconds of the slow-motion beat between the end of the drill and the debrief.")]
        [SerializeField] private float endingSeconds = 2f;

        [Header("Room")]
        [Tooltip("Draw walls, floor, doors and furniture for a real scan too (the sample room always gets them).")]
        [SerializeField] private bool drawWallsForRealScan;

        [Header("Tuning")]
        [SerializeField] private ScenarioSettings scenario = new();
        [SerializeField] private ScoreWeights scoring = new();

        private Phase _phase = Phase.WaitingForScan;
        private ProceduralAssets _assets;
        private DrillHud _hud;
        private Transform _hudRoot;
        private int _selected;
        private IDrillScenario _preview = ScenarioCatalog.All[0].Create();
        private RoomNav _nav;
        private float _calmSeconds;
        private bool _showDetails;
        private IDrillScenario _scenario;
        private StartupRoomScan _scanner;
        private DrillScorer _scorer;
        private ScoreReport _report;
        private float _phaseStart;
        private string _setupError;
        private int _lastTickSecond = -1;
        private float _endingStart;
        private RoomVisuals _roomVisuals;

        /// <summary>Seconds left at which the left controller taps, so the timer can be felt.</summary>
        private static readonly int[] TickSeconds = { 30, 15, 5, 4, 3, 2, 1 };

        private float PhaseTime => Time.time - _phaseStart;

        private void Awake()
        {
            if (particleAdditive == null || particleAlpha == null || propMaterial == null)
            {
                DrillLog.Error("DrillGameManager is missing its materials; assign them from Assets/Script/Drill/Materials.");
                enabled = false;
                return;
            }

            _assets = new ProceduralAssets(particleAdditive, particleAlpha, propMaterial);
            _hudRoot = new GameObject("DrillHud").transform;
            _hudRoot.SetParent(transform, false);
            _hud = new DrillHud(_hudRoot);
            _scanner = FindAnyObjectByType<StartupRoomScan>();
            SuppressBoundary();
            _hud.ShowMessage("Scanning your room", "Follow the Space Setup prompts.", ScanLog.Recent);
        }

        private void OnDisable()
        {
            ControllerInput.StopAll();
            Time.timeScale = 1f;
        }

        /// <summary>
        /// Hides the Quest boundary (the blue grid) while the drill runs in passthrough: the user
        /// can see the real room, and the grid popping up breaks the scenario. Needs Boundary
        /// Visibility Support in the Oculus project config (it adds the BOUNDARY_VISIBILITY
        /// permission); OVRManager keeps requesting it while passthrough is on. The system can
        /// still refuse (e.g. a Stationary boundary), which OVRManager logs.
        /// </summary>
        private static void SuppressBoundary()
        {
            var manager = OVRManager.instance;
            if (manager == null)
            {
                DrillLog.Warn("No OVRManager; can't hide the boundary.");
                return;
            }

            manager.shouldBoundaryVisibilityBeSuppressed = true;
            DrillLog.Info("Requested boundary suppression (passthrough app).");
        }

        private void Update()
        {
            ControllerInput.Tick();
            _hud.Follow();

            switch (_phase)
            {
                case Phase.WaitingForScan: UpdateWaitingForScan(); break;
                case Phase.Briefing: UpdateBriefing(); break;
                case Phase.Armed: UpdateArmed(); break;
                case Phase.Calm: UpdateCalm(); break;
                case Phase.Active: UpdateActive(); break;
                case Phase.Ending: UpdateEnding(); break;
                case Phase.Debrief: UpdateDebrief(); break;
            }
        }

        private static bool StartPressed() => OVRInput.GetDown(OVRInput.RawButton.A | OVRInput.RawButton.X);

        // ── Phases ─────────────────────────────────────────────────────────────

        private void UpdateWaitingForScan()
        {
            var mruk = MRUK.Instance;
            var hasRooms = mruk != null && mruk.Rooms.Count > 0;
            var scanDone = _scanner == null || StartupRoomScan.HasFinished;

            if (hasRooms && scanDone)
            {
                EnsureRoomVisuals();
                EnsureRoomNav();
                Enter(Phase.Briefing);
                return;
            }

            if (scanDone && !hasRooms)
            {
                var result = StartupRoomScan.LastResult.HasValue ? StartupRoomScan.LastResult.Value.ToString() : "not loaded";
                _hud.ShowMessage("Room didn't load",
                    $"Result: <color=#ffd166>{result}</color>\nThe drill can't run without a scanned room.\n" +
                    "If your boundary is <b>Stationary</b>, switch to <b>Roomscale</b>\n" +
                    "(Settings > Physical Space > Boundary), rescan the room\nin Space Setup, then relaunch.\n" +
                    "<color=#8ce99a><b>Press A to scan your room</b></color>",
                    ScanLog.Recent);
                if (StartPressed() && _scanner != null)
                {
                    _ = _scanner.RunScan();
                }

                return;
            }

            _hud.ShowMessage("Scanning your room", "Follow the Space Setup prompts.", ScanLog.Recent);
        }

        private void UpdateBriefing()
        {
            var step = SelectStep();
            if (step != 0)
            {
                Select(_selected + step);
            }

            if (StartPressed())
            {
                if (TrySetUpScenario())
                {
                    Enter(Phase.Armed);
                    return;
                }
            }

            var briefing = StartupRoomScan.UsingFallbackRoom
                ? _preview.Briefing + "\n\n<color=#ffd166>Your room scan couldn't be loaded, so this drill uses a " +
                  "sample room. Its walls and doors aren't your real ones (hold R-stick to show them).</color>"
                : _preview.Briefing;
            var selector = ScenarioCatalog.All.Count > 1
                ? $"DRILL {_selected + 1} OF {ScenarioCatalog.All.Count}   ·   thumbstick left/right to switch"
                : null;
            if (StartupRoomScan.UsingFallbackRoom)
            {
                selector = (selector != null ? selector + "\n" : "") + "<color=#ffd166>SAMPLE ROOM (your scan didn't load)</color>";
            }

            _hud.ShowBriefing(_preview.Title, briefing, _setupError, selector);
        }

        private void UpdateArmed()
        {
            _hud.ShowArmed();
            if (PhaseTime >= armedSeconds)
            {
                var min = Mathf.Max(0f, Mathf.Min(ignitionDelay.x, ignitionDelay.y));
                var max = Mathf.Max(ignitionDelay.x, ignitionDelay.y);
                _calmSeconds = Random.Range(min, max);
                DrillLog.Info($"Fire breaks out in {_calmSeconds:F1}s.");
                Enter(Phase.Calm);
            }
        }

        /// <summary>Nothing on screen until the fire breaks out; then the clock and the score start.</summary>
        private void UpdateCalm()
        {
            _hud.ShowNothing();
            if (PhaseTime >= _calmSeconds)
            {
                _scenario.Ignite();
                _scorer.Begin();
                _showDetails = false;
                Enter(Phase.Active);
            }
        }

        private void UpdateActive()
        {
            var elapsed = PhaseTime;
            var remaining = Mathf.Max(0f, timeLimit - elapsed);

            _scenario.Tick(elapsed, remaining);
            TimerHaptics(remaining);

            if (_scenario.IsFinished || remaining <= 0f)
            {
                if (!_scenario.IsFinished)
                {
                    _scorer.TimedOut();
                }

                _scenario.Freeze();
                _report = _scorer.Build();
                _endingStart = Time.unscaledTime;
                ControllerInput.Pulse(OVRInput.Controller.LTouch, 0.6f, 0.25f);
                ControllerInput.Pulse(OVRInput.Controller.RTouch, 0.6f, 0.25f);
                Enter(Phase.Ending);
                return;
            }

            if (OVRInput.GetDown(OVRInput.RawButton.B | OVRInput.RawButton.Y))
            {
                _showDetails = !_showDetails;
            }

            _hud.ShowActive(_scenario.Title, remaining, _scenario.Instruction, _scenario.Warning, _scenario.Objectives,
                _showDetails);
        }

        /// <summary>A short slow-motion beat with the outcome in big letters, then the debrief.</summary>
        private void UpdateEnding()
        {
            var t = Time.unscaledTime - _endingStart;
            // Ease into slow motion over the first 0.4 s, hold, and snap back for the debrief.
            Time.timeScale = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(t / 0.4f));
            _hud.ShowOutcome(_report);
            if (t >= endingSeconds)
            {
                Time.timeScale = 1f;
                Enter(Phase.Debrief);
            }
        }

        private void UpdateDebrief()
        {
            _hud.ShowDebrief(_scenario.Title, _report, timeLimit);

            // Thumbstick sideways: back to the briefing to pick another drill.
            var step = SelectStep();
            if (PhaseTime > 1f && step != 0)
            {
                _scenario.Teardown();
                _scenario = null;
                Select(_selected + step);
                Enter(Phase.Briefing);
                return;
            }

            // Short guard so the press that ended the drill can't also restart it.
            if (PhaseTime > 1f && StartPressed())
            {
                _scenario.Teardown();
                _scenario = null;
                if (TrySetUpScenario())
                {
                    Enter(Phase.Armed);
                }
                else
                {
                    Enter(Phase.Briefing);
                }
            }
        }

        // ── Helpers ────────────────────────────────────────────────────────────

        private static MRUKRoom CurrentRoom()
        {
            var mruk = MRUK.Instance;
            var room = mruk != null ? mruk.GetCurrentRoom() : null;
            if (room == null && mruk != null && mruk.Rooms.Count > 0)
            {
                room = mruk.Rooms[0];
            }

            return room;
        }

        /// <summary>Draws the room (always for the sample room; for a real scan only if enabled).</summary>
        private void EnsureRoomVisuals()
        {
            var room = CurrentRoom();
            var wanted = room != null && (StartupRoomScan.UsingFallbackRoom || drawWallsForRealScan);
            if (_roomVisuals != null && (!wanted || _roomVisuals.Room != room))
            {
                Destroy(_roomVisuals.gameObject);
                _roomVisuals = null;
            }

            if (wanted && _roomVisuals == null)
            {
                _roomVisuals = RoomVisuals.Create(transform, _assets, room);
            }
        }

        /// <summary>-1 / +1 when a thumbstick is pushed left / right this frame, else 0.</summary>
        private static int SelectStep()
        {
            if (OVRInput.GetDown(OVRInput.RawButton.LThumbstickRight | OVRInput.RawButton.RThumbstickRight))
            {
                return 1;
            }

            return OVRInput.GetDown(OVRInput.RawButton.LThumbstickLeft | OVRInput.RawButton.RThumbstickLeft) ? -1 : 0;
        }

        private void Select(int index)
        {
            var count = ScenarioCatalog.All.Count;
            _selected = ((index % count) + count) % count;
            _preview = ScenarioCatalog.All[_selected].Create();
            _setupError = null;
            DrillLog.Info($"Selected drill: {_preview.Title}");
        }

        /// <summary>Builds the walkable-floor NavMesh for the current room (once per room).</summary>
        private void EnsureRoomNav()
        {
            var room = CurrentRoom();
            if (_nav != null && _nav.Room == room)
            {
                return;
            }

            if (_nav != null)
            {
                Destroy(_nav.gameObject);
                _nav = null;
            }

            if (room != null)
            {
                _nav = RoomNav.Create(transform, room);
            }
        }

        private bool TrySetUpScenario()
        {
            var room = CurrentRoom();
            EnsureRoomNav();

            _scorer = new DrillScorer(scoring);
            _scenario = ScenarioCatalog.All[_selected].Create();
            var context = new DrillContext
            {
                Root = transform,
                Assets = _assets,
                Scorer = _scorer,
                Room = room,
                Settings = scenario,
                Nav = _nav,
            };

            if (_scenario.Setup(context, out _setupError))
            {
                _setupError = null;
                return true;
            }

            DrillLog.Error($"Scenario setup failed: {_setupError}");
            _scenario = null;
            return false;
        }

        private void TimerHaptics(float remaining)
        {
            var second = Mathf.CeilToInt(remaining);
            if (second == _lastTickSecond)
            {
                return;
            }

            _lastTickSecond = second;
            if (System.Array.IndexOf(TickSeconds, second) >= 0)
            {
                ControllerInput.Pulse(OVRInput.Controller.LTouch, second <= 5 ? 0.8f : 0.5f, second <= 5 ? 0.12f : 0.25f);
            }
        }

        private void Enter(Phase phase)
        {
            _lastTickSecond = -1;
            DrillLog.Info($"Phase: {_phase} -> {phase}");
            _phase = phase;
            _phaseStart = Time.time;
        }
    }
}
