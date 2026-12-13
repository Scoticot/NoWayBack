using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Smooth allocation-free Perlin-noise flicker for fireplace and lantern lights.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField] private float amplitude = 0.25f;
        [SerializeField] private float speed = 3.2f;

        private Light _light;
        private float _baseIntensity;
        private float _seed;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _seed = (transform.position.x * 13.7f + transform.position.z * 7.3f) % 100f;
        }

        private void Update()
        {
            if (_light == null) return;
            float t = Time.time * speed + _seed;
            float n = Mathf.PerlinNoise(t, 0.37f) * 0.7f + Mathf.PerlinNoise(t * 2.3f, 5.13f) * 0.3f;
            float offset = (n - 0.5f) * 2f * amplitude;
            _light.intensity = Mathf.Max(0.1f, _baseIntensity * (1f + offset));
        }
    }
}
