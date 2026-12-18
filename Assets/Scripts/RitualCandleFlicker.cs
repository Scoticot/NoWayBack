using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Animates all burning candle flames (Totem_Flame_*) on Ritual_Totem with organic per-flame wind sway
    /// and height flicker, synchronized with soft flickering warm candle PointLights.
    /// Zero per-frame allocations.
    /// </summary>
    public class RitualCandleFlicker : MonoBehaviour
    {
        [Header("Flame Motion")]
        [SerializeField] private float flickerSpeed = 6.2f;
        [SerializeField] private float scaleYAmplitude = 0.16f;
        [SerializeField] private float scaleXZAmplitude = 0.08f;
        [SerializeField] private float swayAngleDeg = 7.5f;

        [Header("Candle Lights")]
        [SerializeField] private Light[] candleLights;
        [SerializeField] private float lightFlickerAmplitude = 0.22f;

        private Transform[] _flames;
        private Vector3[] _baseScales;
        private Quaternion[] _baseRots;
        private float[] _flameSeeds;
        private Vector3 _localUpAxis = Vector3.forward; // Blender Z-up child under FBX -90 X root -> local Z is up; auto-detected in Awake!

        private float[] _baseLightIntensities;
        private float[] _lightSeeds;

        private void Awake()
        {
            var found = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Totem_Flame_"))
                    found.Add(t);
            }

            _flames = found.ToArray();
            _baseScales = new Vector3[_flames.Length];
            _baseRots = new Quaternion[_flames.Length];
            _flameSeeds = new float[_flames.Length];

            for (int i = 0; i < _flames.Length; i++)
            {
                _baseScales[i] = _flames[i].localScale;
                _baseRots[i] = _flames[i].localRotation;
                _flameSeeds[i] = i * 19.37f + 3.14f;
            }

            if (_flames.Length > 0)
            {
                // Detect whether flame's mesh up is local Z (Blender FBX) or local Y (baked)
                Vector3 localUpInWorld = _flames[0].TransformDirection(Vector3.up);
                Vector3 localFwdInWorld = _flames[0].TransformDirection(Vector3.forward);
                _localUpAxis = Mathf.Abs(localFwdInWorld.y) > Mathf.Abs(localUpInWorld.y) ? Vector3.forward : Vector3.up;
            }

            if (candleLights == null || candleLights.Length == 0)
                candleLights = GetComponentsInChildren<Light>(true);

            _baseLightIntensities = new float[candleLights.Length];
            _lightSeeds = new float[candleLights.Length];
            for (int i = 0; i < candleLights.Length; i++)
            {
                _baseLightIntensities[i] = candleLights[i] != null ? candleLights[i].intensity : 0f;
                _lightSeeds[i] = i * 31.17f + 1.73f;
            }
        }

        private void Update()
        {
            float t = Time.time * flickerSpeed;
            bool zUp = _localUpAxis == Vector3.forward;

            for (int i = 0; i < _flames.Length; i++)
            {
                Transform f = _flames[i];
                if (f == null) continue;
                float s = _flameSeeds[i];

                float n1 = Mathf.PerlinNoise(t + s, 0.41f) * 0.65f + Mathf.PerlinNoise(t * 2.15f + s, 4.73f) * 0.35f;
                float n2 = Mathf.PerlinNoise(t * 0.85f + s, 9.12f) - 0.5f;
                float n3 = Mathf.PerlinNoise(t * 0.92f + s, 15.6f) - 0.5f;
                float centered = (n1 - 0.5f) * 2f;

                float hMul = 1f + centered * scaleYAmplitude;
                float wMul = 1f - centered * scaleXZAmplitude;

                Vector3 bs = _baseScales[i];
                f.localScale = zUp
                    ? new Vector3(bs.x * wMul, bs.y * wMul, bs.z * hMul)
                    : new Vector3(bs.x * wMul, bs.y * hMul, bs.z * wMul);

                float tiltA = n2 * 2f * swayAngleDeg;
                float tiltB = n3 * 2f * swayAngleDeg;
                f.localRotation = zUp
                    ? _baseRots[i] * Quaternion.Euler(tiltA, tiltB, 0f)
                    : _baseRots[i] * Quaternion.Euler(tiltA, 0f, tiltB);
            }

            float lt = Time.time * (flickerSpeed * 0.72f);
            for (int i = 0; i < candleLights.Length; i++)
            {
                Light l = candleLights[i];
                if (l == null) continue;
                float ls = _lightSeeds[i];
                float ln = Mathf.PerlinNoise(lt + ls, 2.19f) * 0.6f + Mathf.PerlinNoise(lt * 2.4f + ls, 7.81f) * 0.4f;
                float mul = 1f + (ln - 0.5f) * 2f * lightFlickerAmplitude;
                l.intensity = Mathf.Max(0.15f, _baseLightIntensities[i] * mul);
            }
        }
    }
}
