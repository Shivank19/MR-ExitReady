// Copyright (c) MR-ExitReady contributors.

using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using MRExitReady.Common;
using MRExitReady.Drill;
using MRExitReady.Rooms;
using UnityEngine;

namespace MRExitReady.Scenarios
{
    /// <summary>
    /// "Trapped": the fire is outside the room and every door is hot, so leaving is not an option.
    /// The right moves are: feel the door and don't open it, block the gap under it (towel), call
    /// 911 and say where you are (phone), signal at the window, and stay low until firefighters
    /// arrive. Opening a hot door ends the drill. Works in a one-door room with no windows (a
    /// window is drawn on the wall farthest from the door).
    /// </summary>
    public class TrappedScenario : IDrillScenario
    {
        private const float CallSeconds = 2f;
        private const float SignalSeconds = 2f;
        private const float RescueDelay = 12f;
        private const float WindowReach = 1.3f;

        public string Title => "Trapped: the door is hot";

        public string Briefing =>
            "<b>A fire is starting outside this room.</b>\n" +
            "You may not be able to get out. Work out what to do.\n\n" +
            "<b>Check a door</b>  hold a controller on it for a second\n" +
            "<b>Grip</b>      pick things up (let go to put them down),\n" +
            "                open a door\n" +
            "<b>Trigger</b>  pull the fire alarm\n\n" +
            "Smoke rises. Crouch to stay below it.";

        public string Instruction { get; private set; } = "";
        public string Warning { get; private set; }
        public IReadOnlyList<Objective> Objectives => _objectives;
        public bool IsFinished { get; private set; }

        private readonly List<Objective> _objectives = new();
        private readonly Objective _checkObjective = new("Check the door");
        private readonly Objective _stayObjective = new("Don't open a hot door");
        private readonly Objective _sealObjective = new("Seal the gap under the door");
        private readonly Objective _callObjective = new("Call 911 (phone to your ear)");
        private readonly Objective _signalObjective = new("Signal at the window");
        private readonly Objective _smokeObjective = new("Stay below the smoke");

        private DrillContext _ctx;
        private Transform _root;
        private readonly List<ExitDoor> _doors = new();
        private FireAlarmStation _alarm;
        private SmokeLayer _smoke;
        private Atmosphere _atmosphere;
        private Grabbable _towel;
        private Grabbable _phone;
        private Vector3 _window;
        private Vector3 _startHead;
        private float _floorY;
        private float _standingHeight;
        private float _callTime;
        private float _signalTime;
        private float _rescueAt = -1f;
        private float _elapsed;
        private bool _wasInSmoke;
        private bool _ignited;
        private bool _linesAdded;
        private readonly List<ParticleSystem> _dormantParticles = new();

        public TrappedScenario()
        {
            _objectives.Add(_checkObjective);
            _objectives.Add(_stayObjective);
            _objectives.Add(_sealObjective);
            _objectives.Add(_callObjective);
            _objectives.Add(_signalObjective);
            _objectives.Add(_smokeObjective);
        }

