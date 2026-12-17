using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NoWayBack
{
    /// <summary>
    /// Handles the watchtower horror reveal event:
    /// - Interior lights inside the watchtower start completely OFF, and there is NO vignette.
    /// - When Daniel opens the watchtower door, the interior lights snap/flicker ON.
    /// - Only once Daniel actually sees the mauled corpse on the floor:
    ///   1) A blood-red vignette fades in via an isolated runtime-only Volume (never mutates project VolumeProfile assets)
    ///      and stays permanently active.
    ///   2) A horror stinger plays and Daniel reacts with frightened subtitles (no voice acting).
    /// </summary>
    public class WatchtowerCorpseRevealEvent : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private DoorInteractable watchtowerDoor;
        [SerializeField] private Light[] interiorLights;
        [SerializeField] private Renderer watchtowerStructureRenderer;
        [SerializeField] private Transform corpseTarget;

        [Header("Persistent Red Vignette & Madness (-20% intensity)")]
        [SerializeField] private Color redVignetteColor = new Color(0.58f, 0.015f, 0.015f, 1f);
        [SerializeField] private float redVignetteIntensity = 0.45f; // 20% lower than 0.56
        [SerializeField] private float redVignetteSmoothness = 0.55f;
        [SerializeField] private float madnessChromaticIntensity = 0.28f;
        [SerializeField] private float vignetteFadeDuration = 0.9f;
        [SerializeField] private float pulseAmplitude = 0.026f;
        [SerializeField] private float pulseSpeed = 1.65f;

        [Header("Dark Cabin Door Hint")]
        [SerializeField] private string darkCabinHint = "Внутри темно... У двери на стене должен быть выключатель.";

        [Header("Corpse Sight Detection")]
        [SerializeField] private float maxSightDistance = 8.5f;

        [Header("Frightened Dialogue (Subtitles Only)")]
        [SerializeField] private string[] frightenedLines = new[]
        {
            "Господи... ЧТО ЭТО?! Нет, нет, нет...",
            "Его буквально растерзали... прямо здесь, на вышке...",
            "Кто-то всё ещё может быть в этом лесу... Мне нужно выбираться отсюда!"
        };
        [SerializeField] private float[] lineDurations = new[] { 2.8f, 3.6f, 4.2f };

        public bool LightsTurnedOn => _lightsTriggered;
        public bool HasSeenCorpse => _corpseSeen;
        public float CurrentVignetteIntensity => (_vignetteActive && _vignette != null) ? _vignette.intensity.value : 0f;
        public Color CurrentVignetteColor => (_vignetteActive && _vignette != null) ? _vignette.color.value : Color.clear;

        private bool _lightsTriggered;
        private bool _doorHintShown;
        private bool _corpseSeen;
        private float _vignetteBlend;
        private bool _vignetteActive;

        private Volume _runtimeVolume;
        private VolumeProfile _runtimeProfile;
        private Vignette _vignette;
        private ChromaticAberration _chromatic;

        private Material _lampGlowMatInstance;
        private Color _origLampBaseColor = Color.white;
        private Color _origLampEmission = new Color(1.0f, 0.85f, 0.52f, 1f);
        private float[] _savedIntensities;

        private void Awake()
        {
            AutoResolveReferences();
            CacheAndTurnOffInteriorLights();
            CreateIsolatedRuntimeVignetteVolume();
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

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
                Destroy(_runtimeProfile);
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

            if (corpseTarget == null)
            {
                Transform found = transform.Find("Watchtower_Corpse");
                if (found == null)
                {
                    var go = GameObject.Find("Watchtower_Corpse");
                    if (go != null) found = go.transform;
                }
                corpseTarget = found;
            }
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

        private void CreateIsolatedRuntimeVignetteVolume()
        {
            // Dedicated runtime-only global Volume with a brand-new in-memory VolumeProfile.
            // Starts at weight = 0 (invisible) and NEVER touches ForestLocationVolume.asset on disk!
            var volGo = new GameObject("WatchtowerRedVignette_RuntimeVolume");
            volGo.transform.SetParent(transform, false);
            _runtimeVolume = volGo.AddComponent<Volume>();
            _runtimeVolume.isGlobal = true;
            _runtimeVolume.priority = 50f;
            _runtimeVolume.weight = 0f;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _vignette = _runtimeProfile.Add<Vignette>(true);
            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.color.value = redVignetteColor;
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = 0f;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = redVignetteSmoothness;

            _chromatic = _runtimeProfile.Add<ChromaticAberration>(true);
            _chromatic.active = true;
            _chromatic.intensity.overrideState = true;
            _chromatic.intensity.value = 0f;

            _runtimeVolume.profile = _runtimeProfile;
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
            // Cabin stays pitch DARK when opening the door — player flips the wall switch beside the door!
            if (isOpen && !_lightsTriggered && !_doorHintShown && !string.IsNullOrEmpty(darkCabinHint))
            {
                _doorHintShown = true;
                SubtitleUI.Instance?.Show(darkCabinHint, 3.4f);
            }
        }

        /// <summary>
        /// Called by WatchtowerLightSwitch beside the cabin door.
        /// First time the switch is flipped ON: lights flicker on, revealing the corpse and starting madness ("безумие").
        /// Subsequent flips toggle the cabin lamps while madness remains permanently active.
        /// </summary>
        public void HandleLightSwitchToggled(bool turnOn)
        {
            if (turnOn && !_lightsTriggered)
            {
                _lightsTriggered = true;
                StartCoroutine(SwitchOnAndMadnessRoutine());
                return;
            }

            SetInteriorLightsState(turnOn, 1.0f);
        }

        private IEnumerator SwitchOnAndMadnessRoutine()
        {
            // Sudden harsh fluorescent/incandescent flicker ON
            SetInteriorLightsState(true, 1.0f);
            yield return new WaitForSeconds(0.08f);
            SetInteriorLightsState(true, 0.22f);
            yield return new WaitForSeconds(0.07f);
            SetInteriorLightsState(true, 1.15f);
            yield return new WaitForSeconds(0.06f);
            SetInteriorLightsState(true, 1.0f);

            // Trigger madness immediately once Daniel glances at the corpse (or after 1.1s so flipping the switch always starts madness!)
            float wait = 0f;
            while (!IsPlayerSeeingCorpse() && wait < 1.15f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            TriggerCorpseShock();
        }

        private bool IsPlayerSeeingCorpse()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;

            Transform ct = corpseTarget != null ? corpseTarget : transform;
            Vector3 center = corpseTarget != null
                ? corpseTarget.position + Vector3.up * 0.20f
                : transform.TransformPoint(new Vector3(0.50f, 10.20f, 0.22f));

            float dist = Vector3.Distance(cam.transform.position, center);
            if (dist > maxSightDistance) return false;

            // Must be up on the watchtower platform level (not below the tower)
            if (Mathf.Abs(cam.transform.position.y - center.y) > 3.2f) return false;

            // Check 3 points across the body (head/shoulders, chest center, upper knees) so natural level gaze triggers immediately
            Vector3 fwd = corpseTarget != null ? corpseTarget.forward : transform.forward;
            Vector3[] samplePts = new[]
            {
                center,
                center - fwd * 0.65f + Vector3.up * 0.08f, // head / shoulders
                center + fwd * 0.55f + Vector3.up * 0.06f  // thighs / knees
            };

            for (int i = 0; i < samplePts.Length; i++)
            {
                Vector3 vp = cam.WorldToViewportPoint(samplePts[i]);
                if (vp.z > 0.25f && vp.x >= 0.04f && vp.x <= 0.96f && vp.y >= -0.06f && vp.y <= 0.96f)
                    return true;
            }
            return false;
        }

        private void TriggerCorpseShock()
        {
            if (_corpseSeen) return;
            _corpseSeen = true;
            _vignetteActive = true;

            ProceduralAudioManager.Instance?.PlayHorrorStinger(0.88f);

            NotebookUI.Instance?.AddNote(
                "ЗАПИСЬ — НАБЛЮДАТЕЛЬНАЯ ВЫШКА",
                "Свет внутри вспыхнул сам, стоило мне открыть дверь. На полу лежит истерзанное тело смотрителя. Рядом — разбитая рация, помощи ждать неоткуда.\n\n" +
                "<mark=#4CAF5055>Нужно немедленно уходить с вышки и искать выход из леса.</mark>");

            StartCoroutine(FrightenedDialogueRoutine());
        }

        private IEnumerator FrightenedDialogueRoutine()
        {
            yield return new WaitForSeconds(0.20f);
            if (frightenedLines == null) yield break;

            for (int i = 0; i < frightenedLines.Length; i++)
            {
                string line = frightenedLines[i];
                if (string.IsNullOrEmpty(line)) continue;
                float dur = (lineDurations != null && i < lineDurations.Length) ? lineDurations[i] : 3.5f;
                SubtitleUI.Instance?.Show(line, dur);
                float totalWait = line.Length * 0.02f + dur + 0.30f;
                yield return new WaitForSeconds(totalWait);
            }
        }

        private void LateUpdate()
        {
            if (!_vignetteActive || _vignette == null || _runtimeVolume == null) return;

            if (_vignetteBlend < 1f)
            {
                float step = vignetteFadeDuration > 0.01f ? Time.deltaTime / vignetteFadeDuration : 1f;
                _vignetteBlend = Mathf.MoveTowards(_vignetteBlend, 1f, step);
            }

            float eased = 1f - (1f - _vignetteBlend) * (1f - _vignetteBlend);
            float pulse = Mathf.Sin(Time.time * pulseSpeed) * pulseAmplitude * eased;

            _runtimeVolume.weight = 1f;
            _vignette.active = true;
            _vignette.color.overrideState = true;
            _vignette.intensity.overrideState = true;
            _vignette.smoothness.overrideState = true;

            _vignette.color.value = redVignetteColor;
            _vignette.intensity.value = Mathf.Clamp01(redVignetteIntensity * eased + pulse);
            _vignette.smoothness.value = redVignetteSmoothness;

            if (_chromatic != null)
            {
                float cPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (pulseSpeed * 1.4f));
                _chromatic.intensity.value = madnessChromaticIntensity * eased * (0.72f + 0.28f * cPulse);
            }
        }
    }
}
