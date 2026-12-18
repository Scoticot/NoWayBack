using System.Collections;
using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Proximity trigger placed at Kholat-style Forester Map landmarks (forks) and false-branch dead ends.
    /// Shows contextual Daniel subtitles depending on whether he has picked up the Forester's map,
    /// and optionally fires an eerie dead-end shadow watcher scare + sound cue without unfair death.
    /// </summary>
    public class TrailLandmarkTrigger : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField] private float triggerRadius = 6.5f;
        [SerializeField] private float cooldownSeconds = 18f;
        [SerializeField] private bool triggerOnce = true;

        [Header("Subtitles")]
        [TextArea(2, 4)]
        [SerializeField] private string subtitleWithMap = "";
        [TextArea(2, 4)]
        [SerializeField] private string subtitleWithoutMap = "";
        [SerializeField] private float subtitleDuration = 5.5f;

        [Header("Dead-End Scare (Optional)")]
        [SerializeField] private bool isDeadEndScare;
        [SerializeField] private GameObject shadowWatcherVisual;
        [SerializeField] private float watcherVisibleSeconds = 2.4f;
        [SerializeField] private float stingerVolume = 0.62f;

        private Transform _player;
        private bool _triggered;
        private float _lastTriggerTime = -999f;
        private bool _scarePlayed;

        public void Configure(
            float radius,
            bool once,
            string withMap,
            string withoutMap,
            bool deadEndScare,
            GameObject watcherObj = null)
        {
            triggerRadius = radius;
            triggerOnce = once;
            subtitleWithMap = withMap;
            subtitleWithoutMap = withoutMap;
            isDeadEndScare = deadEndScare;
            shadowWatcherVisual = watcherObj;
        }

        private void Start()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
            if (shadowWatcherVisual != null)
                shadowWatcherVisual.SetActive(false);
        }

        private void Update()
        {
            if (_player == null) return;
            if (triggerOnce && _triggered) return;
            if (!triggerOnce && Time.time - _lastTriggerTime < cooldownSeconds) return;

            Vector3 a = transform.position;
            Vector3 b = _player.position;
            a.y = 0f;
            b.y = 0f;
            if ((a - b).sqrMagnitude > triggerRadius * triggerRadius)
                return;

            _triggered = true;
            _lastTriggerTime = Time.time;

            bool hasMap = NotebookUI.Instance != null && NotebookUI.Instance.HasMap;
            string line = hasMap ? subtitleWithMap : (!string.IsNullOrEmpty(subtitleWithoutMap) ? subtitleWithoutMap : subtitleWithMap);
            if (!string.IsNullOrEmpty(line))
                SubtitleUI.Instance?.Show(line, subtitleDuration);

            if (isDeadEndScare && !_scarePlayed)
            {
                _scarePlayed = true;
                ProceduralAudioManager.Instance?.PlayHorrorStinger(stingerVolume);
                if (shadowWatcherVisual != null)
                    StartCoroutine(FlashShadowWatcher());
            }
        }

        private IEnumerator FlashShadowWatcher()
        {
            shadowWatcherVisual.SetActive(true);
            Vector3 startPos = shadowWatcherVisual.transform.position;

            // Face player silently from behind the pines
            if (_player != null)
            {
                Vector3 look = _player.position - startPos;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    shadowWatcherVisual.transform.rotation = Quaternion.LookRotation(look.normalized);
            }

            yield return new WaitForSeconds(watcherVisibleSeconds);

            // Slowly slip back into the dark trees
            float t = 0f;
            const float fadeDur = 0.75f;
            while (t < fadeDur)
            {
                t += Time.deltaTime;
                shadowWatcherVisual.transform.position = startPos + Vector3.down * (t / fadeDur * 1.4f);
                yield return null;
            }

            shadowWatcherVisual.transform.position = startPos;
            shadowWatcherVisual.SetActive(false);
        }
    }
}