        public bool Setup(DrillContext context, out string error)
        {
            _ctx = context;
            var room = context.Room;
            if (room == null)
            {
                error = "No scanned room. Run Space Setup first.";
                return false;
            }

            _root = new GameObject("TrappedScenario").transform;
            _root.SetParent(context.Root, false);

            var floorY = RoomGeometry.FloorY(room);
            var ceilingY = RoomGeometry.CeilingY(room, floorY);
            var roomCenter = RoomGeometry.Center(room);
            var head = HeadLocator.Head != null ? HeadLocator.Head.position : roomCenter;
            _floorY = floorY;

            // ── Doors: every one of them is hot ──────────────────────────────
            var exits = new List<(string name, Vector3 center, Vector3 normal, float width, float height, bool isVirtual)>();
            var doorAnchors = RoomGeometry.AnchorsWith(room, MRUKAnchor.SceneLabels.DOOR_FRAME);
            for (var i = 0; i < doorAnchors.Count; i++)
            {
                var a = doorAnchors[i];
                var size = a.PlaneRect.HasValue ? a.PlaneRect.Value.size : new Vector2(0.9f, 2.0f);
                exits.Add(($"door {i + 1}", a.GetAnchorCenter(), RoomGeometry.InwardNormal(room, a), size.x, size.y, false));
            }

            if (exits.Count == 0)
            {
                // No door in the scan: put one on the wall nearest the user.
                var nearest = NearestWall(room, head);
                if (nearest == null)
                {
                    error = "This room has no walls or doors in its scan. Re-run Space Setup.";
                    Object.Destroy(_root.gameObject);
                    return false;
                }

                var c = nearest.GetAnchorCenter();
                exits.Add(("door", new Vector3(c.x, floorY + 1.0f, c.z), RoomGeometry.InwardNormal(room, nearest), 0.9f, 2.0f, true));
            }

            foreach (var e in exits)
            {
                var door = ExitDoor.Create(_root, context.Assets, e.name, e.center, e.normal, e.width, e.height,
                    true, e.isVirtual, HandIsBusy);
                door.OnChecked += OnDoorChecked;
                door.OnOpened += OnDoorOpened;
                _doors.Add(door);
            }

            var mainDoor = _doors[0];

            // ── Alarm: on a wall near the door ──────────────────────────────
            var first = exits[0];
            var (alarmPos, alarmNormal, _) = RoomExitScenario.AlarmSpot(room, exits, first.center, first.normal, first.width, floorY);
            _alarm = FireAlarmStation.Create(_root, context.Assets, alarmPos + alarmNormal * 0.01f, alarmNormal);
            _alarm.OnPulled += () => context.Scorer.AlarmPulledEvent();

            // ── Window: a real one far from the door, or one drawn on the far wall ─
            _window = WindowSpot(room, mainDoor.Center, floorY, out var windowNormal, out var drawn);
            if (drawn)
            {
                BuildWindow(context.Assets, _window, windowNormal);
            }

            BuildWindowMarker(context.Assets, _window, windowNormal);

            // ── Towel: on the floor near the user, away from the door ───────
            var towelSpot = head + (roomCenter - head).normalized * 0.8f;
            towelSpot = SafeSpot(context.Nav, towelSpot, floorY);
            if (RoomGeometry.FlatDistance(towelSpot, mainDoor.Center) < 1.2f)
            {
                towelSpot = SafeSpot(context.Nav, roomCenter, floorY);
            }

            _towel = Grabbable.Create(_root, "towel", towelSpot, floorY, new Vector3(0f, -0.05f, 0.05f));
            context.Assets.Primitive(PrimitiveType.Cube, "Cloth", _towel.Visual, new Vector3(0f, 0.015f, 0f),
                new Vector3(0.5f, 0.03f, 0.28f), new Color(0.45f, 0.7f, 0.95f));
            context.Assets.Primitive(PrimitiveType.Cube, "Stripe", _towel.Visual, new Vector3(0f, 0.031f, 0.09f),
                new Vector3(0.5f, 0.002f, 0.04f), Color.white);
            _towel.Dropped += OnTowelDropped;

            // ── Phone: on the nearest table, or on the floor near the user ──
            var phoneSpot = PhoneSpot(room, head, context.Nav, floorY);
            _phone = Grabbable.Create(_root, "phone", phoneSpot, floorY, new Vector3(0f, 0.02f, 0.03f));
            context.Assets.Primitive(PrimitiveType.Cube, "Body", _phone.Visual, new Vector3(0f, 0.006f, 0f),
                new Vector3(0.075f, 0.012f, 0.155f), new Color(0.08f, 0.08f, 0.1f));
            context.Assets.Primitive(PrimitiveType.Cube, "Screen", _phone.Visual, new Vector3(0f, 0.0125f, 0f),
                new Vector3(0.066f, 0.002f, 0.14f), new Color(0.35f, 0.75f, 1f));
            var phoneLabel = ProceduralAssets.Label("Label", _phone.Visual, new Vector3(0f, 0.08f, 0f), "PHONE", 0.35f,
                new Color(0.7f, 0.9f, 1f));
            phoneLabel.gameObject.AddComponent<FaceHead>();

            // ── Smoke: slow, from the gap under the door ────────────────────
            _smoke = SmokeLayer.Create(_root, context.Assets, room.GetRoomBounds(), floorY, ceilingY,
                1.1f, context.Settings.smokeDescendSeconds * 1.5f);
            _atmosphere = Atmosphere.Create(_root, null, _alarm, _smoke);

            context.Scorer.TimeoutLabel = "Help didn't reach you in time";
            context.Scorer.TimeoutTip = "If you can't get out: seal the door, call 911, signal at a window, stay low.";

            DrillLog.Info($"Trapped scenario ready: {_doors.Count} hot door(s), window {(drawn ? "drawn" : "real")} at " +
                          $"{RoomGeometry.FlatDistance(_window, mainDoor.Center):F1} m from the door.");

            foreach (var ps in _root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.isPlaying)
                {
                    _dormantParticles.Add(ps);
                }
            }

