// Copyright (c) MR-ExitReady contributors.

using MRExitReady.Common;
using UnityEngine;

namespace MRExitReady.Drill
{
    /// <summary>
    /// A layer of smoke that fills the room from the ceiling down to <see cref="BottomY"/>, which
    /// lowers over the drill. It is built from three parts:
    /// <list type="bullet">
    /// <item>a translucent box for the continuous haze, which gets denser as the layer thickens,</item>
    /// <item>slow rolling puffs inside the layer, and</item>
    /// <item>a band of larger puffs along the underside, so the bottom edge is soft and moving
    /// instead of a flat plane.</item>
    /// </list>
    /// When the head is inside the layer the view darkens with how deep it is, and the time is
    /// counted ("standing in smoke"); crouching below the layer clears it.
    /// </summary>
    public class SmokeLayer : MonoBehaviour
    {
        public float BottomY { get; private set; }

        /// <summary>True while the headset is above the bottom of the smoke layer.</summary>
        public bool HeadInSmoke { get; private set; }

        /// <summary>True once the layer is low enough that a standing adult is in it.</summary>
        public bool IsLow => BottomY - _floorY < 1.5f;

        /// <summary>
        /// How fast the smoke banks down, 1 = as set up. Sealing the door gap slows it, for example.
        /// </summary>
        public float Rate { get; set; } = 1f;

        private float _floorY;
        private float _ceilingY;
        private float _minHeightAboveFloor;
        private float _descendSeconds;
        private float _elapsed;
        private Transform _volume;
        private Material _volumeMaterial;
        private GameObject _tint;
        private Material _tintMaterial;
        private float _tintAlpha;
        private ParticleSystem _clouds;
        private ParticleSystem _fringe;
        private Bounds _roomBounds;

        // Smoke from burning furniture is a warm, brownish dark grey.
        private static readonly Color VolumeColor = new(0.11f, 0.10f, 0.095f, 1f);
        private const float VolumeAlphaThin = 0.08f;
        private const float VolumeAlphaThick = 0.3f;

        private static readonly Color TintColor = new(0.1f, 0.09f, 0.08f, 1f);
        private const float TintAlphaMin = 0.3f;   // head just inside the layer
        private const float TintAlphaMax = 0.78f;  // head 0.5 m or more into it
        private const float TintFadeSpeed = 2.5f;  // alpha per second

        /// <summary>How far the haze box stops above the bottom edge; the fringe covers that band.</summary>
        private const float FringeBand = 0.25f;

        public static SmokeLayer Create(Transform parent, ProceduralAssets assets, Bounds roomBounds, float floorY,
            float ceilingY, float minHeightAboveFloor, float descendSeconds)
        {
            var go = new GameObject("SmokeLayer");
            go.transform.SetParent(parent, false);

            var layer = go.AddComponent<SmokeLayer>();
            layer._floorY = floorY;
            layer._ceilingY = ceilingY;
            layer._minHeightAboveFloor = minHeightAboveFloor;
            layer._descendSeconds = Mathf.Max(1f, descendSeconds);
            layer.BottomY = ceilingY;
            layer.Build(assets, roomBounds);
            return layer;
        }

