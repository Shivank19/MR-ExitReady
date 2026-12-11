// Copyright (c) MR-ExitReady contributors.

using System;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using MRExitReady.Common;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace MRExitReady.Rooms
{
    /// <summary>
    /// Walkable-floor queries over a scanned room, ported from assignment A5's dog navigation.
    /// Builds a NavMesh at runtime with MRUK <see cref="SceneNavigation"/> (floor walkable,
    /// furniture as obstacles) and answers placement and route questions against it:
    /// <list type="bullet">
    /// <item><see cref="TryFindSafeSpot"/>: a floor point in the room, clear of furniture.</item>
    /// <item><see cref="TryFindApproach"/>: a reachable spot beside an object.</item>
    /// <item><see cref="PathLength"/>: shortest walking distance between two points.</item>
    /// <item><see cref="TryGetTabletop"/>: top surface pose and size of a table or counter.</item>
    /// </list>
    /// Every query falls back gracefully (returns false or NaN) when the NavMesh isn't built, so
    /// callers can keep their v1 placement as a fallback.
    /// </summary>
    public class RoomNav : MonoBehaviour
    {
        /// <summary>Furniture the NavMesh routes around.</summary>
        public const MRUKAnchor.SceneLabels Obstacles =
            MRUKAnchor.SceneLabels.TABLE | MRUKAnchor.SceneLabels.COUCH | MRUKAnchor.SceneLabels.OTHER |
            MRUKAnchor.SceneLabels.STORAGE | MRUKAnchor.SceneLabels.BED | MRUKAnchor.SceneLabels.SCREEN |
            MRUKAnchor.SceneLabels.LAMP | MRUKAnchor.SceneLabels.PLANT | MRUKAnchor.SceneLabels.INNER_WALL_FACE;

        /// <summary>Clearance a person needs, in metres (radius around the body).</summary>
        public const float PersonRadius = 0.25f;

        private const float PersonHeight = 1.6f;
        private const float SampleRadius = 0.6f;

        private static readonly TaggedLog Log = new("ExitReady-Rooms");

        private static readonly int[] ApproachAngles = { 0, 45, -45, 90, -90, 135, -135, 180 };

        private SceneNavigation _navigation;
        private NavMeshSurface _surface;

        /// <summary>The room this NavMesh was built for.</summary>
        public MRUKRoom Room { get; private set; }

        /// <summary>True once the NavMesh has been built for <see cref="Room"/>.</summary>
        public bool IsReady { get; private set; }

        private NavMeshQueryFilter Filter => new()
        {
            agentTypeID = _surface != null ? _surface.agentTypeID : 0,
            areaMask = NavMesh.AllAreas,
        };

        /// <summary>
        /// Builds a NavMesh for <paramref name="room"/> under <paramref name="parent"/>. Returns the
        /// component even if the build fails (check <see cref="IsReady"/>).
        /// </summary>
        public static RoomNav Create(Transform parent, MRUKRoom room)
        {
            // MRUK bakes in world coordinates, so the navigation object stays at the world origin.
            var go = new GameObject("RoomNav");
            go.SetActive(false);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
            }

            var nav = go.AddComponent<RoomNav>();
            nav.Room = room;
            nav._navigation = go.AddComponent<SceneNavigation>();
            nav._navigation.BuildOnSceneLoaded = MRUK.RoomFilter.None; // we build for our room below
            nav._navigation.NavigableSurfaces = MRUKAnchor.SceneLabels.FLOOR;
            nav._navigation.SceneObstacles = Obstacles;
            nav._navigation.AgentRadius = PersonRadius;
            nav._navigation.AgentHeight = PersonHeight;
            nav._navigation.AgentClimb = 0.05f;
            nav._navigation.Agents = new List<NavMeshAgent>();
            go.SetActive(true);
            nav.Build();
            return nav;
        }

        /// <summary>(Re)builds the NavMesh for <see cref="Room"/>.</summary>
        public void Build()
        {
            IsReady = false;
            if (Room == null || MRUK.Instance == null)
            {
                Log.Warn("No room to build a NavMesh for.");
                return;
            }

            try
            {
                _navigation.BuildSceneNavMeshForRoom(Room);
                _surface = GetComponent<NavMeshSurface>();
                IsReady = _surface != null && _surface.navMeshData != null;
                Log.Info(IsReady ? $"NavMesh built for {Room.name}." : "NavMesh build produced no data.");
            }
            catch (Exception e)
            {
                Log.Warn($"NavMesh build failed: {e.Message}");
            }
        }

        private void OnDestroy()
        {
            if (_navigation != null)
            {
                try
                {
                    _navigation.RemoveNavMeshData();
                    _navigation.ClearObstacles();
                }
                catch (Exception)
                {
                    // MRUK may already be gone when the scene unloads.
                }
            }
        }

        // ── Queries ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The walkable floor point nearest <paramref name="origin"/> that is inside the room and not
        /// inside a furniture volume. Tries the point itself, then 8 points <paramref name="ring"/>
        /// metres around it (from A5's spawn search).
        /// </summary>
        public bool TryFindSafeSpot(Vector3 origin, out Vector3 position, float ring = 0.6f)
        {
            if (IsReady)
            {
                for (var i = 0; i <= 8; i++)
                {
                    var offset = i == 0 ? Vector3.zero : Quaternion.Euler(0f, (i - 1) * 45f, 0f) * Vector3.forward * ring;
                    if (NavMesh.SamplePosition(origin + offset, out var hit, SampleRadius, Filter) && IsClear(hit.position))
                    {
                        position = hit.position;
                        return true;
                    }
                }
            }

            position = origin;
            return false;
        }

        /// <summary>
        /// A reachable floor spot beside <paramref name="anchor"/>, as seen from
        /// <paramref name="from"/>: tries the near side first, then 7 other directions, using the
        /// object's footprint so the spot is clear of it (from A5's approach search).
        /// </summary>
        public bool TryFindApproach(MRUKAnchor anchor, Vector3 from, out Vector3 position)
        {
            position = default;
            if (!IsReady || anchor == null)
            {
                return false;
            }

            var center = anchor.GetAnchorCenter();
            var toward = Vector3.ProjectOnPlane(from - center, Vector3.up).normalized;
            if (toward == Vector3.zero)
            {
                toward = Vector3.forward;
            }

            var path = new NavMeshPath();
            foreach (var angle in ApproachAngles)
            {
                var direction = Quaternion.Euler(0f, angle, 0f) * toward;
                var extent = HorizontalExtent(anchor, direction);
                var probe = center + direction * (extent + PersonRadius + 0.2f);
                probe.y = from.y;
                if (!NavMesh.SamplePosition(probe, out var hit, 0.4f, Filter) ||
                    Vector3.Dot(hit.position - center, direction) < extent + PersonRadius * 0.5f ||
                    !IsClear(hit.position))
                {
                    continue;
                }

                if (NavMesh.SamplePosition(from, out var start, SampleRadius, Filter) &&
                    (!NavMesh.CalculatePath(start.position, hit.position, Filter, path) ||
                     path.status != NavMeshPathStatus.PathComplete))
                {
                    continue;
                }

                position = hit.position;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Shortest walking distance from <paramref name="from"/> to <paramref name="to"/> on the
        /// floor, or NaN if either point is off the NavMesh or no full path exists.
        /// </summary>
        public float PathLength(Vector3 from, Vector3 to)
        {
            if (!IsReady ||
                !NavMesh.SamplePosition(from, out var a, 1.0f, Filter) ||
                !NavMesh.SamplePosition(to, out var b, 1.0f, Filter))
            {
                return float.NaN;
            }

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, Filter, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                return float.NaN;
            }

            var length = 0f;
            for (var i = 1; i < path.corners.Length; i++)
            {
                var d = path.corners[i] - path.corners[i - 1];
                d.y = 0f;
                length += d.magnitude;
            }

            return length;
        }

        /// <summary>
        /// The top surface of a table-like anchor: a pose on the surface (up = surface normal) and
        /// its size (x = across, y = depth), from the volume or the plane (from A5's tabletop code).
        /// </summary>
        public static bool TryGetTabletop(MRUKAnchor anchor, out Pose top, out Vector2 size)
        {
            top = default;
            size = default;
            if (anchor == null)
            {
                return false;
            }

            var frame = anchor.transform;
            if (anchor.VolumeBounds is Bounds box)
            {
                var axes = new[] { frame.right, frame.up, frame.forward };
                var upAxis = 0;
                for (var i = 1; i < axes.Length; i++)
                {
                    if (Mathf.Abs(axes[i].y) > Mathf.Abs(axes[upAxis].y))
                    {
                        upAxis = i;
                    }
                }

                if (Mathf.Abs(axes[upAxis].y) < 0.95f)
                {
                    return false;
                }

                var rightAxis = (upAxis + 1) % 3;
                var depthAxis = (upAxis + 2) % 3;
                var center = box.center;
                var sign = Mathf.Sign(axes[upAxis].y);
                center[upAxis] += sign * box.extents[upAxis];
                var up = axes[upAxis] * sign;
                top = new Pose(frame.TransformPoint(center), Quaternion.LookRotation(Vector3.Cross(axes[rightAxis], up), up));
                size = new Vector2(box.size[rightAxis] * Mathf.Abs(frame.lossyScale[rightAxis]),
                    box.size[depthAxis] * Mathf.Abs(frame.lossyScale[depthAxis]));
                return true;
            }

            if (anchor.PlaneRect is not Rect plane || Mathf.Abs(frame.forward.y) < 0.95f)
            {
                return false;
            }

            var normal = frame.forward * Mathf.Sign(frame.forward.y);
            top = new Pose(frame.TransformPoint(plane.center), Quaternion.LookRotation(Vector3.Cross(frame.right, normal), normal));
            size = new Vector2(plane.width * Mathf.Abs(frame.lossyScale.x), plane.height * Mathf.Abs(frame.lossyScale.y));
            return true;
        }

        // ── Helpers ─────────────────────────────────────────────────────────────

        private bool IsClear(Vector3 floorPoint) =>
            Room.IsPositionInRoom(floorPoint, testVerticalBounds: false) &&
            !Room.IsPositionInSceneVolume(floorPoint + Vector3.up * 0.3f);

        private static float HorizontalExtent(MRUKAnchor anchor, Vector3 direction)
        {
            var extents = anchor.VolumeBounds?.extents ??
                          (anchor.PlaneRect.HasValue ? (Vector3)(anchor.PlaneRect.Value.size * 0.5f) : Vector3.zero);
            var t = anchor.transform;
            return Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.right * extents.x), direction)) +
                   Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.up * extents.y), direction)) +
                   Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.forward * extents.z), direction));
        }
    }
}
