using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace NoWayBack
{
    public interface IInteractable
    {
        string InteractionPrompt { get; }
        void Interact();
    }

    public class InteractionSystem : MonoBehaviour
    {
        [SerializeField] private float interactDistance = 3.2f;
        [SerializeField] private TextMeshProUGUI promptText;

        private PlayerController _player;
        private Camera _cam;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _cam = Camera.main;
        }

        public void SetPromptText(TextMeshProUGUI tmp) => promptText = tmp;

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            if (_player != null && _player.ControlsLocked)
            {
                if (promptText != null) promptText.text = "";
                return;
            }

            IInteractable target = null;
            var hits = Physics.RaycastAll(_cam.transform.position, _cam.transform.forward, interactDistance, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (_player != null && col.transform.IsChildOf(_player.transform)) continue;

                target = col.GetComponentInParent<IInteractable>();
                break;
            }

            if (promptText != null)
            {
                promptText.text = target != null ? $"[E] {target.InteractionPrompt}" : "";
            }

            var kb = Keyboard.current;
            if (target != null && kb != null && kb.eKey.wasPressedThisFrame)
            {
                target.Interact();
            }
        }
    }
}
