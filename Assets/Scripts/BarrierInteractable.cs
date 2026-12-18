using System.Collections;
using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Padlocked trailhead vehicle barrier:
    /// The boom is permanently chained and padlocked shut so no vehicle can drive down the forest trail.
    /// Pressing [E] rattles the heavy rusted padlock and reminds Daniel that he has to proceed on foot.
    /// </summary>
    public class BarrierInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform padlockTransform;
        [SerializeField] private string promptText = "Проверить замок";
        [SerializeField] private string lockedSubtitle = "Шлагбаум намертво заперт на ржавый замок — на машине дальше не проехать. Придётся идти пешком.";

        private Quaternion _basePadlockRot;
        private bool _padlockCached;
        private Coroutine _rattleRoutine;

        public bool IsLocked => true;
        public bool IsOpen => false;
        public string InteractionPrompt => promptText;

        private void Awake()
        {
            if (padlockTransform == null)
                padlockTransform = transform.Find("Barrier_Padlock");
            if (padlockTransform != null)
            {
                _basePadlockRot = padlockTransform.localRotation;
                _padlockCached = true;
            }
        }

        public void Interact()
        {
            ProceduralAudioManager.Instance?.PlayPadlockRattle(0.90f);

            if (!string.IsNullOrEmpty(lockedSubtitle))
                SubtitleUI.Instance?.Show(lockedSubtitle, 4.2f);

            if (padlockTransform != null)
            {
                if (_rattleRoutine != null) StopCoroutine(_rattleRoutine);
                _rattleRoutine = StartCoroutine(RattlePadlockRoutine());
            }
        }

        private IEnumerator RattlePadlockRoutine()
        {
            if (!_padlockCached && padlockTransform != null)
            {
                _basePadlockRot = padlockTransform.localRotation;
                _padlockCached = true;
            }

            float t = 0f;
            const float dur = 0.34f;
            while (t < dur && padlockTransform != null)
            {
                t += Time.deltaTime;
                float u = t / dur;
                float swing = Mathf.Sin(t * 58f) * (1f - u) * 14f;
                padlockTransform.localRotation = _basePadlockRot * Quaternion.Euler(swing * 0.4f, 0f, swing);
                yield return null;
            }
            if (padlockTransform != null)
                padlockTransform.localRotation = _basePadlockRot;
            _rattleRoutine = null;
        }
    }
}