            _root.gameObject.SetActive(false);
            error = null;
            return true;
        }

        public void Ignite()
        {
            if (_ignited || _root == null)
            {
                return;
            }

            _ignited = true;
            _root.gameObject.SetActive(true);
            foreach (var ps in _dormantParticles)
            {
                if (ps != null)
                {
                    ps.Play();
                }
            }

            if (HeadLocator.Head != null)
            {
                _startHead = HeadLocator.Head.position;
                _standingHeight = Mathf.Clamp(_startHead.y - _floorY, 1.2f, 2.1f);
            }

            DrillLog.Info("Fire broke out outside the room.");
        }

        public void Tick(float elapsed, float remaining)
        {
            if (IsFinished)
            {
                return;
            }

            _elapsed = elapsed;
            var scorer = _ctx.Scorer;
            var head = HeadLocator.Head;

            if (head != null)
            {
                var p = head.position;
                if (RoomGeometry.FlatDistance(p, _startHead) > 0.5f)
                {
                    scorer.MarkReaction("moved", "Started moving");
                }

                scorer.TrackFrame(p, p.y - _floorY, _standingHeight, float.PositiveInfinity, 0f, Time.deltaTime);
            }

            // Smoke.
            if (_smoke.HeadInSmoke)
            {
                scorer.AddSmokeTime(Time.deltaTime);
                if (!_wasInSmoke)
                {
                    scorer.SmokeEntered();
                }
            }

            _wasInSmoke = _smoke.HeadInSmoke;
            _smokeObjective.Failed = scorer.SmokeSeconds >= 3f;
            _smokeObjective.Done = !_smokeObjective.Failed && _smoke.IsLow;

            UpdateCall(head);
            UpdateSignal(head);

            if (_callObjective.Done && _signalObjective.Done && _rescueAt < 0f)
            {
                _rescueAt = elapsed + RescueDelay;
                scorer.AddEvent("Help is on the way", EventKind.Good);
                DrillLog.Info("Called and signalled: rescue in 12 s.");
            }

            if (_rescueAt >= 0f && elapsed >= _rescueAt)
            {
                _stayObjective.Done = true;
                scorer.Finish(DrillOutcome.Rescued, "Firefighters reached you");
                IsFinished = true;
                return;
            }

            // Instructions follow what's still to do.
            var mainDoor = _doors[0];
            if (!mainDoor.Checked)
            {
                Instruction = "Smoke under the door! Check it: hold a controller on it.";
            }
            else if (!_sealObjective.Done)
            {
                Instruction = "It's hot: don't open it. Block the gap with the towel.";
            }
            else if (!_callObjective.Done)
            {
                Instruction = "Call 911: pick up the phone and hold it to your ear.";
            }
            else if (!_signalObjective.Done)
            {
                Instruction = "Go to the window and wave a controller above your head.";
            }
            else
            {
                Instruction = $"Help is coming ({Mathf.CeilToInt(_rescueAt - elapsed)}s). Stay low by the window.";
            }

            Warning = _smoke.HeadInSmoke ? "You're in the smoke. Crouch down!"
                : _phone.IsHeld && _callTime > 0f && !_callObjective.Done ? "Calling 911..."
                : null;
        }

        private void UpdateCall(Transform head)
        {
            if (_callObjective.Done || head == null || !_phone.IsHeld)
            {
                return;
            }

            if (Vector3.Distance(_phone.transform.position, head.position) < 0.22f)
            {
                _callTime += Time.deltaTime;
                if (Mathf.Repeat(_callTime, 0.5f) < Time.deltaTime)
                {
                    ControllerInput.Pulse(_phone.Holder, 0.25f, 0.05f);
                }

                if (_callTime >= CallSeconds)
                {
                    _callObjective.Done = true;
                    _ctx.Scorer.MarkReaction("called 911");
                    _ctx.Scorer.AddEvent("Called 911", EventKind.Good);
                    ControllerInput.Pulse(_phone.Holder, 0.6f, 0.2f);
                    DrillLog.Info("Called 911.");
                }
            }
            else
            {
                _callTime = 0f;
            }
        }

