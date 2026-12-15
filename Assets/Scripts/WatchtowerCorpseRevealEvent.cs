using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NoWayBack
{
    /// <summary>
    /// Handles the watchtower horror reveal event:
    /// - Interior lights inside the watchtower start completely OFF.
    /// - When Daniel opens the watchtower door, the interior lights snap/flicker ON,
    ///   illuminating the mauled body on the floor.
    /// - A blood-red vignette fades in and NEVER disappears.
    /// - Daniel reacts with frightened subtitles (no voice acting).
    /// </summary>
    public class WatchtowerCorpseRevealEvent : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private DoorInteractable watchtowerDoor;
        [SerializeField] private Light[] interiorLights;
        [SerializeField] private Renderer watchtowerStructureRenderer;
        [SerializeField] private Volume globalVolume;

        [Header("Persistent Red Vignette")]
        [SerializeField] private Color redVignetteColor = new Color(0.58f, 0.015f, 0.015f, 1f);
        [SerializeField] private float redVignetteIntensity = 0.56f;
        [SerializeField] private float redVignetteSmoothness = 0.58f;
        [SerializeField] private float vignetteFadeDuration = 0.9f;
        [SerializeField] private float pulseAmplitude = 0.03f;
        [SerializeField] private float pulseSpeed = 1.65f;

        [Header("Frightened Dialogue (Subtitles Only)")]
        [SerializeField] private string[] frightenedLines = new[]
        {
            "Господи... ЧТО ЭТО?! Нет, нет, нет...",
            "Его буквально растерзали... прямо здесь, на вышке...",
            "Кто-то всё ещё может быть в этом лесу... Мне нужно выбираться отсюда!"
        };
        [SerializeField] private float[] lineDurations = new[] { 2.8f, 3.6f, 4.2f };

        public bool HasTriggered => _triggered;

        private bool _triggered;
        private float _vignetteBlend;
        private bool _vignetteActive;
        private Vignette _vignette;
        private Color _initialVignetteColor = new Color(0.02f, 0.03f, 0.06f, 1f);
        private float _initialVignetteIntensity = 0.36f;
        private float _initialVignetteSmoothness = 0.45f;

        private Material _lampGlowMatInstance;
        private Color _origLampBaseColor = Color.white;
        private Color _origLampEmission = new Color(1.0f, 0.85f, 0.52f, 1f);
        private float[] _savedIntensities;

        private void Awake()
        {
            AutoResolveReferences();
            CacheAndTurnOffInteriorLights();
            SetupRuntimeVolumeProfile();
        }

        private void OnEnable()
        {
            if (watchtowerDoor != null)
                watchtowerDoor.OnDoorToggled += HandleDoorToggled;
        }

        private void OnDisable()
        {
            if (watchtowerDoor != null)
                watchtowerDoor.OnDoorToggled -= HandleDoorToggled;
        }

        private void AutoResolveReferences()
        {
            if (watchtowerDoor == null)
                watchtowerDoor = GetComponentInChildren<DoorInteractable>(true);

            if (interiorLights == null || interiorLights.Length == 0)
            {
                var found = new System.Collections.Generic.List<Light>();
                foreach (var l in GetComponentsInChildren<Light>(true))
                {
                    if (l.name.Contains("CabinCeiling") || l.name.Contains("DeskLamp"))
                        found.Add(l);
                }
                interiorLights = found.ToArray();
            }

            if (watchtowerStructureRenderer == null)
            {
                foreach (var mr in GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.name.Contains("Watchtower_Structure"))
                    {
                        watchtowerStructureRenderer = mr;
                        break;
                    }
                }
            }

            if (globalVolume == null)
                globalVolume = FindAnyObjectByType<Volume>();
        }

        private void CacheAndTurnOffInteriorLights()
        {
            if (interiorLights != null)
            {
                _savedIntensities = new float[interiorLights.Length];
                for (int i = 0; i < interiorLights.Length; i++)
                {
                    if (interiorLights[i] == null) continue;
                    _savedIntensities[i] = interiorLights[i].intensity > 0.01f ? interiorLights[i].intensity : 10f;
                    interiorLights[i].enabled = false;
                }
            }

            // Instantiate renderer materials at runtime so we can darken the unlit lamp shade without touching the asset
            if (watchtowerStructureRenderer != null)
            {
                var mats = watchtowerStructureRenderer.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.Contains("LampGlow"))
                    {
                        _lampGlowMatInstance = mats[i];
                        if (_lampGlowMatInstance.HasProperty("_BaseColor"))
                            _origLampBaseColor = _lampGlowMatInstance.GetColor("_BaseColor");
                        if (_lampGlowMatInstance.HasProperty("_EmissionColor"))
                            _origLampEmission = _lampGlowMatInstance.GetColor("_EmissionColor");
                        SetLampShadeLit(false, 0f);
                        break;
                    }
                }
            }
        }

        private void SetupRuntimeVolumeProfile()
        {
            if (globalVolume == null) return;
            // Clone sharedProfile at runtime so Play Mode edits never mutate the project VolumeProfile asset
            if (globalVolume.sharedProfile != null)
                globalVolume.profile = Instantiate(globalVolume.sharedProfile);

            if (globalVolume.profile != null)
            {
                if (!globalVolume.profile.TryGet(out _vignette))
                    _vignette = globalVolume.profile.Add<Vignette>(true);

                _vignette.active = true;
                _initialVignetteColor = _vignette.color.value;
                _initialVignetteIntensity = _vignette.intensity.value;
                _initialVignetteSmoothness = _vignette.smoothness.value;
            }
        }

        private void SetInteriorLightsState(bool on, float intensityScale = 1f)
        {
            if (interiorLights != null)
            {
                for (int i = 0; i < interiorLights.Length; i++)
                {
                    if (interiorLights[i] == null) continue;
                    interiorLights[i].enabled = on;
                    if (on && _savedIntensities != null && i < _savedIntensities.Length)
                        interiorLights[i].intensity = _savedIntensities[i] * intensityScale;
                }
            }
            SetLampShadeLit(on, intensityScale);
        }

        private void SetLampShadeLit(bool lit, float scale)
        {
            if (_lampGlowMatInstance == null) return;
            if (_lampGlowMatInstance.HasProperty("_BaseColor"))
            {
                Color darkShade = new Color(0.16f, 0.15f, 0.14f, 1f);
                _lampGlowMatInstance.SetColor("_BaseColor", lit ? Color.Lerp(darkShade, _origLampBaseColor, scale) : darkShade);
            }
            if (_lampGlowMatInstance.HasProperty("_EmissionColor"))
            {
                _lampGlowMatInstance.SetColor("_EmissionColor", lit ? _origLampEmission * scale : Color.black);
                if (lit) _lampGlowMatInstance.EnableKeyword("_EMISSION");
                else _lampGlowMatInstance.DisableKeyword("_EMISSION");
            }
        }

        private void HandleDoorToggled(bool isOpen)
        {
            if (!isOpen || _triggered) return;
            TriggerReveal();
        }

        public void TriggerReveal()
        {
            if (_triggered) return;
            _triggered = true;
            StartCoroutine(RevealSequence());
        }

        private IEnumerator RevealSequence()
        {
            // Brief dramatic beat as the door begins swinging open into the dark cabin
            yield return new WaitForSeconds(0.16f);

            // Electrical switch click + sudden light flicker ON
            ProceduralAudioManager.Instance?.PlayFlashlightClick(true);
            SetInteriorLightsState(true, 1.0f);
            yield return new WaitForSeconds(0.08f);
            SetInteriorLightsState(true, 0.25f);
            yield return new WaitForSeconds(0.07f);
            SetInteriorLightsState(true, 1.12f);
            yield return new WaitForSeconds(0.06f);
            SetInteriorLightsState(true, 1.0f);

            // Horror shock stinger + lock permanent blood-red vignette ON
            ProceduralAudioManager.Instance?.PlayHorrorStinger(0.88f);
            _vignetteActive = true;

            // Update notebook with the grim discovery
            NotebookUI.Instance?.AddNote(
                "ЗАПИСЬ — НАБЛЮДАТЕЛЬНАЯ ВЫШКА",
                "Свет внутри вспыхнул сам, стоило мне открыть дверь. На полу лежит истерзанное тело смотрителя. Рядом — разбитая рация, помощи ждать неоткуда.\n\n" +
                "<mark=#4CAF5055>Нужно немедленно уходить с вышки и искать выход из леса.</mark>");

            // Frightened dialogue sequence (subtitles only, no voice acting)
            yield return new WaitForSeconds(0.25f);
            if (frightenedLines != null)
            {
                for (int i = 0; i < frightenedLines.Length; i++)
                {
                    string line = frightenedLines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    float dur = (lineDurations != null && i < lineDurations.Length) ? lineDurations[i] : 3.5f;
                    SubtitleUI.Instance?.Show(line, dur);
                    // Wait for typewriter typing + display duration before starting next line
                    float totalWait = line.Length * 0.02f + dur + 0.30f;
                    yield return new WaitForSeconds(totalWait);
                }
            }
        }

        private void LateUpdate()
        {
            if (!_vignetteActive || _vignette == null) return;

            if (_vignetteBlend < 1f)
            {
                float step = vignetteFadeDuration > 0.01f ? Time.deltaTime / vignetteFadeDuration : 1f;
                _vignetteBlend = Mathf.MoveTowards(_vignetteBlend, 1f, step);
            }

            // Smooth ease-out into permanent blood-red vignette with subtle anxious heartbeat pulse
            float eased = 1f - (1f - _vignetteBlend) * (1f - _vignetteBlend);
            float pulse = Mathf.Sin(Time.time * pulseSpeed) * pulseAmplitude * eased;

            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.intensity.overrideState = true;
            _vignette.smoothness.overrideState = true;

            _vignette.color.value = Color.Lerp(_initialVignetteColor, redVignetteColor, eased);
            _vignette.intensity.value = Mathf.Clamp01(Mathf.Lerp(_initialVignetteIntensity, redVignetteIntensity, eased) + pulse);
            _vignette.smoothness.value = Mathf.Lerp(_initialVignetteSmoothness, redVignetteSmoothness, eased);
        }
    }
}
