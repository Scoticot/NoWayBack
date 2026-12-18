using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Interactive 3D wall light switch mounted beside the watchtower cabin door.
    /// The watchtower starts pitch dark; flipping this switch ON illuminates the cabin
    /// and triggers the corpse reveal & madness ("безумие") sequence.
    /// </summary>
    public class WatchtowerLightSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private WatchtowerCorpseRevealEvent revealEvent;
        [SerializeField] private Transform leverPivot;
        [SerializeField] private Light indicatorLight;
        [SerializeField] private float offAngleX = 28f;
        [SerializeField] private float onAngleX = -28f;
        [SerializeField] private float indicatorBaseIntensity = 0.24f;
        [SerializeField] private Color offIndicatorColor = new Color(1.0f, 0.36f, 0.10f);
        [SerializeField] private Color onIndicatorColor = new Color(0.32f, 0.92f, 0.45f);

        private bool _isOn;
        private float _currentAngleX;

        public bool IsOn => _isOn;
        public string InteractionPrompt => _isOn ? "Выключить свет" : "Включить свет";

        public void Configure(WatchtowerCorpseRevealEvent evt, Transform lever, Light glowLight = null)
        {
            revealEvent = evt;
            leverPivot = lever;
            if (glowLight != null) indicatorLight = glowLight;
        }

        private void Awake()
        {
            if (revealEvent == null)
                revealEvent = GetComponentInParent<WatchtowerCorpseRevealEvent>();
            if (leverPivot == null)
                leverPivot = transform.Find("Switch_Lever");
            if (indicatorLight == null)
                indicatorLight = GetComponentInChildren<Light>(true);

            _currentAngleX = offAngleX;
            if (leverPivot != null)
                leverPivot.localRotation = Quaternion.Euler(_currentAngleX, 0f, 0f);
            if (indicatorLight != null)
            {
                indicatorLight.color = offIndicatorColor;
                indicatorLight.intensity = indicatorBaseIntensity;
            }
        }

        private void Update()
        {
            if (leverPivot != null)
            {
                float target = _isOn ? onAngleX : offAngleX;
                if (Mathf.Abs(_currentAngleX - target) > 0.1f)
                {
                    _currentAngleX = Mathf.MoveTowards(_currentAngleX, target, Time.deltaTime * 420f);
                    leverPivot.localRotation = Quaternion.Euler(_currentAngleX, 0f, 0f);
                }
            }

            if (indicatorLight != null)
            {
                if (!_isOn)
                {
                    // Gentle pulsing warm neon standby indicator so player immediately spots switch in pitch darkness
                    float pulse = 0.72f + 0.38f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3.4f));
                    indicatorLight.color = offIndicatorColor;
                    indicatorLight.intensity = indicatorBaseIntensity * pulse;
                }
                else
                {
                    indicatorLight.color = onIndicatorColor;
                    indicatorLight.intensity = indicatorBaseIntensity * 0.25f;
                }
            }
        }

        public void Interact()
        {
            _isOn = !_isOn;
            ProceduralAudioManager.Instance?.PlayFlashlightClick(_isOn);

            if (revealEvent == null)
                revealEvent = GetComponentInParent<WatchtowerCorpseRevealEvent>();

            if (revealEvent != null)
                revealEvent.HandleLightSwitchToggled(_isOn);
        }
    }
}
