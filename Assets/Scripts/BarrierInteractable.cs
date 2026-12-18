using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Interactive trailhead boom barrier:
    /// - Press [E] while looking at the red-white boom arm to raise or lower it smoothly around its pivot post.
    /// - Players can also crouch (Ctrl / C) underneath the closed boom bar cleanly without invisible wall blockers.
    /// </summary>
    public class BarrierInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform armPivot;
        [SerializeField] private float closedAngleZ = 0f;
        [SerializeField] private float openAngleZ = 72f;
        [SerializeField] private float swingSpeed = 4.2f;

        private bool _isOpen;
        private Quaternion _closedRot;
        private Quaternion _openRot;

        public bool IsOpen => _isOpen;
        public string InteractionPrompt => _isOpen ? "Опустить шлагбаум" : "Поднять шлагбаум";

        private void Awake()
        {
            if (armPivot == null)
                armPivot = transform.Find("Barrier_Arm");

            if (armPivot != null)
            {
                Vector3 baseEuler = armPivot.localEulerAngles;
                _closedRot = Quaternion.Euler(baseEuler.x, baseEuler.y, closedAngleZ);
                _openRot = Quaternion.Euler(baseEuler.x, baseEuler.y, openAngleZ);
            }
        }

        public void Interact()
        {
            _isOpen = !_isOpen;
            ProceduralAudioManager.Instance?.PlayDoorCreak();
        }

        private void Update()
        {
            if (armPivot == null) return;
            Quaternion target = _isOpen ? _openRot : _closedRot;
            armPivot.localRotation = Quaternion.Slerp(armPivot.localRotation, target, Time.deltaTime * swingSpeed);
        }
    }
}
