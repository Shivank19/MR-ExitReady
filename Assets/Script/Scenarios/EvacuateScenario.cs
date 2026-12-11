// Copyright (c) MR-ExitReady contributors.

using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using MRExitReady.Common;
using MRExitReady.Drill;
using UnityEngine;

namespace MRExitReady.Scenarios
{
    /// <summary>
    /// "Multi-room evacuation": needs two or more scanned rooms joined by a door (Space Setup can
    /// scan several rooms). The nearest way out is blocked, so the user has to move through the
    /// next room(s) to the building exit, checking each door on the way, staying under the smoke,
    /// and leaving the hot door to the fire alone.
    /// <list type="bullet">
    /// <item>Doors are matched across rooms: two door anchors in different rooms at the same spot
    /// are one internal door. A door with no match leads outside.</item>
    /// <item>The exit is an outside door in the reachable room farthest from the user. The fire is
    /// in a side room next to the user's room (its door is hot), or in the user's room if there's no
    /// side room. Outside doors in the user's room are hot ("fire outside").</item>
    /// <item>Opening a cool internal door just props it open; opening a cool outside door is getting
    /// out; opening a hot door ends the drill.</item>
    /// </list>
    /// </summary>
    public class EvacuateScenario : IDrillScenario
    {
        private const float SameDoor = 0.7f;

        public string Title => "Multi-room evacuation";

        public string Briefing =>
            "<b>A fire will break out in your home.</b>\n" +
            "Your nearest way out will be blocked. Get to the exit\n" +
            "marked <b>EXIT</b> by going through the other room(s).\n\n" +
            "<b>Trigger</b>  pull the fire alarm\n" +
            "<b>Grip</b>      open a door\n" +
            "<b>Check a door</b>  hold a controller on it for a second\n\n" +
            "Check every door before you open it. Stay below the smoke.";

        public string Instruction { get; private set; } = "";
        public string Warning { get; private set; }
        public IReadOnlyList<Objective> Objectives => _objectives;
        public bool IsFinished { get; private set; }

        private readonly List<Objective> _objectives = new();
        private readonly Objective _alarmObjective = new("Raise the alarm");
        private readonly Objective _checkObjective = new("Check each door before opening it");
        private readonly Objective _hotObjective = new("Don't open a hot door");
        private readonly Objective _smokeObjective = new("Stay below the smoke");
        private readonly Objective _exitObjective = new("Get out through the exit");

        private class DoorInfo
        {
            public MRUKRoom Room;
            public MRUKAnchor Anchor;
            public Vector3 Center;
            public MRUKRoom Other; // null: leads outside
            public DoorInfo Twin;  // the same door seen from the other room
        }

        private enum Role
        {
            Internal,
            Hot,
            Exit,
        }

        private DrillContext _ctx;
        private Transform _root;
        private FireHazard _fire;
        private HeatCues _heat;
        private FireAlarmStation _alarm;
        private Atmosphere _atmosphere;
        private readonly List<SmokeLayer> _smokes = new();
        private readonly Dictionary<ExitDoor, Role> _doors = new();
        private readonly List<MRUKRoom> _path = new();
        private ExitDoor _exit;
        private MRUKRoom _start;
        private Vector3 _startHead;
        private float _floorY;
        private float _standingHeight;
        private bool _wasInSmoke;
        private bool _ignited;
        private bool _openedUnchecked;
        private int _roomsReached;
        private readonly List<ParticleSystem> _dormantParticles = new();
        private readonly List<AudioSource> _dormantAudio = new();

        public EvacuateScenario()
        {
            _objectives.Add(_alarmObjective);
            _objectives.Add(_checkObjective);
            _objectives.Add(_hotObjective);
            _objectives.Add(_smokeObjective);
            _objectives.Add(_exitObjective);
        }

