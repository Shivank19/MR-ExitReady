using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ExitReady
{
    [Serializable]
    public sealed class StudyRun
    {
        [Serializable]
        public struct Entry
        {
            public float t;
            public string kind, detail, room;
            public Vector3 position, look;
            public Quaternion headRotation;
        }

        [Serializable]
        public struct Waypoint
        {
            public string id, label;
            public Vector3 position;
            public float radius;
        }

        [Serializable]
        public struct RoomReference
        {
            public string uuid;
            public Vector3 position;
            public Quaternion rotation;
        }

        [Serializable]
        public struct Frame
        {
            public float t, smokeBottom, smokeRadius;
            public Vector3 hand, nozzle, tank;
            public Quaternion rotation, tankRotation;
            public bool tracked, held, spraying, leftTracked;
            public Vector3 leftHand, petPosition;
            public bool hasPet, noTank, hasPerson;
            public Vector3 person;
            public Quaternion leftRotation;
            public float[] heat;
        }

        public RoomReference[] rooms;
        public Vector3[] fires;
        public Vector3 alarmPosition;
        public List<Frame> frames = new();

        public const string Format = "exitready.run.v1";
        public string schema = Format;
        public string runId, utcStarted, scenario, mode, roomMode, layout, result;
        public float duration, walkedMeters, optimalMeters, stationarySeconds;
        public float firstMotionAt = -1, fireAt = -1, alarmAt = -1, extinguisherAt = -1;
        public bool coolOpened;
        public int earlyTriggers, score;
        public string grade, feedback;
        public float exitCheckedAt=-1;
        public int checkedDoors, hotAttempts;
        public float firstDoorCheck=-1;
        public string firePlacement;
        public string drill, protocol, blockedNode, detourNode;
        public string[] initialRoute;
        public float closureAt=-1, detourAt=-1, occupantAt=-1;
        public int corridorDoors, doorsPassed;
        public bool occupantSafe;
        public bool assisted, petSafe;
        public string kitchenActions;
        public int backtracks, trackingLosses;
        public float standingHeight, duckSeconds, smokeSeconds, belowSmokeSeconds;
        public float firstDuckAt = -1;
        public bool reachedExit, matchedOptimalRoute;
        public List<string> route = new();
        public string[] optimalRoute;
        public Waypoint[] waypoints;
        public List<Entry> entries = new();

        public static string Folder => Path.Combine(Application.persistentDataPath, "ExitReadyRuns");

        public static StudyRun Begin(Scenario scenario, IReadOnlyDictionary<string, Vector3> positions, bool headset,
            string layout, Func<Scenario.Node, float> radius = null)
        {
            var optimal = scenario.FindOptimal(positions);
            return new StudyRun
            {
                runId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
                    Guid.NewGuid().ToString("N")[..8],
                utcStarted = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                scenario = scenario.id,
                mode = headset ? "quest" : "desktop",
                layout = layout,
                optimalRoute = optimal.route,
                optimalMeters = optimal.meters,
                waypoints = scenario.nodes.Select(n => new Waypoint
                {
                    id = n.id, label = n.label, position = positions[n.id], radius = radius?.Invoke(n) ?? n.radius
                }).ToArray()
            };
        }

        public void Record(float time, string kind, string detail, string room, Transform head)
        {
            entries.Add(new Entry
            {
                t = time, kind = kind, detail = detail, room = room,
                position = head.position, look = head.forward, headRotation = head.rotation
            });
        }

        public void Visit(string node)
        {
            if (route.Count > 0 && route[^1] == node) return;
            if (route.Count > 1 && route[^2] == node) backtracks++;
            route.Add(node);
        }

        public void Complete(float time, string outcome)
        {
            duration = time;
            result = outcome;
            reachedExit = result == "exit_reached" || result.StartsWith("exit_reached_");
            matchedOptimalRoute = reachedExit && route.SequenceEqual(optimalRoute);
        }

        public string Save()
        {
            Directory.CreateDirectory(Folder);
            var path = Path.Combine(Folder, runId + ".json");
            if (File.Exists(path)) return path;
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(this, true));
            File.Move(temporary, path);
            return path;
        }

        public static StudyRun Open(string path)
        {
            var run = JsonUtility.FromJson<StudyRun>(File.ReadAllText(path));
            if (run == null || run.schema != Format || run.entries == null || run.entries.Count == 0 ||
                run.waypoints == null || run.waypoints.Length < 2 || run.route == null ||
                run.optimalRoute == null || run.duration < 0)
                throw new InvalidDataException("Select an ExitReady run JSON file.");
            return run;
        }
    }
}