        private void UpdateSignal(Transform head)
        {
            if (_signalObjective.Done || head == null ||
                RoomGeometry.FlatDistance(head.position, _window) > WindowReach)
            {
                return;
            }

            var waving = false;
            foreach (var hand in ControllerInput.Hands)
            {
                if (ControllerInput.TryGetPosition(hand, out var p) && p.y > head.position.y + 0.05f)
                {
                    waving = true;
                    ControllerInput.Pulse(hand, 0.15f, 0.05f);
                }
            }

            if (!waving)
            {
                return;
            }

            _signalTime += Time.deltaTime;
            if (_signalTime >= SignalSeconds)
            {
                _signalObjective.Done = true;
                _ctx.Scorer.AddEvent("Signalled at the window", EventKind.Good);
                DrillLog.Info("Signalled at the window.");
            }
        }

        public void Freeze()
        {
            foreach (var door in _doors)
            {
                door.Lock();
            }

            _alarm?.Silence();
            if (_smoke != null)
            {
                _smoke.enabled = false;
            }

            if (_atmosphere != null)
            {
                _atmosphere.enabled = false;
            }

            _towel?.Release();
            _phone?.Release();
            ControllerInput.StopAll();
            AddScoreLines();
        }

        /// <summary>This scenario's own debrief lines, added once before the report is built.</summary>
        private void AddScoreLines()
        {
            if (_linesAdded || _ctx == null)
            {
                return;
            }

            _linesAdded = true;
            var s = _ctx.Scorer;
            s.AddLine(_sealObjective.Done
                ? new ScoreLine(true, "Sealed the gap under the door", 15)
                : new ScoreLine(false, "Left the gap under the door open", 0,
                    "Block the gap under a hot door with a towel or clothes to keep the smoke out."));
            s.AddLine(_callObjective.Done
                ? new ScoreLine(true, "Called 911", 15)
                : new ScoreLine(false, "Didn't call 911", 0,
                    "Call 911 even if you think someone has. Say exactly where you are trapped."));
            s.AddLine(_signalObjective.Done
                ? new ScoreLine(true, "Signalled from the window", 10)
                : new ScoreLine(false, "Didn't signal from the window", 0,
                    "Go to a window and wave something bright so firefighters know where you are."));
        }

        public void Teardown()
        {
            Freeze();
            if (_smoke != null)
            {
                Object.Destroy(_smoke.gameObject);
            }

            if (_towel != null)
            {
                Object.Destroy(_towel.gameObject);
            }

            if (_phone != null)
            {
                Object.Destroy(_phone.gameObject);
            }

            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
            }

