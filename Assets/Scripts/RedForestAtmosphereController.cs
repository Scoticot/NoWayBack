using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Controls opening blackout wake-up fade, persistent subtle crimson vignette,
    /// and disoriented intro subtitles inside RedForestNightmare.
    /// </summary>
    public class RedForestAtmosphereController : MonoBehaviour
    {
        [Header("Persistent Crimson Vignette")]
        [SerializeField] private Color vignetteColor = new Color(0.48f, 0.015f, 0.015f, 1f);
        [SerializeField] private float vignetteIntensity = 0.36f;
        [SerializeField] private float vignettePulseAmp = 0.03f;
        [SerializeField] private float vignettePulseSpeed = 1.35f;

        private Volume _runtimeVolume;
        private VolumeProfile _runtimeProfile;
        private Vignette _vignette;

        private void Awake()
        {
            // Isolated runtime-only Volume so project VolumeProfile assets are NEVER mutated
            var volGo = new GameObject("RedForest_RuntimeVignetteVolume");
            volGo.transform.SetParent(transform, false);
            _runtimeVolume = volGo.AddComponent<Volume>();
            _runtimeVolume.isGlobal = true;
            _runtimeVolume.priority = 45f;
            _runtimeVolume.weight = 1f;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _vignette = _runtimeProfile.Add<Vignette>(true);
            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.color.value = vignetteColor;
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = vignetteIntensity;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.56f;
            _runtimeVolume.profile = _runtimeProfile;
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
                Destroy(_runtimeProfile);
        }

        private void Start()
        {
            StartCoroutine(WakeUpIntroRoutine());
        }

        private void LateUpdate()
        {
            if (_vignette == null) return;
            float pulse = Mathf.Sin(Time.time * vignettePulseSpeed) * vignettePulseAmp;
            _vignette.intensity.value = Mathf.Clamp01(vignetteIntensity + pulse);
        }

        private IEnumerator WakeUpIntroRoutine()
        {
            // Force flashlight ON so the warm pool illuminates the leaf-strewn dirt path immediately (just like reference!)
            FlashlightController.Instance?.ForceState(true);

            // Smooth fade-in from blackout
            var canvasGo = new GameObject("RedForestIntroFade");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9998;

            var imgGo = new GameObject("BlackFade");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = imgGo.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;

            float t = 0f;
            const float fadeDur = 1.65f;
            while (t < fadeDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fadeDur);
                img.color = new Color(0f, 0f, 0f, 1f - u * u * (3f - 2f * u));
                yield return null;
            }
            Destroy(canvasGo);

            yield return new WaitForSeconds(0.45f);
            SubtitleUI.Instance?.Show("Где я?.. Что случилось с небом?..", 3.2f);
            yield return new WaitForSeconds(4.2f);
            SubtitleUI.Instance?.Show("Там, в конце... дверь?", 3.0f);
        }
    }
}
