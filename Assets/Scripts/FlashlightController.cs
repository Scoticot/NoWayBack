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
        private bool _batteryDead;
        private float _batteryLevel = 1f;
        private float _lastDeadHintTime = -10f;
        private bool _firstToggleShown;
        private PlayerController _player;

        // Driven by nearby unphotographed spirits (0 = none, 1 = right next to spirit)
        private float _frameSpiritProximity;
        private float _smoothedSpiritProximity;

        public bool IsOn => _isOn && !_batteryDead;
        public bool IsBatteryDead => _batteryDead;
        public float BatteryLevel => _batteryDead ? 0f : _batteryLevel;
        public float CutsceneIntensityScale { get; set; } = 1f;
        public Transform LightTransform => flashlight != null ? flashlight.transform : transform;

        public void ForceState(bool on, bool ignoreDeadBattery = false)
        {
            if (_batteryDead && on && !ignoreDeadBattery)
                return;
            _isOn = on;
            if (flashlight != null)
                flashlight.enabled = on;
        }

        public void SetBatteryLevel(float level01)
        {
            _batteryLevel = Mathf.Clamp01(level01);
            if (_batteryLevel <= 0.001f)
                KillBattery();
        }

        public void KillBattery()
        {
            _batteryDead = true;
            _batteryLevel = 0f;
            _isOn = false;
            if (flashlight != null)
            {
                flashlight.intensity = 0f;
                flashlight.enabled = false;
            }
        }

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
                if (_batteryDead)
                {
                    flashlight.enabled = false;
                    _isOn = false;
                    ProceduralAudioManager.Instance?.PlayFlashlightClick(false);
                    if (Time.time - _lastDeadHintTime >= 3.2f)
                    {
                        _lastDeadHintTime = Time.time;
                        SubtitleUI.Instance?.Show("Батарейка села... Фонарик не включается.", 2.6f);
                    }
                    return;
                }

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

            _smoothedSpiritProximity = Mathf.MoveTowards(_smoothedSpiritProximity, _frameSpiritProximity, Time.deltaTime * 3.5f);
            _frameSpiritProximity = 0f;

            if (_batteryDead)
            {
                if (flashlight.enabled) flashlight.enabled = false;
                return;
            }

            if (!_isOn) return;

            float madness = SanityDirector.Instance != null ? SanityDirector.Instance.Madness01 : 0f;
            Color targetColor = Color.Lerp(normalColor, madnessColor, madness * 0.7f);
            // Subtle cold shift when near a ghost, warm dim orange shift as battery dies
            targetColor = Color.Lerp(targetColor, spiritColdColor, _smoothedSpiritProximity * 0.35f);
            if (_batteryLevel < 0.85f)
                targetColor = Color.Lerp(new Color(1f, 0.72f, 0.42f), targetColor, Mathf.InverseLerp(0.15f, 0.85f, _batteryLevel));
            flashlight.color = targetColor;

            float intensityMul = _batteryLevel;
            if (_batteryLevel < 0.75f)
            {
                // Dying-battery erratic filament sputter
                float sputter = Mathf.PerlinNoise(Time.time * 13.5f, 4.73f);
                if (sputter > 0.68f)
                    intensityMul *= Mathf.Lerp(1f, 0.22f, Mathf.InverseLerp(0.68f, 0.92f, sputter));
            }

            // Frequent eerie electromagnetic flickering near a spirit / ghost photo spot
            if (_smoothedSpiritProximity > 0.01f)
            {
                float t = Time.time;
                float strength = Mathf.Pow(_smoothedSpiritProximity, 0.72f);
                float freqBoost = Mathf.Lerp(0.85f, 1.35f, _smoothedSpiritProximity);

                // Rapid unstable bulb stutter + frequent sharp brief blackouts
                float fastWave = 0.5f + 0.5f * Mathf.Sin(t * 11.5f * freqBoost + Mathf.Sin(t * 4.3f) * 2.2f);
                float midNoise = Mathf.PerlinNoise(t * 7.8f * freqBoost, 3.17f);
                float stutterNoise = Mathf.PerlinNoise(t * 17.5f * freqBoost, 9.41f);

                float flickerFactor = Mathf.Lerp(0.18f, 1.0f, fastWave * 0.52f + (1f - midNoise) * 0.48f);

                // Frequent sharp dips so the flashlight unmistakably blinks near the ghost
                if (stutterNoise > 0.56f)
                {
                    float dipT = Mathf.InverseLerp(0.56f, 0.84f, stutterNoise);
                    float dipVal = Mathf.Lerp(0.28f, 0.04f, dipT);
                    flickerFactor = Mathf.Min(flickerFactor, dipVal);
                }

                intensityMul *= Mathf.Lerp(1f, flickerFactor, strength);
            }
            else if (madness > 0.15f)
            {
                // Subtle madness flicker only when sanity drops significantly
                float flickerThreshold = Mathf.Lerp(0.985f, 0.92f, madness);
                float noise = Mathf.PerlinNoise(Time.time * 14f, 0.5f);
                if (noise > flickerThreshold) intensityMul *= 0.35f;
            }

            flashlight.intensity = baseIntensity * intensityMul * Mathf.Clamp01(CutsceneIntensityScale);
        }
    }
}
