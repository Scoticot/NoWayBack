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
        [SerializeField] private float offAngleX = 28f;
        [SerializeField] private float onAngleX = -28f;

        private bool _isOn;
        private float _currentAngleX;

        public bool IsOn => _isOn;
        public string InteractionPrompt => _isOn ? "Выключить свет" : "Включить свет";

        public void Configure(WatchtowerCorpseRevealEvent evt, Transform lever)
        {
            revealEvent = evt;
            leverPivot = lever;
        }

        private void Awake()
        {
            if (revealEvent == null)
                revealEvent = GetComponentInParent<WatchtowerCorpseRevealEvent>();
            if (leverPivot == null)
                leverPivot = transform.Find("Switch_Lever");

            _currentAngleX = offAngleX;
            if (leverPivot != null)
                leverPivot.localRotation = Quaternion.Euler(_currentAngleX, 0f, 0f);
        }

        private void Update()
        {
            if (leverPivot == null) return;
            float target = _isOn ? onAngleX : offAngleX;
            if (Mathf.Abs(_currentAngleX - target) > 0.1f)
            {
                _currentAngleX = Mathf.MoveTowards(_currentAngleX, target, Time.deltaTime * 420f);
                leverPivot.localRotation = Quaternion.Euler(_currentAngleX, 0f, 0f);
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
