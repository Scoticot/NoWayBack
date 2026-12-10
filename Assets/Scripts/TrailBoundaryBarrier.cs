using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Invisible forest trail corridor barrier.
    /// Paired with a solid BoxCollider so the player cannot wander off the path,
    /// and displays Daniel's subtitle whenever the player bumps into it.
    /// </summary>
    public class TrailBoundaryBarrier : MonoBehaviour
    {
        [SerializeField] private string blockedPhrase = "Мне надо идти на расследование, а не скаута из себя строить.";
        [SerializeField] private float phraseDuration = 3.5f;
        [SerializeField] private float phraseCooldown = 4.2f;

        private static float _lastPhraseTime = -100f;

        private void OnTriggerEnter(Collider other)
        {
            TryNotify(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryNotify(other);
        }

        public void NotifyBlocked()
        {
            if (Time.time - _lastPhraseTime < phraseCooldown)
                return;

            _lastPhraseTime = Time.time;
            SubtitleUI.Instance?.Show(blockedPhrase, phraseDuration);
        }

        private void TryNotify(Collider other)
        {
            if (other == null) return;
            if (other.GetComponentInParent<PlayerController>() == null && !other.CompareTag("Player"))
                return;

            NotifyBlocked();
        }
    }
}