            _doors.Clear();
        }

        // ── Events ──────────────────────────────────────────────────────────────

        private void OnDoorChecked(ExitDoor door)
        {
            _ctx.Scorer.DoorChecked(door.DisplayName, door.IsHot);
            _checkObjective.Done = true;
        }

        private void OnDoorOpened(ExitDoor door)
        {
            if (IsFinished)
            {
                return;
            }

            _ctx.Scorer.Exited(door.DisplayName, true, door.Checked);
            _stayObjective.Failed = true;
            IsFinished = true;
        }

        private void OnTowelDropped(Grabbable towel, Vector3 position)
        {
            if (_sealObjective.Done)
            {
                return;
            }

            foreach (var door in _doors)
            {
                if (RoomGeometry.FlatDistance(position, door.GapPoint) < 0.6f)
                {
                    door.Seal();
                    _sealObjective.Done = true;
                    _smoke.Rate = 0.35f;
                    _ctx.Scorer.AddEvent("Sealed the door gap", EventKind.Good);
                    DrillLog.Info($"Towel placed at {door.DisplayName}: gap sealed.");
                    return;
                }
            }
        }

        private bool HandIsBusy(OVRInput.Controller hand) =>
            (_towel != null && _towel.IsHeld && _towel.Holder == hand) ||
            (_phone != null && _phone.IsHeld && _phone.Holder == hand);

        // ── Layout helpers ─────────────────────────────────────────────────────

        private static Vector3 SafeSpot(RoomNav nav, Vector3 point, float floorY)
        {
            if (nav != null && nav.TryFindSafeSpot(point, out var spot, 0.4f))
            {
                point = spot;
            }

            point.y = floorY;
            return point;
        }

        private static MRUKAnchor NearestWall(MRUKRoom room, Vector3 from)
        {
            MRUKAnchor best = null;
            var bestDistance = float.MaxValue;
            foreach (var wall in RoomGeometry.AnchorsWith(room, RoomGeometry.Walls))
            {
                var d = RoomGeometry.FlatDistance(wall.GetAnchorCenter(), from);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = wall;
                }
            }

            return best;
        }

        /// <summary>A real window far from the door if the scan has one; otherwise the far wall.</summary>
        private static Vector3 WindowSpot(MRUKRoom room, Vector3 door, float floorY, out Vector3 normal, out bool drawn)
        {
            MRUKAnchor best = null;
            var bestDistance = -1f;
            foreach (var w in RoomGeometry.AnchorsWith(room, MRUKAnchor.SceneLabels.WINDOW_FRAME))
            {
                var d = RoomGeometry.FlatDistance(w.GetAnchorCenter(), door);
                if (d > bestDistance)
                {
                    bestDistance = d;
                    best = w;
                }
            }

            drawn = best == null;
            var anchor = best ?? RoomExitScenario.FarthestWall(room, door);
            if (anchor == null)
            {
                normal = Vector3.forward;
                return RoomGeometry.Center(room);
            }

            normal = RoomGeometry.InwardNormal(room, anchor);
            var c = anchor.GetAnchorCenter();
            return drawn ? new Vector3(c.x, floorY + 1.35f, c.z) : c;
        }

        private static Vector3 PhoneSpot(MRUKRoom room, Vector3 head, RoomNav nav, float floorY)
        {
            MRUKAnchor best = null;
            var bestDistance = float.MaxValue;
            foreach (var t in RoomGeometry.AnchorsWith(room, MRUKAnchor.SceneLabels.TABLE))
            {
                var d = RoomGeometry.FlatDistance(t.GetAnchorCenter(), head);
                if (d < bestDistance && d < 4f)
                {
                    bestDistance = d;
                    best = t;
                }
            }

            if (best != null && RoomNav.TryGetTabletop(best, out var top, out _))
            {
                return top.position + Vector3.up * 0.005f;
            }

            return SafeSpot(nav, head + HeadLocator.FlatForward * 0.7f, floorY);
        }

        private void BuildWindow(ProceduralAssets assets, Vector3 center, Vector3 normal)
        {
            var frame = new GameObject("Window").transform;
            frame.SetParent(_root, false);
            frame.SetPositionAndRotation(center + normal * 0.01f, Quaternion.LookRotation(normal, Vector3.up));
            const float w = 1.0f, h = 0.9f, bar = 0.05f;
            var white = new Color(0.92f, 0.92f, 0.9f);
            assets.Primitive(PrimitiveType.Cube, "Left", frame, new Vector3(-w / 2, 0f, 0f), new Vector3(bar, h, 0.04f), white);
            assets.Primitive(PrimitiveType.Cube, "Right", frame, new Vector3(w / 2, 0f, 0f), new Vector3(bar, h, 0.04f), white);
            assets.Primitive(PrimitiveType.Cube, "Top", frame, new Vector3(0f, h / 2, 0f), new Vector3(w + bar, bar, 0.04f), white);
            assets.Primitive(PrimitiveType.Cube, "Bottom", frame, new Vector3(0f, -h / 2, 0f), new Vector3(w + bar, bar, 0.04f), white);
            assets.Primitive(PrimitiveType.Cube, "Mullion", frame, new Vector3(0f, 0f, 0f), new Vector3(bar * 0.6f, h, 0.03f), white);

            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Glass";
            Object.Destroy(glass.GetComponent<Collider>());
            glass.transform.SetParent(frame, false);
            glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            glass.transform.localScale = new Vector3(w, h, 1f);
            var material = new Material(assets.SmokeVolume) { name = "Drill_WindowGlass" };
            ProceduralAssets.SetColor(material, new Color(0.55f, 0.75f, 0.95f, 0.28f));
            glass.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void BuildWindowMarker(ProceduralAssets assets, Vector3 center, Vector3 normal)
        {
            var label = ProceduralAssets.Label("WindowLabel", _root, center + normal * 0.06f + Vector3.up * 0.6f,
                "WINDOW", 0.5f, new Color(0.75f, 0.9f, 1f));
            label.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
        }
    }

    /// <summary>Keeps a label turned towards the user.</summary>
    internal class FaceHead : MonoBehaviour
    {
        private void LateUpdate()
        {
            var head = HeadLocator.Head;
            if (head == null)
            {
                return;
            }

            var look = transform.position - head.position;
            if (look.sqrMagnitude > 1e-4f)
            {
                transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }
        }
    }
}
