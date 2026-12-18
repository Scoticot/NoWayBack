using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
    /// <summary>
    /// Controls Daniel's escalating madness (0..1): thickens fog, shifts sky/fog/vignette to dark blood-red,
    /// swaps living forest for dead trees tunnel in the finale, and runs the ambulance ending sequence.
    /// </summary>
    public class SanityDirector : MonoBehaviour
    {
        public static SanityDirector Instance { get; private set; }

        [Range(0f, 1f)]
        [SerializeField] private float madness01 = 0f;
        [SerializeField] private float transitionSpeed = 0.6f;

        [Header("Atmosphere Colors")]
        [SerializeField] private Color duskFogColor = new Color(0.115f, 0.122f, 0.120f);
        [SerializeField] private Color madnessFogColor = new Color(0.24f, 0.02f, 0.02f);
        [SerializeField] private float startFogDensity = 0.036f;
        [SerializeField] private float maxFogDensity = 0.088f;

        [Header("Scene References")]
        [SerializeField] private Volume globalVolume;
        [SerializeField] private Light directionalLight;
        [SerializeField] private GameObject livingForestRoot;
        [SerializeField] private GameObject deadTunnelRoot;
        [SerializeField] private GameObject treeShadowWatcher;

        [Header("Ending UI")]
        [SerializeField] private GameObject endingRoot;
        [SerializeField] private TextMeshProUGUI endingText;

        public float Madness01 => madness01;
        private float _targetMadness;
        private Vignette _vignette;
        private ChromaticAberration _chromatic;
        private FilmGrain _grain;
        private bool _endingStarted;

        private void Awake()
        {
            Instance = this;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyVolumeOverrides();
        }

        public void BindReferences(
            Volume vol,
            Light dirLight,
            GameObject livingTrees,
            GameObject deadTunnel,
            GameObject watcher,
            GameObject endRoot,
            TextMeshProUGUI endTmp)
        {
            globalVolume = vol;
            directionalLight = dirLight;
            livingForestRoot = livingTrees;
            deadTunnelRoot = deadTunnel;
            treeShadowWatcher = watcher;
            endingRoot = endRoot;
            endingText = endTmp;

            if (deadTunnelRoot != null) deadTunnelRoot.SetActive(false);
            if (treeShadowWatcher != null) treeShadowWatcher.SetActive(false);
            if (endingRoot != null) endingRoot.SetActive(false);

            ApplyVolumeOverrides();
        }

        private void ApplyVolumeOverrides()
        {
            if (globalVolume == null || globalVolume.profile == null) return;
            globalVolume.profile.TryGet(out _vignette);
            globalVolume.profile.TryGet(out _chromatic);
            globalVolume.profile.TryGet(out _grain);
        }

        public void SetTargetMadness(float value)
        {
            _targetMadness = Mathf.Clamp01(Mathf.Max(_targetMadness, value));
            if (_targetMadness >= 0.45f && treeShadowWatcher != null)
            {
                treeShadowWatcher.SetActive(true);
            }
        }

        public void TriggerMadnessEvent()
        {
            _targetMadness = 1f;
            madness01 = 0.85f;
            ProceduralAudioManager.Instance?.PlayDoorSlam();

            if (livingForestRoot != null) livingForestRoot.SetActive(false);
            if (deadTunnelRoot != null) deadTunnelRoot.SetActive(true);

            NotebookUI.Instance?.AddNote(
                "ЗАПИСЬ 04 — БЕЗУМИЕ",
                "Я поднял камеру на тело — и через объектив увидел рядом тёмный силуэт ребёнка. Глазами его не было. Я порвал снимок.\n" +
                "Лес вокруг сдох. Деревья сомкнулись в коридор.\n\n" +
                "<mark=#4CAF5055>Впереди только одна дверь. Назад пути нет.</mark>");

            SubtitleUI.Instance?.Show("Кто там сидел?! Что с лесом?! Впереди дверь...", 5.5f);
        }

        public void TriggerEnding()
        {
            if (_endingStarted) return;
            _endingStarted = true;
            StartCoroutine(EndingRoutine());
        }

        private IEnumerator EndingRoutine()
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null) player.ControlsLocked = true;

            ProceduralAudioManager.Instance?.PlayDoorSlam();
            if (endingRoot != null) endingRoot.SetActive(true);
            if (endingText != null) endingText.text = "";

            yield return new WaitForSeconds(0.8f);
            ProceduralAudioManager.Instance?.PlayHeartMonitor();
            ProceduralAudioManager.Instance?.PlayAmbulanceSiren(0.8f);

            if (endingText != null)
                endingText.text = "— Пульс падает, держим его!\n— Дэниел, вы меня слышите?..";

            yield return new WaitForSeconds(2.2f);
            ProceduralAudioManager.Instance?.PlayHeartMonitor();
            yield return new WaitForSeconds(1.2f);
            ProceduralAudioManager.Instance?.PlayHeartMonitor();

            if (endingText != null)
                endingText.text = "NO WAY BACK\n\n<size=22><color=#AAAAAA>Вертикальный срез завершён.\nНажмите [ESC], чтобы освободить курсор.</color></size>";

            PlayerController.LockCursor(false);
        }

        private void Update()
        {
            madness01 = Mathf.MoveTowards(madness01, _targetMadness, Time.deltaTime * transitionSpeed);

            Color fogCol = Color.Lerp(duskFogColor, madnessFogColor, madness01);
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = Mathf.Lerp(startFogDensity, maxFogDensity, madness01);
            RenderSettings.ambientLight = Color.Lerp(new Color(0.08f, 0.09f, 0.13f), new Color(0.26f, 0.03f, 0.03f), madness01);

            if (Camera.main != null && RenderSettings.skybox == null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = fogCol;
            }

            if (directionalLight != null)
            {
                directionalLight.color = Color.Lerp(new Color(0.45f, 0.52f, 0.72f), new Color(0.85f, 0.12f, 0.12f), madness01);
                directionalLight.intensity = Mathf.Lerp(0.28f, 0.18f, madness01);
            }

            if (_vignette != null)
            {
                _vignette.color.value = Color.Lerp(Color.black, new Color(0.45f, 0f, 0f), madness01);
                _vignette.intensity.value = Mathf.Lerp(0.32f, 0.62f, madness01);
            }

            if (_chromatic != null)
                _chromatic.intensity.value = Mathf.Lerp(0.08f, 0.65f, madness01);

            if (_grain != null)
                _grain.intensity.value = Mathf.Lerp(0.28f, 0.75f, madness01);
        }
    }
}
