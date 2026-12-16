using UnityEngine;
using UnityEngine.InputSystem;

namespace NoWayBack
{
    public class FlashlightController : MonoBehaviour
    {
        public static FlashlightController Instance { get; private set; }

        [SerializeField] private Light flashlight;
        [SerializeField] private float baseIntensity = 58.0f;
        [SerializeField] private float spotRange = 58f;
        [SerializeField] private float spotAngle = 70f;
        [SerializeField] private float innerSpotAngle = 34f;
        [SerializeField] private Color normalColor = new Color(1f, 0.96f, 0.88f);
        [SerializeField] private Color madnessColor = new Color(1f, 0.45f, 0.38f);
        [SerializeField] private Color spiritColdColor = new Color(0.84f, 0.91f, 1f);

        private bool _isOn = true;
        private bool _firstToggleShown;
        private PlayerController _player;

        // Driven by nearby unphotographed spirits (0 = none, 1 = right next to spirit)
        private float _frameSpiritProximity;
        private float _smoothedSpiritProximity;

        private void Awake()
        {
            Instance = this;
            _player = GetComponentInParent<PlayerController>();
            if (flashlight == null)
                flashlight = GetComponentInChildren<Light>();

            if (flashlight != null)
            {
                flashlight.type = LightType.Spot;
                flashlight.range = spotRange;
                flashlight.spotAngle = spotAngle;
                flashlight.innerSpotAngle = innerSpotAngle;
                flashlight.intensity = baseIntensity;
                flashlight.color = normalColor;
            }
        }

        /// <summary>
        /// Called each frame by nearby active spirits so the flashlight slowly flickers near them.
        /// </summary>
        public void ReportSpiritProximity(float proximity01)
        {
            if (proximity01 > _frameSpiritProximity)
                _frameSpiritProximity = Mathf.Clamp01(proximity01);
        }

        private void Update()
        {
            if (flashlight == null) return;
            if (_player != null && _player.ControlsLocked) return;

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                _isOn = !_isOn;
                flashlight.enabled = _isOn;
                ProceduralAudioManager.Instance?.PlayFlashlightClick(_isOn);

                if (_isOn && !_firstToggleShown)
                {
                    _firstToggleShown = true;
                    SubtitleUI.Instance?.Show("Без фонарика в этой темноте вообще ничего не видно.", 3.5f);
                }
            }
        }

        private void LateUpdate()
        {
            if (flashlight == null)
            {
                _frameSpiritProximity = 0f;
                return;
            }

            _smoothedSpiritProximity = Mathf.MoveTowards(_smoothedSpiritProximity, _frameSpiritProximity, Time.deltaTime * 1.8f);
            _frameSpiritProximity = 0f;

            if (!_isOn) return;

            float madness = SanityDirector.Instance != null ? SanityDirector.Instance.Madness01 : 0f;
            Color targetColor = Color.Lerp(normalColor, madnessColor, madness * 0.7f);
            // Subtle cold shift when near a ghost
            targetColor = Color.Lerp(targetColor, spiritColdColor, _smoothedSpiritProximity * 0.35f);
            flashlight.color = targetColor;

            float intensityMul = 1f;

            // Slow eerie flickering near a spirit (replaces old audio marker ping)
            if (_smoothedSpiritProximity > 0.01f)
            {
                float t = Time.time;
                // Slow organic power-drain wave (~1.4s - 2.6s rhythm) + occasional slow dip
                float slowWave = 0.5f + 0.5f * Mathf.Sin(t * 2.4f + Mathf.Sin(t * 0.9f) * 1.6f);
                float slowNoise = Mathf.PerlinNoise(t * 1.55f, 3.17f);
                float dip = Mathf.SmoothStep(0.38f, 0.08f, Mathf.InverseLerp(0.62f, 0.92f, slowNoise));
                float flickerFactor = Mathf.Lerp(0.32f, 1.0f, slowWave * 0.65f + (1f - slowNoise) * 0.35f);
                flickerFactor = Mathf.Min(flickerFactor, dip < 0.37f ? dip : flickerFactor);

                intensityMul = Mathf.Lerp(1f, flickerFactor, _smoothedSpiritProximity);
            }
            else if (madness > 0.15f)
            {
                // Subtle madness flicker only when sanity drops significantly
                float flickerThreshold = Mathf.Lerp(0.985f, 0.92f, madness);
                float noise = Mathf.PerlinNoise(Time.time * 14f, 0.5f);
                if (noise > flickerThreshold) intensityMul = 0.35f;
            }

            flashlight.intensity = baseIntensity * intensityMul;
        }
    }
}