        private void Build(ProceduralAssets assets, Bounds roomBounds)
        {
            _roomBounds = roomBounds;
            _clouds = BuildClouds(assets);
            _fringe = BuildFringe(assets);

            var volume = GameObject.CreatePrimitive(PrimitiveType.Cube);
            volume.name = "SmokeVolume";
            Destroy(volume.GetComponent<Collider>());
            volume.transform.SetParent(transform, false);
            _volume = volume.transform;

            _volumeMaterial = new Material(assets.SmokeVolume);
            SetAlpha(_volumeMaterial, VolumeColor, 0f);
            var renderer = volume.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _volumeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var c = roomBounds.center;
            _volume.position = new Vector3(c.x, _ceilingY, c.z);
            _volume.localScale = new Vector3(roomBounds.size.x + 0.2f, 0.001f, roomBounds.size.z + 0.2f);

            // Full-view tint shown when the head is in the smoke: a quad just in front of the eyes.
            var head = HeadLocator.Head;
            if (head != null)
            {
                _tint = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _tint.name = "SmokeTint";
                Destroy(_tint.GetComponent<Collider>());
                _tint.transform.SetParent(head, false);
                _tint.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                _tint.transform.localScale = new Vector3(0.6f, 0.4f, 1f);
                _tintMaterial = new Material(assets.SmokeVolume);
                SetAlpha(_tintMaterial, TintColor, 0f);
                var tintRenderer = _tint.GetComponent<MeshRenderer>();
                tintRenderer.sharedMaterial = _tintMaterial;
                tintRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _tint.SetActive(false);
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime * Mathf.Max(0f, Rate);
            var target = _floorY + _minHeightAboveFloor;
            var t = Mathf.Clamp01(_elapsed / _descendSeconds);
            // Ease out: smoke fills quickly at first, then slows as it banks down.
            BottomY = Mathf.Lerp(_ceilingY, target, 1f - (1f - t) * (1f - t));

            var thickness = Mathf.Max(0.001f, _ceilingY - BottomY);
            UpdateVolume(thickness);
            UpdateClouds(thickness);
            UpdateFringe(thickness);

            var head = HeadLocator.Head;
            // Only counts inside this layer's room footprint (other rooms have their own layer).
            HeadInSmoke = head != null && HeadLocator.HasTrackedHead && head.position.y > BottomY &&
                          InFootprint(head.position);
            UpdateTint(HeadInSmoke ? head.position.y - BottomY : -1f);
        }

        private void UpdateVolume(float thickness)
        {
            // The haze box stops a little above the edge so the fringe puffs make the boundary.
            var top = _ceilingY;
            var bottom = Mathf.Min(top - 0.001f, BottomY + FringeBand);
            var p = _volume.position;
            _volume.position = new Vector3(p.x, (top + bottom) * 0.5f, p.z);
            var s = _volume.localScale;
            _volume.localScale = new Vector3(s.x, top - bottom, s.z);

            // Thicker layer, denser haze: a thin layer under the ceiling is barely there.
            var density = Mathf.Clamp01(thickness / 1.4f);
            SetAlpha(_volumeMaterial, VolumeColor, Mathf.Lerp(VolumeAlphaThin, VolumeAlphaThick, density));
        }

        private void UpdateTint(float depth)
        {
            if (_tint == null)
            {
                return;
            }

            var target = depth < 0f ? 0f : Mathf.Lerp(TintAlphaMin, TintAlphaMax, Mathf.Clamp01(depth / 0.5f));
            _tintAlpha = Mathf.MoveTowards(_tintAlpha, target, TintFadeSpeed * Time.deltaTime);
            _tint.SetActive(_tintAlpha > 0.01f);
            SetAlpha(_tintMaterial, TintColor, _tintAlpha);
        }

        /// <summary>
        /// Big, slow, dark puffs that churn inside the layer. Their emitter box tracks the layer,
        /// so the clouds visibly roll down from the ceiling as the smoke banks down.
        /// </summary>
        private ParticleSystem BuildClouds(ProceduralAssets assets)
        {
            var clouds = ProceduralAssets.Particles("SmokeClouds", transform, assets.ParticleSmoke);
            var main = clouds.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 220;

            var shape = clouds.shape;
            shape.shapeType = ParticleSystemShapeType.Box;

            var col = clouds.colorOverLifetime;
            col.enabled = true;
            col.color = ProceduralAssets.Gradient(
                (new Color(0.12f, 0.11f, 0.10f, 0f), 0f),
                (new Color(0.10f, 0.095f, 0.09f, 0.42f), 0.25f),
                (new Color(0.16f, 0.15f, 0.14f, 0.36f), 0.75f),
                (new Color(0.2f, 0.19f, 0.18f, 0f), 1f));

            var rot = clouds.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var size = clouds.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.4f));

