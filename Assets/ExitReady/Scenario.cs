using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ExitReady
{
    [Serializable]
    public sealed class Scenario
    {
        [Serializable]
        public sealed class Node
        {
            public string id, label;
            public float x, z, radius;
            public Vector3 Position => new(x, 0, z);
        }

        [Serializable]
        public sealed class Edge
        {
            public string from, to;
            public bool blocked;
        }

        public string id, start, exit, fire, alarm, extinguisher;
        public float fireAtSeconds, timeLimitSeconds, sampleHz;
        public Node[] nodes;
        public Edge[] edges;

        public static Scenario Load()
        {
            var asset = Resources.Load<TextAsset>("FixedScenario");
            if (!asset) throw new InvalidOperationException("FixedScenario.json is missing.");
            var scenario = JsonUtility.FromJson<Scenario>(asset.text);
            scenario.Validate();
            return scenario;
        }

        void Validate()
        {
            if (string.IsNullOrWhiteSpace(id) || nodes == null || nodes.Length < 2 || edges == null ||
                fireAtSeconds < 0 || timeLimitSeconds <= fireAtSeconds || sampleHz < 1 || sampleHz > 30 ||
                nodes.Any(n => n == null || string.IsNullOrWhiteSpace(n.id) || n.radius <= 0) ||
                nodes.Select(n => n.id).Distinct().Count() != nodes.Length)
                throw new InvalidOperationException("Invalid scenario timing or waypoints.");
            var map = DesktopPositions();
            if (new[] {start, exit, fire, alarm, extinguisher}.Any(n => n == null || !map.ContainsKey(n)) ||
                edges.Any(e => e == null || e.from == null || e.to == null ||
                    e.from == e.to || !map.ContainsKey(e.from) || !map.ContainsKey(e.to)) ||
                start == exit || FindOptimal(map).route.Length == 0)
                throw new InvalidOperationException("Invalid graph or no traversable route to the exit.");
        }

        public Dictionary<string, Vector3> DesktopPositions() => nodes.ToDictionary(n => n.id, n => n.Position);

        public (string[] route, float meters) FindOptimal(IReadOnlyDictionary<string, Vector3> positions)
        {
            var distance = nodes.ToDictionary(n => n.id, _ => float.PositiveInfinity);
            var previous = new Dictionary<string, string>();
            var pending = nodes.Select(n => n.id).ToList();
            distance[start] = 0;
            while (pending.Count != 0)
            {
                var current = pending.OrderBy(n => distance[n]).First();
                if (float.IsInfinity(distance[current]) || current == exit) break;
                pending.Remove(current);
                foreach (var edge in edges)
                {
                    if (edge.blocked) continue;
                    var next = edge.from == current ? edge.to : edge.to == current ? edge.from : null;
                    if (next == null || !pending.Contains(next)) continue;
                    float cost = distance[current] + HorizontalDistance(positions[current], positions[next]);
                    if (cost >= distance[next]) continue;
                    distance[next] = cost;
                    previous[next] = current;
                }
            }
            if (float.IsInfinity(distance[exit])) return (Array.Empty<string>(), 0);
            var route = new List<string> {exit};
            while (route[^1] != start) route.Add(previous[route[^1]]);
            route.Reverse();
            return (route.ToArray(), distance[exit]);
        }

        public static float HorizontalDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
