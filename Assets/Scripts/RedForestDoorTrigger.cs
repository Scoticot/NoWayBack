using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Interactive freestanding wooden door at the end of the RedForestNightmare corridor.
    /// Swings open on [E], fades smoothly to black, and either loads nextSceneName (when assigned later)
    /// or displays a clean chapter-end placeholder screen with a return-to-menu prompt.
    /// </summary>
    public class RedForestDoorTrigger : MonoBehaviour, IInteractable
    {
        [Header("Door Animation")]
        [SerializeField] private Transform doorLeafPivot;
        [SerializeField] private float openAngle = -96f;
        [SerializeField] private float openDuration = 1.6f;

        [Header("Next Scene (Leave empty for placeholder fade until next location is ready)")]
        [SerializeField] private string nextSceneName = "";
        [SerializeField] private string openSubtitle = "Куда... куда она ведёт?..";

        public string InteractionPrompt => _opened ? "" : "Открыть дверь";

        private bool _opened;

        public void SetDoorLeafPivot(Transform pivot) => doorLeafPivot = pivot;

        public void Interact()
        {
            if (_opened) return;
            _opened = true;
            StartCoroutine(OpenDoorSequence());
        }

        private IEnumerator OpenDoorSequence()
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) pc.ControlsLocked = true;
            ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);
            ProceduralAudioManager.Instance?.PlayDoorCreak();

            if (!string.IsNullOrEmpty(openSubtitle))
                SubtitleUI.Instance?.Show(openSubtitle, 2.4f);

            // Smoothly swing freestanding nightmare door open into the dark void
            if (doorLeafPivot != null)
            {
                Quaternion startRot = doorLeafPivot.localRotation;
                Quaternion endRot = startRot * Quaternion.Euler(0f, openAngle, 0f);
                float t = 0f;
                while (t < openDuration)
                {
                    t += Time.deltaTime;
                    float u = Mathf.Clamp01(t / openDuration);
                    float eased = u * u * (3f - 2f * u);
                    doorLeafPivot.localRotation = Quaternion.Slerp(startRot, endRot, eased);
                    yield return null;
                }
                doorLeafPivot.localRotation = endRot;
            }
            else
            {
                yield return new WaitForSeconds(0.8f);
            }

            // Brief beat looking into the pitch-black doorway void
            ProceduralAudioManager.Instance?.PlayHorrorStinger(0.75f);
            yield return new WaitForSeconds(0.45f);

            // Fade smoothly to black
            var canvasGo = new GameObject("RedForestEndFadeCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var bgGo = new GameObject("FadeBlack");
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRect = bgGo.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0f, 0f, 0f, 0f);

            float ft = 0f;
            while (ft < 1.35f)
            {
                ft += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(ft / 1.35f);
                bgImg.color = new Color(0f, 0f, 0f, a * a * (3f - 2f * a));
                yield return null;
            }
            bgImg.color = Color.black;

            // Load next scene if already wired & added to Build Settings
            if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                PlayerPrefs.SetString(MainMenuController.SavedScenePrefKey, nextSceneName);
                PlayerPrefs.Save();
                SceneManager.LoadScene(nextSceneName);
                yield break;
            }

            // Otherwise show atmospheric placeholder card (ready to swap for the next location later!)
            var titleGo = new GameObject("EndPlaceholderTitle");
            titleGo.transform.SetParent(canvasGo.transform, false);
            var titleRt = titleGo.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.15f, 0.48f);
            titleRt.anchorMax = new Vector2(0.85f, 0.62f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            var titleTmp = titleGo.AddComponent<TextMeshProUGUI>();
            titleTmp.text = "ПРОДОЛЖЕНИЕ СЛЕДУЕТ...";
            titleTmp.fontSize = 48;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.color = new Color(0.86f, 0.16f, 0.14f, 0f);

            var hintGo = new GameObject("EndPlaceholderHint");
            hintGo.transform.SetParent(canvasGo.transform, false);
            var hintRt = hintGo.AddComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0.2f, 0.36f);
            hintRt.anchorMax = new Vector2(0.8f, 0.45f);
            hintRt.offsetMin = Vector2.zero;
            hintRt.offsetMax = Vector2.zero;
            var hintTmp = hintGo.AddComponent<TextMeshProUGUI>();
            hintTmp.text = "[Пробел / Esc — вернуться в главное меню]";
            hintTmp.fontSize = 24;
            hintTmp.alignment = TextAlignmentOptions.Center;
            hintTmp.color = new Color(0.75f, 0.72f, 0.70f, 0f);

            float tt = 0f;
            while (tt < 1.2f)
            {
                tt += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(tt / 1.2f);
                titleTmp.color = new Color(0.86f, 0.16f, 0.14f, a);
                hintTmp.color = new Color(0.75f, 0.72f, 0.70f, a * 0.85f);
                yield return null;
            }

            while (true)
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    PlayerController.LockCursor(false);
                    if (Application.CanStreamedLevelBeLoaded("MainMenu"))
                        SceneManager.LoadScene("MainMenu");
                    yield break;
                }
                yield return null;
            }
        }
    }
}