        public bool Setup(DrillContext context, out string error)
        {
            _ctx = context;
            _start = context.Room;
            var mruk = MRUK.Instance;
            if (_start == null || mruk == null)
            {
                error = "No scanned room. Run Space Setup first.";
                return false;
            }

            var rooms = mruk.Rooms;
            if (rooms.Count < 2)
            {
                error = "This drill needs two or more rooms joined by a door.\n" +
                        "In Space Setup, scan the next room too (with the door between them).";
                return false;
            }

            // ── Doors and how the rooms connect ─────────────────────────────
            var doors = new List<DoorInfo>();
            foreach (var room in rooms)
            {
                foreach (var a in RoomGeometry.AnchorsWith(room, MRUKAnchor.SceneLabels.DOOR_FRAME))
                {
                    doors.Add(new DoorInfo { Room = room, Anchor = a, Center = a.GetAnchorCenter() });
                }
            }

            foreach (var d in doors)
            {
                if (d.Twin != null)
                {
                    continue;
                }

                DoorInfo best = null;
                var bestDistance = SameDoor;
                foreach (var other in doors)
                {
                    if (other.Room == d.Room || other.Twin != null)
                    {
                        continue;
                    }

                    var dist = RoomGeometry.FlatDistance(d.Center, other.Center);
                    if (dist < bestDistance)
                    {
                        bestDistance = dist;
                        best = other;
                    }
                }

                if (best != null)
                {
                    d.Twin = best;
                    best.Twin = d;
                    d.Other = best.Room;
                    best.Other = d.Room;
                }
            }

            // Breadth-first from the user's room.
            var hops = new Dictionary<MRUKRoom, int> { [_start] = 0 };
            var parent = new Dictionary<MRUKRoom, MRUKRoom>();
            var queue = new Queue<MRUKRoom>();
            queue.Enqueue(_start);
            while (queue.Count > 0)
            {
                var room = queue.Dequeue();
                foreach (var d in doors)
                {
                    if (d.Room == room && d.Other != null && !hops.ContainsKey(d.Other))
                    {
                        hops[d.Other] = hops[room] + 1;
                        parent[d.Other] = room;
                        queue.Enqueue(d.Other);
                    }
                }
            }

            if (hops.Count < 2)
            {
                error = "Your rooms aren't joined by a scanned door.\n" +
                        "In Space Setup, add the door between them in both rooms.";
                return false;
            }

            // ── Exit room: farthest reachable room with an outside door ─────
            MRUKRoom exitRoom = null;
            DoorInfo exitDoor = null;
            var exitScore = -1f;
            foreach (var d in doors)
            {
                if (d.Other != null || d.Room == _start || !hops.ContainsKey(d.Room))
                {
                    continue;
                }

                var score = hops[d.Room] * 100f + RoomGeometry.FlatDistance(d.Center, RoomGeometry.Center(_start));
                if (score > exitScore)
                {
                    exitScore = score;
                    exitRoom = d.Room;
                    exitDoor = d;
                }
            }

            if (exitRoom == null)
            {
                // No outside door scanned: the farthest room gets a drawn exit.
                foreach (var kv in hops)
                {
                    if (kv.Key != _start && (exitRoom == null || kv.Value > hops[exitRoom]))
                    {
                        exitRoom = kv.Key;
                    }
                }
            }

            for (var r = exitRoom; r != null; r = parent.TryGetValue(r, out var p) ? p : null)
            {
                _path.Insert(0, r);
            }

            // ── Fire room: a side room off the user's room, else the user's room ─
            MRUKRoom fireRoom = null;
            foreach (var d in doors)
            {
                if (d.Room == _start && d.Other != null && !_path.Contains(d.Other))
                {
                    fireRoom = d.Other;
                    break;
                }
            }

            var fireInStart = fireRoom == null;
            if (fireInStart)
            {
                fireRoom = _start;
            }

            _root = new GameObject("EvacuateScenario").transform;
            _root.SetParent(context.Root, false);
            _floorY = RoomGeometry.FloorY(_start);
            var head = HeadLocator.Head != null ? HeadLocator.Head.position : RoomGeometry.Center(_start);
            _startHead = head;
            _standingHeight = Mathf.Clamp(head.y - _floorY, 1.2f, 2.1f);

            // Way out of the user's room: the door to the next room on the path.
            DoorInfo firstStep = null;
            foreach (var d in doors)
            {
                if (d.Room == _start && _path.Count > 1 && d.Other == _path[1])
                {
                    firstStep = d;
                    break;
                }
            }

            var firePosition = FirePosition(fireRoom, fireInStart ? firstStep?.Center : FireRoomDoor(doors, fireRoom),
                fireInStart);
            _fire = FireHazard.Create(_root, context.Assets, firePosition, 0.35f,
                fireInStart ? context.Settings.fireStartIntensity : 0.7f, context.Settings.fireGrowthPerSecond);
            _heat = HeatCues.Create(_root, context.Assets, _fire);

            // ── Door props, one per physical door, on the side the user comes from ─
            var made = new HashSet<DoorInfo>();
            var index = 1;
            foreach (var room in _path)
            {
                foreach (var d in doors)
                {
                    if (d.Room != room || made.Contains(d) || (d.Twin != null && made.Contains(d.Twin)))
                    {
                        continue;
                    }

                    Role role;
                    string name;
                    if (d.Other == null)
                    {
                        role = room == _start ? Role.Hot : Role.Exit;
                        name = role == Role.Exit ? "exit" : $"front door {index++}";
                    }
                    else
                    {
                        role = d.Other == fireRoom && !fireInStart ? Role.Hot : Role.Internal;
                        name = $"door {index++}";
                    }

                    var door = MakeDoor(context, room, d.Anchor, name, role);
                    made.Add(d);
                    if (d.Twin != null)
                    {
                        made.Add(d.Twin);
                    }

                    if (d == exitDoor)
                    {
                        _exit = door;
                    }
                    else if (role == Role.Exit && _exit == null)
                    {
                        _exit = door;
                    }
                }
            }

            if (_exit == null)
            {
                var far = RoomExitScenario.FarthestWall(exitRoom, RoomGeometry.Center(_start));
                if (far == null)
                {
                    error = "The far room has no walls in its scan. Re-run Space Setup.";
                    Object.Destroy(_root.gameObject);
                    return false;
                }

                var c = far.GetAnchorCenter();
                var floor = RoomGeometry.FloorY(exitRoom);
                _exit = ExitDoor.Create(_root, context.Assets, "exit", new Vector3(c.x, floor + 1.0f, c.z),
                    RoomGeometry.InwardNormal(exitRoom, far), 0.9f, 2.0f, false, true, null);
                Hook(_exit, Role.Exit);
            }

            BuildExitSign(context.Assets, _exit);

            // ── Alarm: in the user's room, by the way out ───────────────────
            var startExits = new List<(string name, Vector3 center, Vector3 normal, float width, float height, bool isVirtual)>();
            foreach (var kv in _doors)
            {
                if (_start.IsPositionInRoom(kv.Key.Center, false))
                {
                    startExits.Add((kv.Key.DisplayName, kv.Key.Center, kv.Key.Normal, 0.9f, 2.0f, false));
                }
            }

            var alarmAt = firstStep != null ? firstStep.Center : head;
            var alarmNormal0 = firstStep != null ? RoomGeometry.InwardNormal(_start, firstStep.Anchor) : Vector3.forward;
            var (alarmPos, alarmNormal, _) = RoomExitScenario.AlarmSpot(_start, startExits, alarmAt, alarmNormal0, 0.9f, _floorY);
            _alarm = FireAlarmStation.Create(_root, context.Assets, alarmPos + alarmNormal * 0.01f, alarmNormal);
            _alarm.OnPulled += () =>
            {
                context.Scorer.AlarmPulledEvent();
                _alarmObjective.Done = true;
            };

            // ── Smoke in every reachable room, thickest where the fire is ───
            foreach (var kv in hops)
            {
                var room = kv.Key;
                var floor = RoomGeometry.FloorY(room);
                var seconds = room == fireRoom ? 25f
                    : room == _start ? context.Settings.smokeDescendSeconds
                    : context.Settings.smokeDescendSeconds * (1.5f + 0.5f * kv.Value);
                var smoke = SmokeLayer.Create(_root, context.Assets, room.GetRoomBounds(), floor,
                    RoomGeometry.CeilingY(room, floor), room == fireRoom ? 0.9f : context.Settings.smokeMinHeight, seconds);
                _smokes.Add(smoke);
            }

            _atmosphere = Atmosphere.Create(_root, _fire, _alarm, _smokes[0]);
            context.Scorer.TimeoutLabel = "Didn't get out of the building in time";

            DrillLog.Info($"Evacuate ready: {rooms.Count} rooms, {hops.Count} connected, path of {_path.Count}, " +
                          $"fire {(fireInStart ? "in your room" : "in a side room")}, {_doors.Count} doors, " +
                          $"exit {(exitDoor != null ? "scanned" : "drawn")}.");

            foreach (var ps in _root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.isPlaying)
                {
                    _dormantParticles.Add(ps);
                }
            }

