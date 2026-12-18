using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Smoothly fades the screen to black and loads the next scene when the player enters this trigger.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class SceneTransitionTrigger : MonoBehaviour
    {
        [Header("Target Scene")]
        [SerializeField] private string nextSceneName = "DeepForestLocation";
        [SerializeField] private float fadeDuration = 1.15f;
        [SerializeField] private float holdBlackDuration = 0.85f;
        [SerializeField] private string transitionSubtitle = "";
        [SerializeField] private bool triggerMapThrowCutscene = true;

        private bool _triggered;

        private void Reset()
        {
            var col = GetComponent<BoxCollider>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_triggered) return;
            if (!IsPlayer(other)) return;

            _triggered = true;
            StartCoroutine(TransitionRoutine());
        }

        private static bool IsPlayer(Collider other)
        {
            return other.GetComponentInParent<PlayerController>() != null || other.CompareTag("Player");
        }

        private IEnumerator TransitionRoutine()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) pc.ControlsLocked = true;

            if (NotebookUI.Instance != null)
                NotebookUI.Instance.ToggleNotebook(false, 0);
            if (pc != null) pc.ControlsLocked = true; // Re-assert lock after closing notebook

            PhotoCameraController.Instance?.StowCamera();
            ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);

            if (!string.IsNullOrEmpty(transitionSubtitle))
                SubtitleUI.Instance?.Show(transitionSubtitle, fadeDuration + 0.5f);

            // Create clean fullscreen black fade overlay
            var canvasGo = new GameObject("SceneFadeCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var imgGo = new GameObject("FadeBlack");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rect = imgGo.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = imgGo.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = false;

            float t = 0f;
            float dur = Mathf.Max(0.15f, fadeDuration);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t / dur);
                img.color = new Color(0f, 0f, 0f, a * a * (3f - 2f * a));
                yield return null;
            }
            img.color = Color.black;

            if (holdBlackDuration > 0.01f)
                yield return new WaitForSecondsRealtime(holdBlackDuration);

            if (Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                if (triggerMapThrowCutscene)
                    MapThrowCutscene.MarkPendingFromTransition();

                PlayerPrefs.SetString(MainMenuController.SavedScenePrefKey, nextSceneName);
                PlayerPrefs.Save();
                SceneManager.LoadScene(nextSceneName);
            }
            else
            {
                Debug.LogError($"[SceneTransitionTrigger] Scene '{nextSceneName}' is not in Build Settings!");
                if (pc != null) pc.ControlsLocked = false;
                Destroy(canvasGo);
                _triggered = false;
            }
        }
    }
}
