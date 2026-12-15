using UnityEngine;

namespace NoWayBack
{
    public class DoorInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform hingePivot;
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float openSpeed = 4.5f;
        [SerializeField] private bool isEndingDoor;

        private bool _isOpen;
        private Quaternion _closedRot;
        private Quaternion _openRot;

        public bool IsOpen => _isOpen;
        public event System.Action<bool> OnDoorToggled;

        public string InteractionPrompt => isEndingDoor
            ? "Войти в дверь"
            : (_isOpen ? "Закрыть дверь" : "Открыть дверь");

        public void Configure(Transform pivot, bool endingDoor)
        {
            hingePivot = pivot;
            isEndingDoor = endingDoor;
        }

        private void Start()
        {
            if (hingePivot == null) hingePivot = transform;
            _closedRot = hingePivot.localRotation;
            _openRot = _closedRot * Quaternion.Euler(0f, openAngle, 0f);
        }

        public void Interact()
        {
            if (isEndingDoor)
            {
                SanityDirector.Instance?.TriggerEnding();
                return;
            }

            _isOpen = !_isOpen;
            ProceduralAudioManager.Instance?.PlayDoorCreak();
            OnDoorToggled?.Invoke(_isOpen);
        }

        private void Update()
        {
            if (hingePivot == null || isEndingDoor) return;
            Quaternion target = _isOpen ? _openRot : _closedRot;
            hingePivot.localRotation = Quaternion.Slerp(hingePivot.localRotation, target, Time.deltaTime * openSpeed);
        }
    }
}