            foreach (var source in _root.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.isPlaying)
                {
                    _dormantAudio.Add(source);
                }
            }

            _root.gameObject.SetActive(false);
            error = null;
            return true;
        }

        private ExitDoor MakeDoor(DrillContext context, MRUKRoom room, MRUKAnchor anchor, string name, Role role)
        {
            var size = anchor.PlaneRect.HasValue ? anchor.PlaneRect.Value.size : new Vector2(0.9f, 2.0f);
            var door = ExitDoor.Create(_root, context.Assets, name, anchor.GetAnchorCenter(),
                RoomGeometry.InwardNormal(room, anchor), size.x, size.y, role == Role.Hot, false, null);
            Hook(door, role);
            return door;
        }

        private void Hook(ExitDoor door, Role role)
        {
            _doors[door] = role;
            door.OnChecked += OnDoorChecked;
            door.OnOpened += OnDoorOpened;
        }

        private static Vector3? FireRoomDoor(List<DoorInfo> doors, MRUKRoom fireRoom)
        {
            foreach (var d in doors)
            {
                if (d.Room == fireRoom && d.Other != null)
                {
                    return d.Center;
                }
            }

            return null;
        }

        /// <summary>On furniture far from <paramref name="awayFrom"/>, or a far corner.</summary>
        private static Vector3 FirePosition(MRUKRoom room, Vector3? awayFrom, bool keepClear)
        {
            var floor = RoomGeometry.FloorY(room);
            var from = awayFrom ?? RoomGeometry.Center(room);
            MRUKAnchor best = null;
            var bestDistance = -1f;
            foreach (var f in RoomGeometry.MajorFurniture(room))
            {
                var d = RoomGeometry.FlatDistance(RoomGeometry.TopCenter(f), from);
                if (d > bestDistance)
                {
                    bestDistance = d;
                    best = f;
                }
            }

            if (best != null && (!keepClear || bestDistance > 1.5f))
            {
                return RoomGeometry.TopCenter(best);
            }

            return RoomGeometry.FarthestCorner(room, from, floor, 0.7f);
        }

        private void BuildExitSign(ProceduralAssets assets, ExitDoor exit)
        {
            var top = exit.Center + Vector3.up * 1.25f + exit.Normal * 0.05f;
            var sign = new GameObject("ExitSign").transform;
            sign.SetParent(_root, false);
            sign.SetPositionAndRotation(top, Quaternion.LookRotation(-exit.Normal, Vector3.up));
            assets.Primitive(PrimitiveType.Cube, "Panel", sign, Vector3.zero, new Vector3(0.42f, 0.16f, 0.02f),
                new Color(0.1f, 0.6f, 0.25f));
            var label = ProceduralAssets.Label("Text", sign, new Vector3(0f, 0f, -0.012f), "EXIT", 0.9f, Color.white);
            label.transform.localRotation = Quaternion.identity;
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(sign, false);
            glow.transform.localPosition = new Vector3(0f, 0f, -0.2f);
            glow.type = LightType.Point;
            glow.color = new Color(0.3f, 1f, 0.5f);
            glow.range = 1.5f;
            glow.intensity = 0.8f;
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

            foreach (var source in _dormantAudio)
            {
                if (source != null)
                {
                    source.Play();
                }
            }

            if (HeadLocator.Head != null)
            {
                _startHead = HeadLocator.Head.position;
                _standingHeight = Mathf.Clamp(_startHead.y - _floorY, 1.2f, 2.1f);
            }

            DrillLog.Info("Fire broke out (multi-room).");
        }

        public void Tick(float elapsed, float remaining)
        {
            if (IsFinished)
            {
                return;
            }

            var scorer = _ctx.Scorer;
            var head = HeadLocator.Head;
            if (head == null)
            {
                return;
            }

            var p = head.position;
            if (RoomGeometry.FlatDistance(p, _startHead) > 0.5f)
            {
                scorer.MarkReaction("moved", "Started moving");
            }

            scorer.TrackFrame(p, p.y - _floorY, _standingHeight, _heat.FireDistance, _heat.Heat, Time.deltaTime);

            var inSmoke = false;
            foreach (var smoke in _smokes)
            {
                inSmoke |= smoke.HeadInSmoke;
            }

            if (inSmoke)
            {
                scorer.AddSmokeTime(Time.deltaTime);
                if (!_wasInSmoke)
                {
                    scorer.SmokeEntered();
                }
            }

            _wasInSmoke = inSmoke;
            _smokeObjective.Failed = scorer.SmokeSeconds >= 3f;
            _smokeObjective.Done = !_smokeObjective.Failed && _smokes[0].IsLow;

            // Progress along the path: the furthest room on it the user has stood in.
            var step = RoomStep(p);
            if (step > _roomsReached)
            {
                _roomsReached = step;
                scorer.AddEvent($"Reached room {step + 1} of {_path.Count}", EventKind.Good);
            }

            if (!_alarm.Pulled)
            {
                Instruction = "Fire! Pull the alarm, then head for the EXIT.";
            }
            else if (_roomsReached < _path.Count - 1)
            {
                Instruction = "Your way out is blocked. Check the door to the next room, then go through.";
            }
            else
            {
                Instruction = "Go to the EXIT sign. Check the door, then open it (grip).";
            }

            if (remaining < 15f)
            {
                Instruction = "LEAVE NOW. " + Instruction;
            }

            Warning = _heat.Heat >= 0.65f ? "Too close to the fire! Back away."
                : inSmoke ? "You're in the smoke. Crouch down!"
                : null;
        }

        private int RoomStep(Vector3 position)
        {
            for (var i = _path.Count - 1; i > 0; i--)
            {
                if (_path[i].IsPositionInRoom(position, false))
                {
                    return i;
                }
            }

            return 0;
        }

        private void OnDoorChecked(ExitDoor door)
        {
            _ctx.Scorer.DoorChecked(door.DisplayName, door.IsHot);
        }

        private void OnDoorOpened(ExitDoor door)
        {
            if (IsFinished || !_doors.TryGetValue(door, out var role))
            {
                return;
            }

            if (!door.Checked)
            {
                _openedUnchecked = true;
                _checkObjective.Failed = true;
            }

            switch (role)
            {
                case Role.Internal:
                    // Propped open: the user walks through the real doorway.
                    _ctx.Scorer.AddEvent(door.Checked ? $"Went through {door.DisplayName}" : $"Opened {door.DisplayName} without checking",
                        door.Checked ? EventKind.Good : EventKind.Bad);
                    door.Lock();
                    door.gameObject.SetActive(false);
                    break;
                case Role.Hot:
                    _hotObjective.Failed = true;
                    _ctx.Scorer.Exited(door.DisplayName, true, door.Checked);
                    IsFinished = true;
                    break;
                default:
                    _hotObjective.Done = true;
                    _exitObjective.Done = true;
                    _checkObjective.Done = !_openedUnchecked;
                    _ctx.Scorer.Exited(door.DisplayName, false, door.Checked);
                    IsFinished = true;
                    break;
            }
        }

        public void Freeze()
        {
            foreach (var door in _doors.Keys)
            {
                if (door != null)
                {
                    door.Lock();
                }
            }

            _alarm?.Silence();
            if (_fire != null)
            {
                _fire.enabled = false;
            }

            foreach (var smoke in _smokes)
            {
                if (smoke != null)
                {
                    smoke.enabled = false;
                }
            }

            if (_heat != null)
            {
                _heat.enabled = false;
            }

            if (_atmosphere != null)
            {
                _atmosphere.enabled = false;
            }

            ControllerInput.StopAll();
        }

        public void Teardown()
        {
            Freeze();
            foreach (var smoke in _smokes)
            {
                if (smoke != null)
                {
                    Object.Destroy(smoke.gameObject);
                }
            }

            _smokes.Clear();
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
            }

            _doors.Clear();
        }
    }
}
