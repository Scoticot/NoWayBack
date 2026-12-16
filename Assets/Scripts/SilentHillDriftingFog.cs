using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoWayBack
{
    /// <summary>
    /// Spawns and animates multi-layer moving Silent Hill (1999) volumetric mist clouds around the player:
    /// - Low ground-hugging rolling fog curling over trails, grass, and tree bases (snapped to Terrain height).
    /// - Mid-height drifting fog veils floating between pine trunks and clearings.
    /// - Dynamically feeds player flashlight cone uniforms so swirling mist catches the flashlight beam.
    /// - Automatically fades clouds near indoor rooms (Forester Cabin & Watchtower Cabin) so fog stays outdoors.
    /// </summary>
    public class SilentHillDriftingFog : MonoBehaviour
    {
        [Header("Materials")]
        [SerializeField] private Material groundFogMaterial;
        [SerializeField] private Material midFogMaterial;

        [Header("Cloud Field Settings")]
        [SerializeField] private int groundCloudCount = 32;
        [SerializeField] private int midCloudCount = 24;
        [SerializeField] private float fieldRadius = 30f;
        [SerializeField] private Vector2 groundWindVelocity = new Vector2(1.45f, -0.75f);
        [SerializeField] private Vector2 midWindVelocity = new Vector2(2.10f, -1.10f);
        [SerializeField] private float windGustStrength = 0.45f;
        [SerializeField] private float windGustSpeed = 0.38f;
        [SerializeField] private bool followMainCamera = true;

        private struct MistCloud
        {
            public Transform tr;
            public MeshRenderer mr;
            public Vector3 localOffset;  // offset within wrap-around field [-fieldRadius, +fieldRadius]
            public float heightAboveGround;
            public float baseScaleX;
            public float baseScaleY;
            public float speedMul;
            public float phase;
            public float bobAmp;
            public float rollAmp;
            public bool isGroundLayer;
        }

        private readonly List<MistCloud> _clouds = new List<MistCloud>();
        private readonly List<Bounds> _indoorExclusionBounds = new List<Bounds>();

        private Terrain _terrain;
        private Transform _anchor;
        private Light _flashlight;
        private Mesh _sharedQuadMesh;
        private Transform _cloudsRoot;
        private int _ignoreRaycastLayer;

        private static readonly int PropFlashPos = Shader.PropertyToID("_SHFlashlightPos");
        private static readonly int PropFlashDir = Shader.PropertyToID("_SHFlashlightDir");
        private static readonly int PropFlashParams = Shader.PropertyToID("_SHFlashlightParams");

        private void Awake()
        {
            _ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (_ignoreRaycastLayer < 0) _ignoreRaycastLayer = 2;
        }

        private void Start()
        {
            _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
            ResolveAnchorAndFlashlight();
            CacheIndoorExclusions();
            BuildSharedQuadMesh();
            SpawnMistField();
            UpdateClouds(0f);
        }

        private void OnDestroy()
        {
            if (_sharedQuadMesh != null) Destroy(_sharedQuadMesh);
            if (_cloudsRoot != null) Destroy(_cloudsRoot.gameObject);
            // Reset global flashlight scatter so other scenes aren't affected
            Shader.SetGlobalVector(PropFlashPos, Vector4.zero);
        }

        private void ResolveAnchorAndFlashlight()
        {
            if (followMainCamera)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _anchor = pc.transform;
                else if (Camera.main != null) _anchor = Camera.main.transform;
            }
            if (_anchor == null) _anchor = transform;

            var fc = FindAnyObjectByType<FlashlightController>();
            if (fc != null) _flashlight = fc.GetComponentInChildren<Light>(true);
        }

        private void CacheIndoorExclusions()
        {
            _indoorExclusionBounds.Clear();

            // Keep thick outdoor mist from clipping inside Forester_Cabin interior
            var cabin = GameObject.Find("Forester_Cabin");
            if (cabin != null)
            {
                Vector3 c = cabin.transform.position + Vector3.up * 2.2f;
                _indoorExclusionBounds.Add(new Bounds(c, new Vector3(9.5f, 6.5f, 9.5f)));
            }

            // Keep thick outdoor mist from clipping inside Fire_Watchtower upper cabin interior
            var wt = GameObject.Find("Fire_Watchtower");
            if (wt != null)
            {
                Vector3 wc = wt.transform.TransformPoint(new Vector3(0f, 11.8f, 0f));
                _indoorExclusionBounds.Add(new Bounds(wc, new Vector3(7.2f, 5.2f, 7.2f)));
            }
        }

        private void BuildSharedQuadMesh()
        {
            _sharedQuadMesh = new Mesh { name = "SH_DriftingFogQuad" };
            _sharedQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            _sharedQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _sharedQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _sharedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _sharedQuadMesh.RecalculateNormals();
            _sharedQuadMesh.RecalculateBounds();
        }

        private void SpawnMistField()
        {
            if (groundFogMaterial == null && midFogMaterial == null) return;

            var rootGo = new GameObject("SH_DriftingFog_RuntimeClouds");
            rootGo.layer = _ignoreRaycastLayer;
            _cloudsRoot = rootGo.transform;

            var rng = new System.Random(1999);
            float diameter = fieldRadius * 2f;

            // Layer 1: Low ground-hugging rolling mist blankets curling over trail & grass
            Material gMat = groundFogMaterial != null ? groundFogMaterial : midFogMaterial;
            for (int i = 0; i < groundCloudCount; i++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * diameter;
                float oz = ((float)rng.NextDouble() - 0.5f) * diameter;
                float sx = 10.0f + (float)rng.NextDouble() * 8.5f;
                float sy = 3.2f + (float)rng.NextDouble() * 2.6f;
                float h = 1.0f + (float)rng.NextDouble() * 1.4f;
                CreateCloud($"SH_GroundMist_{i:00}", gMat, ox, oz, h, sx, sy, 0.80f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 6.28f, true);
            }

            // Layer 2: Mid-height drifting volumetric mist banks weaving through pine trunks (waist-to-canopy Silent Hill band)
            Material mMat = midFogMaterial != null ? midFogMaterial : groundFogMaterial;
            for (int i = 0; i < midCloudCount; i++)
            {
                float ox = ((float)rng.NextDouble() - 0.5f) * diameter;
                float oz = ((float)rng.NextDouble() - 0.5f) * diameter;
                float sx = 14.0f + (float)rng.NextDouble() * 9.5f;
                float sy = 4.6f + (float)rng.NextDouble() * 3.2f;
                float h = 2.0f + (float)rng.NextDouble() * 2.8f;
                CreateCloud($"SH_MidMist_{i:00}", mMat, ox, oz, h, sx, sy, 0.78f + (float)rng.NextDouble() * 0.52f, (float)rng.NextDouble() * 6.28f, false);
            }
        }

        private void CreateCloud(string name, Material mat, float ox, float oz, float h, float sx, float sy, float speedMul, float phase, bool isGround)
        {
            var go = new GameObject(name);
            go.layer = _ignoreRaycastLayer;
            go.transform.SetParent(_cloudsRoot, false);
            go.transform.localScale = new Vector3(sx, sy, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedQuadMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _clouds.Add(new MistCloud
            {
                tr = go.transform,
                mr = mr,
                localOffset = new Vector3(ox, 0f, oz),
                heightAboveGround = h,
                baseScaleX = sx,
                baseScaleY = sy,
                speedMul = speedMul,
                phase = phase,
                bobAmp = isGround ? 0.22f : 0.45f,
                rollAmp = isGround ? 3.5f : 5.5f,
                isGroundLayer = isGround
            });
        }

        private void LateUpdate()
        {
            UpdateFlashlightGlobals();
            UpdateClouds(Time.deltaTime);
        }

        private void UpdateClouds(float dt)
        {
            if (_clouds.Count == 0) return;
            if (_anchor == null) ResolveAnchorAndFlashlight();
            if (_anchor == null) return;

            Camera cam = Camera.main;
            Vector3 anchorPos = _anchor.position;
            float t = Time.time;
            float diameter = fieldRadius * 2f;

            // Gentle undulating Silent Hill wind gusts
            float gust = 1.0f + Mathf.Sin(t * windGustSpeed) * windGustStrength;
            Vector2 gWind = groundWindVelocity * gust;
            Vector2 mWind = midWindVelocity * gust;

            // Compute camera yaw for clean vertical cylindrical billboarding (never flips upside down!)
            float camYaw = cam != null ? cam.transform.eulerAngles.y : _anchor.eulerAngles.y;

            for (int i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                Vector2 wind = c.isGroundLayer ? gWind : mWind;

                // Physically drift the mist cloud with wind + subtle organic cross-sway
                float sway = Mathf.Sin(t * 0.45f + c.phase) * 0.25f;
                c.localOffset.x += (wind.x + sway) * c.speedMul * dt;
                c.localOffset.z += (wind.y - sway * 0.5f) * c.speedMul * dt;

                // Toroidal wrap around the player so clouds endlessly drift past from upwind to downwind
                Vector3 worldXZ = new Vector3(anchorPos.x + c.localOffset.x, 0f, anchorPos.z + c.localOffset.z);
                float dx = worldXZ.x - anchorPos.x;
                float dz = worldXZ.z - anchorPos.z;
                if (dx > fieldRadius) c.localOffset.x -= diameter;
                else if (dx < -fieldRadius) c.localOffset.x += diameter;
                if (dz > fieldRadius) c.localOffset.z -= diameter;
                else if (dz < -fieldRadius) c.localOffset.z += diameter;

                float wx = anchorPos.x + c.localOffset.x;
                float wz = anchorPos.z + c.localOffset.z;
                float groundY = SampleGroundY(wx, wz, anchorPos.y);
                float bob = Mathf.Sin(t * 0.55f + c.phase) * c.bobAmp;
                Vector3 finalPos = new Vector3(wx, groundY + c.heightAboveGround + bob, wz);

                c.tr.position = finalPos;

                // Vertical billboard facing camera + subtle lazy roll sway
                float roll = Mathf.Sin(t * 0.32f + c.phase * 1.7f) * c.rollAmp;
                c.tr.rotation = Quaternion.Euler(0f, camYaw, roll);

                // Subtle organic breathing scale pulse
                float pulse = 1.0f + Mathf.Sin(t * 0.42f + c.phase) * 0.08f;
                c.tr.localScale = new Vector3(c.baseScaleX * pulse, c.baseScaleY * (2.0f - pulse) * 0.5f + c.baseScaleY * 0.5f, 1f);

                // Hide outdoor mist cloud if it drifts straight inside Forester Cabin or Watchtower Cabin
                bool insideRoom = false;
                for (int b = 0; b < _indoorExclusionBounds.Count; b++)
                {
                    if (_indoorExclusionBounds[b].Contains(finalPos))
                    {
                        insideRoom = true;
                        break;
                    }
                }
                if (c.mr.enabled == insideRoom)
                    c.mr.enabled = !insideRoom;

                _clouds[i] = c;
            }
        }

        private float SampleGroundY(float wx, float wz, float fallbackY)
        {
            if (_terrain != null && _terrain.terrainData != null)
                return _terrain.SampleHeight(new Vector3(wx, 0f, wz)) + _terrain.transform.position.y;
            return fallbackY;
        }

        private void UpdateFlashlightGlobals()
        {
            if (_flashlight == null)
            {
                var fc = FindAnyObjectByType<FlashlightController>();
                if (fc != null) _flashlight = fc.GetComponentInChildren<Light>(true);
            }

            if (_flashlight != null && _flashlight.enabled && _flashlight.gameObject.activeInHierarchy && _flashlight.intensity > 0.05f)
            {
                Vector3 pos = _flashlight.transform.position;
                Vector3 dir = _flashlight.transform.forward;
                float outerRad = _flashlight.spotAngle * 0.5f * Mathf.Deg2Rad;
                float innerRad = _flashlight.innerSpotAngle * 0.5f * Mathf.Deg2Rad;
                float intensityNorm = Mathf.Clamp01(_flashlight.intensity / 58f);

                Shader.SetGlobalVector(PropFlashPos, new Vector4(pos.x, pos.y, pos.z, 1f));
                Shader.SetGlobalVector(PropFlashDir, new Vector4(dir.x, dir.y, dir.z, Mathf.Min(_flashlight.range, 38f)));
                Shader.SetGlobalVector(PropFlashParams, new Vector4(Mathf.Cos(outerRad), Mathf.Cos(innerRad), intensityNorm, 0f));
            }
            else
            {
                Shader.SetGlobalVector(PropFlashPos, Vector4.zero);
            }
        }
    }
}