            // A slow sideways drift, so the whole layer seems to flow across the room.
            var vel = clouds.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var noise = clouds.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;

            clouds.transform.rotation = Quaternion.identity;
            clouds.Play();
            return clouds;
        }

        /// <summary>
        /// The underside of the layer: wide, flattened-looking puffs in a thin band at
        /// <see cref="BottomY"/> that sag and curl, so the edge is soft and keeps moving.
        /// </summary>
        private ParticleSystem BuildFringe(ProceduralAssets assets)
        {
            var fringe = ProceduralAssets.Particles("SmokeFringe", transform, assets.ParticleSmoke);
            var main = fringe.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.03f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 160;

            var shape = fringe.shape;
            shape.shapeType = ParticleSystemShapeType.Box;

            var col = fringe.colorOverLifetime;
            col.enabled = true;
            col.color = ProceduralAssets.Gradient(
                (new Color(0.13f, 0.12f, 0.11f, 0f), 0f),
                (new Color(0.12f, 0.11f, 0.10f, 0.38f), 0.3f),
                (new Color(0.15f, 0.14f, 0.13f, 0.3f), 0.7f),
                (new Color(0.18f, 0.17f, 0.16f, 0f), 1f));

            var rot = fringe.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            // Slight downward sag, like smoke curling under its own edge.
            var vel = fringe.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.035f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

            var noise = fringe.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;

            fringe.transform.rotation = Quaternion.identity;
            fringe.Play();
            return fringe;
        }

        private void UpdateClouds(float thickness)
        {
            if (_clouds == null)
            {
                return;
            }

            var c = _roomBounds.center;
            _clouds.transform.position = new Vector3(c.x, BottomY + thickness * 0.5f, c.z);
            var shape = _clouds.shape;
            shape.scale = new Vector3(_roomBounds.size.x, Mathf.Max(0.05f, thickness * 0.8f), _roomBounds.size.z);

            // More puffs as the layer gets thicker; a thin layer just under the ceiling stays light.
            var area = Mathf.Max(1f, _roomBounds.size.x * _roomBounds.size.z);
            var emission = _clouds.emission;
            emission.rateOverTime = Mathf.Clamp(area * (0.4f + 2.0f * thickness), 2f, 32f);
        }

        private void UpdateFringe(float thickness)
        {
            if (_fringe == null)
            {
                return;
            }

            var c = _roomBounds.center;
            _fringe.transform.position = new Vector3(c.x, BottomY + FringeBand * 0.4f, c.z);
            var shape = _fringe.shape;
            shape.scale = new Vector3(_roomBounds.size.x, FringeBand, _roomBounds.size.z);

            // The edge only needs puffs once there is a visible layer to have an edge.
            var area = Mathf.Max(1f, _roomBounds.size.x * _roomBounds.size.z);
            var emission = _fringe.emission;
            emission.rateOverTime = thickness < 0.15f ? 0f : Mathf.Clamp(area * 1.1f, 4f, 26f);
        }

        private bool InFootprint(Vector3 p) =>
            p.x >= _roomBounds.min.x - 0.1f && p.x <= _roomBounds.max.x + 0.1f &&
            p.z >= _roomBounds.min.z - 0.1f && p.z <= _roomBounds.max.z + 0.1f;

        private static void SetAlpha(Material material, Color color, float alpha)
        {
            color.a = alpha;
            ProceduralAssets.SetColor(material, color);
        }

        private void OnDisable()
        {
            // Frozen at the end of the drill: don't leave the view tinted over the debrief.
            HeadInSmoke = false;
            _tintAlpha = 0f;
            if (_tint != null)
            {
                _tint.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_tint != null)
            {
                Destroy(_tint);
            }
        }
    }
}
