using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NoWayBack
{
    /// <summary>
    /// World-space independent Silent Hill (1999) drifting volumetric fog system:
    /// - Clouds live in true WORLD coordinates and drift solely with the forest wind.
    /// - They are NOT attached to the player and do NOT rotate with the player's camera:
    ///   the player walks freely INTO and THROUGH independent mist banks!
    /// - Clouds that drift out beyond the invisible far-fade horizon (> wrapRadius) are silently
    ///   recycled to the opposite far horizon (alpha = 0) so large 800m maps stay covered effortlessly.
    /// - Indoor cabin & watchtower rooms are excluded so outdoor fog stays outside.
    /// </summary>
    public class SilentHillDriftingFog : MonoBehaviour
    {
        [Header("Materials")]
        [SerializeField] private Material groundFogMaterial;
        [SerializeField] private Material midFogMaterial;

        [Header("World-Space Cloud Field")]
        [SerializeField] private int groundCloudCount = 52;
        [SerializeField] private int midCloudCount = 36;
        [SerializeField] private float fieldRadius = 54f; // > shader _FarFadeEnd (48m) so far recycling is 100% invisible!
        [SerializeField] private Vector2 groundWindVelocity = new Vector2(1.45f, -0.75f);
        [SerializeField] private Vector2 midWindVelocity = new Vector2(2.15f, -1.10f);
        [SerializeField] private float windGustStrength = 0.42f;
        [SerializeField] private float windGustSpeed = 0.35f;
        [SerializeField] private bool followMainCamera = true; // Only sets the invisible wrap-horizon center; clouds NEVER move with player!

        private struct MistCloud
        {
            public Transform tr;
            public MeshRenderer mr;
            public Vector2 worldXZ;      // TRUE independent world-space XZ coordinate!
            public float worldYaw;       // Fixed world-space yaw (does NOT spin with camera!)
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
        private readonly List<Mesh> _seededQuadMeshes = new List<Mesh>();

        private Terrain _terrain;
        private Transform _horizonCenter;
        private Light _flashlight;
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
            ResolveHorizonCenterAndFlashlight();
            CacheIndoorExclusions();
            BuildSeededQuadMeshes(12);
            SpawnWorldSpaceMistField();
            UpdateClouds(0f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _seededQuadMeshes.Count; i++)
                if (_seededQuadMeshes[i] != null) Destroy(_seededQuadMeshes[i]);
            _seededQuadMeshes.Clear();

            if (_cloudsRoot != null) Destroy(_cloudsRoot.gameObject);
            Shader.SetGlobalVector(PropFlashPos, Vector4.zero);
        }

        private void ResolveHorizonCenterAndFlashlight()
        {
            if (followMainCamera)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _horizonCenter = pc.transform;
                else if (Camera.main != null) _horizonCenter = Camera.main.transform;
            }
            if (_horizonCenter == null) _horizonCenter = transform;

            var fc = FindAnyObjectByType<FlashlightController>();
            if (fc != null) _flashlight = fc.GetComponentInChildren<Light>(true);
        }

        private void CacheIndoorExclusions()
        {
            _indoorExclusionBounds.Clear();

            var cabin = GameObject.Find("Forester_Cabin");
            if (cabin != null)
            {
                Vector3 c = cabin.transform.position + Vector3.up * 2.2f;
                _indoorExclusionBounds.Add(new Bounds(c, new Vector3(9.5f, 6.5f, 9.5f)));
            }

            var wt = GameObject.Find("Fire_Watchtower");
            if (wt != null)
            {
                Vector3 wc = wt.transform.TransformPoint(new Vector3(0f, 11.8f, 0f));
                _indoorExclusionBounds.Add(new Bounds(wc, new Vector3(7.2f, 5.2f, 7.2f)));
            }
        }

        private void BuildSeededQuadMeshes(int variantCount)
        {
            _seededQuadMeshes.Clear();
            for (int i = 0; i < variantCount; i++)
            {
                float seed = (i + 0.37f) / variantCount;
                var m = new Mesh { name = $"SH_WorldFogQuad_{i:00}" };
                m.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f)
                };
                m.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(1f, 1f),
                    new Vector2(0f, 1f)
                };
                m.uv2 = new[]
                {
                    new Vector2(seed, 0f),
                    new Vector2(seed, 0f),
                    new Vector2(seed, 0f),
                    new Vector2(seed, 0f)
                };
                m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateNormals();
                m.RecalculateBounds();
                _seededQuadMeshes.Add(m);
            }
        }

        private void SpawnWorldSpaceMistField()
        {
            if (groundFogMaterial == null && midFogMaterial == null) return;

            var rootGo = new GameObject("SH_DriftingFog_RuntimeClouds");
            rootGo.layer = _ignoreRaycastLayer;
            _cloudsRoot = rootGo.transform;

            Vector3 startCenter = _horizonCenter != null ? _horizonCenter.position : transform.position;
            var rng = new System.Random(1999);
            float diameter = fieldRadius * 2f;

            // Layer 1: Low ground-hugging rolling mist banks at independent world-space positions & varied orientations
            Material gMat = groundFogMaterial != null ? groundFogMaterial : midFogMaterial;
            for (int i = 0; i < groundCloudCount; i++)
            {
                float wx = startCenter.x + ((float)rng.NextDouble() - 0.5f) * diameter;
                float wz = startCenter.z + ((float)rng.NextDouble() - 0.5f) * diameter;
                float sx = 12.0f + (float)rng.NextDouble() * 9.0f;
                float sy = 3.4f + (float)rng.NextDouble() * 2.8f;
                float h = 1.0f + (float)rng.NextDouble() * 1.4f;
                // Spread world yaws evenly across 0..180° (0, 30, 60, 90, 120, 150 + jitter) so every viewing angle sees thick volumetric mist!
                float yaw = ((i % 6) * 30f) + (float)(rng.NextDouble() * 24.0 - 12.0);
                CreateCloud($"SH_GroundMist_{i:00}", gMat, _seededQuadMeshes[i % _seededQuadMeshes.Count],
                    new Vector2(wx, wz), yaw, h, sx, sy, 0.78f + (float)rng.NextDouble() * 0.45f, (float)rng.NextDouble() * 6.28f, true);
            }

            // Layer 2: Mid-height drifting volumetric mist banks weaving through pine trunks
            Material mMat = midFogMaterial != null ? midFogMaterial : groundFogMaterial;
            for (int i = 0; i < midCloudCount; i++)
            {
                float wx = startCenter.x + ((float)rng.NextDouble() - 0.5f) * diameter;
                float wz = startCenter.z + ((float)rng.NextDouble() - 0.5f) * diameter;
                float sx = 15.0f + (float)rng.NextDouble() * 10.0f;
                float sy = 4.8f + (float)rng.NextDouble() * 3.4f;
                float h = 2.0f + (float)rng.NextDouble() * 2.8f;
                float yaw = ((i % 6) * 30f + 15f) + (float)(rng.NextDouble() * 24.0 - 12.0);
                CreateCloud($"SH_MidMist_{i:00}", mMat, _seededQuadMeshes[(i + 5) % _seededQuadMeshes.Count],
                    new Vector2(wx, wz), yaw, h, sx, sy, 0.76f + (float)rng.NextDouble() * 0.50f, (float)rng.NextDouble() * 6.28f, false);
            }
        }

        private void CreateCloud(string name, Material mat, Mesh quadMesh, Vector2 worldXZ, float worldYaw, float h, float sx, float sy, float speedMul, float phase, bool isGround)
        {
            var go = new GameObject(name);
            go.layer = _ignoreRaycastLayer;
            go.transform.SetParent(_cloudsRoot, false);
            go.transform.localScale = new Vector3(sx, sy, 1f);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = quadMesh;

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
                worldXZ = worldXZ,
                worldYaw = worldYaw,
                heightAboveGround = h,
                baseScaleX = sx,
                baseScaleY = sy,
                speedMul = speedMul,
                phase = phase,
                bobAmp = isGround ? 0.20f : 0.40f,
                rollAmp = isGround ? 2.5f : 4.0f,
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
            if (_horizonCenter == null) ResolveHorizonCenterAndFlashlight();
            if (_horizonCenter == null) return;

            Vector3 centerPos = _horizonCenter.position;
            float t = Time.time;
            float diameter = fieldRadius * 2f;

            float gust = 1.0f + Mathf.Sin(t * windGustSpeed) * windGustStrength;
            Vector2 gWind = groundWindVelocity * gust;
            Vector2 mWind = midWindVelocity * gust;

            for (int i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                Vector2 wind = c.isGroundLayer ? gWind : mWind;

                // Move cloud strictly in WORLD space by wind ONLY — completely decoupled from player movement!
                float sway = Mathf.Sin(t * 0.42f + c.phase) * 0.22f;
                c.worldXZ.x += (wind.x + sway) * c.speedMul * dt;
                c.worldXZ.y += (wind.y - sway * 0.5f) * c.speedMul * dt;

                // Silently recycle clouds ONLY when they are beyond the invisible far-fade horizon (> fieldRadius)!
                float dx = c.worldXZ.x - centerPos.x;
                float dz = c.worldXZ.y - centerPos.z;
                if (dx > fieldRadius) c.worldXZ.x -= Mathf.Floor((dx + fieldRadius) / diameter) * diameter;
                else if (dx < -fieldRadius) c.worldXZ.x += Mathf.Floor((-dx + fieldRadius) / diameter) * diameter;

                if (dz > fieldRadius) c.worldXZ.y -= Mathf.Floor((dz + fieldRadius) / diameter) * diameter;
                else if (dz < -fieldRadius) c.worldXZ.y += Mathf.Floor((-dz + fieldRadius) / diameter) * diameter;

                float groundY = SampleGroundY(c.worldXZ.x, c.worldXZ.y, centerPos.y);
                float bob = Mathf.Sin(t * 0.50f + c.phase) * c.bobAmp;
                Vector3 finalPos = new Vector3(c.worldXZ.x, groundY + c.heightAboveGround + bob, c.worldXZ.y);

                c.tr.position = finalPos;

                // Fixed independent world yaw (ZERO camera rotation!) + lazy roll sway
                float roll = Mathf.Sin(t * 0.28f + c.phase * 1.7f) * c.rollAmp;
                c.tr.rotation = Quaternion.Euler(0f, c.worldYaw, roll);

                float pulse = 1.0f + Mathf.Sin(t * 0.38f + c.phase) * 0.06f;
                c.tr.localScale = new Vector3(c.baseScaleX * pulse, c.baseScaleY * (1.5f - pulse * 0.5f), 1f);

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
