using UnityEngine;
using UnityEngine.InputSystem;

namespace NoWayBack
{
    public class FlashlightController : MonoBehaviour
    {
        [SerializeField] private Light flashlight;
        [SerializeField] private float baseIntensity = 16.0f;
        [SerializeField] private float spotRange = 38f;
        [SerializeField] private float spotAngle = 58f;
        [SerializeField] private float innerSpotAngle = 28f;
        [SerializeField] private Color normalColor = new Color(1f, 0.96f, 0.88f);
        [SerializeField] private Color madnessColor = new Color(1f, 0.45f, 0.38f);

        private bool _isOn = true;
        private bool _firstToggleShown;
        private PlayerController _player;

        private void Awake()
        {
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

        private void Update()
        {
            if (flashlight == null) return;
            if (_player != null && _player.ControlsLocked) return;

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                _isOn = !_isOn;
                flashlight.enabled = _isOn;
                ProceduralAudioManager.Instance?.PlayFlashlightClick();

                if (_isOn && !_firstToggleShown)
                {
                    _firstToggleShown = true;
                    SubtitleUI.Instance?.Show("Батарейки почти сдохли... Еле пробивает туман.", 3.5f);
                }
            }

            if (_isOn)
            {
                float madness = SanityDirector.Instance != null ? SanityDirector.Instance.Madness01 : 0f;
                flashlight.color = Color.Lerp(normalColor, madnessColor, madness * 0.7f);

                // Subtle flicker increases with madness
                float flickerThreshold = Mathf.Lerp(0.985f, 0.92f, madness);
                float noise = Mathf.PerlinNoise(Time.time * 17f, 0.5f);
                flashlight.intensity = noise > flickerThreshold ? baseIntensity * 0.25f : baseIntensity;
            }
        }
    }
}
