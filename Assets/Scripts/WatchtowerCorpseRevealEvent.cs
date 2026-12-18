using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Handles the watchtower horror reveal event:
    /// - Interior lights inside the watchtower start completely OFF, and there is NO vignette.
    /// - When Daniel flips the wall light switch beside the door, interior lights flicker ON.
    /// - Once Daniel sees the mauled corpse on the floor:
    ///   1) A blood-red vignette fades in via an isolated runtime-only Volume and stays permanently active.
    ///   2) A horror stinger plays and Daniel reacts with frightened subtitles (no voice acting),
    ///      ending with his decision to photograph the body as proof [Q / ПКМ].
    ///   3) Once ready to photograph, aiming the camera at the corpse causes a ghostly apparition
    ///      (Layer 31 — visible through the camera LCD) to materialize behind the corpse.
    ///   4) Snapping the photo unleashes a full first-person 3D jumpscare / screamer straight out of the flash!
    /// </summary>
    public class WatchtowerCorpseRevealEvent : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private DoorInteractable watchtowerDoor;
        [SerializeField] private Light[] interiorLights;
        [SerializeField] private Renderer watchtowerStructureRenderer;
        [SerializeField] private Transform corpseTarget;

        [Header("Corpse Photo & Ghost Screamer")]
        [SerializeField] private PhotoClueTarget corpsePhotoClue;
        [SerializeField] private GameObject watchtowerSpirit;
        [SerializeField] private GameObject jumpscareSpiritPrefab;
        [SerializeField] private float spiritAimRange = 8.0f;
        [SerializeField] private float screamerDuration = 1.25f;
        [SerializeField] private string postScreamerLine = "ЧЁРТ!! ОНО ПРЯМО ЗДЕСЬ! Бегом вниз с вышки!!";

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
            "Чёрт, руки трясутся... Но мне нужны доказательства, иначе никто в это не поверит.",
            "Надо зафиксировать тело на камеру [Q / ПКМ] — один снимок, и сразу убираюсь отсюда!"
        };
        [SerializeField] private float[] lineDurations = new[] { 2.4f, 3.0f, 3.4f, 3.8f };

        public bool LightsTurnedOn => _lightsTriggered;
        public bool HasSeenCorpse => _corpseSeen;
        public bool ReadyForCorpsePhoto => _readyForCorpsePhoto;
        public bool IsSpiritVisibleOnAim => watchtowerSpirit != null && watchtowerSpirit.activeSelf;
        public bool HasTriggeredScreamer => _screamerTriggered;
        public bool IsScreamerPlaying => _isScreamerActive;
        public float CurrentVignetteIntensity => (_vignetteActive && _vignette != null) ? _vignette.intensity.value : 0f;
        public Color CurrentVignetteColor => (_vignetteActive && _vignette != null) ? _vignette.color.value : Color.clear;

        private bool _lightsTriggered;
        private bool _doorHintShown;
        private bool _corpseSeen;
        private bool _readyForCorpsePhoto;
        private bool _spiritFirstSpotted;
        private bool _screamerTriggered;
        private bool _isScreamerActive;
        private float _vignetteBlend;
        private bool _vignetteActive;

        private Vector3 _spiritBaseLocalPos;
        private bool _spiritBaseCached;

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

            if (watchtowerSpirit != null)
            {
                _spiritBaseLocalPos = watchtowerSpirit.transform.localPosition;
                _spiritBaseCached = true;
                watchtowerSpirit.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (watchtowerDoor != null)
                watchtowerDoor.OnDoorToggled += HandleDoorToggled;
            if (corpsePhotoClue != null)
                corpsePhotoClue.OnPhotographedEvent += HandleCorpsePhotographed;
        }

        private void OnDisable()
        {
            if (watchtowerDoor != null)
                watchtowerDoor.OnDoorToggled -= HandleDoorToggled;
            if (corpsePhotoClue != null)
                corpsePhotoClue.OnPhotographedEvent -= HandleCorpsePhotographed;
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
                var found = new List<Light>();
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

            if (corpsePhotoClue == null && corpseTarget != null)
                corpsePhotoClue = corpseTarget.GetComponentInChildren<PhotoClueTarget>(true);

            if (watchtowerSpirit == null)
            {
                Transform foundSpirit = transform.Find("Watchtower_CorpseSpirit");
                if (foundSpirit == null && corpseTarget != null)
                    foundSpirit = corpseTarget.Find("Watchtower_CorpseSpirit");
                if (foundSpirit != null)
                    watchtowerSpirit = foundSpirit.gameObject;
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

            // Trigger madness immediately once Daniel glances at the corpse (or after 1.15s so flipping the switch always starts madness!)
            float wait = 0f;
            while (!IsPlayerSeeingCorpse() && wait < 1.15f)
            {
                wait += Time.deltaTime;
                yield return null;
            }

            TriggerCorpseShock();
        }

        private Vector3 GetCorpseCenterWorld()
        {
            return corpseTarget != null
                ? corpseTarget.position + Vector3.up * 0.22f
                : transform.TransformPoint(new Vector3(0.50f, 10.22f, 0.22f));
        }

        private bool IsPlayerSeeingCorpse()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;

            Vector3 center = GetCorpseCenterWorld();
            float dist = Vector3.Distance(cam.transform.position, center);
            if (dist > maxSightDistance) return false;

            // Must be up on the watchtower platform level (not below the tower)
            if (Mathf.Abs(cam.transform.position.y - center.y) > 3.2f) return false;

            Vector3 fwd = corpseTarget != null ? corpseTarget.forward : transform.forward;
            Vector3[] samplePts = new[]
            {
                center,
                center - fwd * 0.65f + Vector3.up * 0.08f,
                center + fwd * 0.55f + Vector3.up * 0.06f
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
                "Стоило включить свет внутри вышки, как я увидел на полу истерзанное тело смотрителя. Рядом — разбитая рация, помощи ждать неоткуда.\n\n" +
                "<mark=#4CAF5055>Нужно сфотографировать тело как доказательство [Q / ПКМ] и немедленно убираться с вышки.</mark>");

            StartCoroutine(FrightenedDialogueRoutine());
        }

        private IEnumerator FrightenedDialogueRoutine()
        {
            yield return new WaitForSeconds(0.20f);
            if (frightenedLines != null)
            {
                for (int i = 0; i < frightenedLines.Length; i++)
                {
                    string line = frightenedLines[i];
                    if (string.IsNullOrEmpty(line)) continue;

                    // Activate corpse photography right as Daniel voices his decision to take the photo
                    if (i == frightenedLines.Length - 1)
                        EnableCorpsePhotoPhase();

                    float dur = (lineDurations != null && i < lineDurations.Length) ? lineDurations[i] : 3.4f;
                    SubtitleUI.Instance?.Show(line, dur);
                    float totalWait = line.Length * 0.02f + dur + 0.28f;
                    yield return new WaitForSeconds(totalWait);
                }
            }

            EnableCorpsePhotoPhase();
        }

        /// <summary>
        /// Unlocks the corpse photo clue so aiming the photo camera at the corpse reveals the ghost
        /// and snapping the photo unleashes the jumpscare.
        /// </summary>
        public void EnableCorpsePhotoPhase()
        {
            if (_readyForCorpsePhoto) return;
            _readyForCorpsePhoto = true;
            if (corpsePhotoClue != null)
                corpsePhotoClue.ActivateClue();
        }

        private void Update()
        {
            if (!_readyForCorpsePhoto || _screamerTriggered || watchtowerSpirit == null)
                return;

            var camCtrl = PhotoCameraController.Instance;
            bool aimingCamera = camCtrl != null && camCtrl.IsCameraEquipped && camCtrl.IsCameraRaised;
            bool shouldShow = aimingCamera && IsCameraAimingAtCorpse(camCtrl.LensRenderCamera);

            if (watchtowerSpirit.activeSelf != shouldShow)
            {
                watchtowerSpirit.SetActive(shouldShow);
                if (shouldShow && !_spiritFirstSpotted)
                {
                    _spiritFirstSpotted = true;
                    ProceduralAudioManager.Instance?.PlayGhostSightingCue(0.78f);
                    StartCoroutine(BriefSightingFlickerRoutine());
                }
            }

            if (shouldShow)
            {
                // Keep the ghostly figure hovering subtly and staring straight into the player's camera lens
                if (_spiritBaseCached)
                {
                    float hover = Mathf.Sin(Time.time * 2.5f) * 0.032f;
                    watchtowerSpirit.transform.localPosition = _spiritBaseLocalPos + new Vector3(0f, hover, 0f);
                }

                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 toPlayer = cam.transform.position - watchtowerSpirit.transform.position;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.01f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                        watchtowerSpirit.transform.rotation = Quaternion.Slerp(
                            watchtowerSpirit.transform.rotation, targetRot, Time.deltaTime * 8f);
                    }
                }
            }
        }

        private bool IsCameraAimingAtCorpse(Camera aimCam)
        {
            if (aimCam == null) aimCam = Camera.main;
            if (aimCam == null) return false;

            Vector3 corpseCenter = GetCorpseCenterWorld();
            float dist = Vector3.Distance(aimCam.transform.position, corpseCenter);
            if (dist > spiritAimRange) return false;
            if (Mathf.Abs(aimCam.transform.position.y - corpseCenter.y) > 3.0f) return false;

            Vector3 spiritPos = watchtowerSpirit != null
                ? watchtowerSpirit.transform.position + Vector3.up * 0.72f
                : corpseCenter + Vector3.up * 0.65f;

            Vector3 fwd = corpseTarget != null ? corpseTarget.forward : transform.forward;
            Vector3[] aimPoints = new[]
            {
                corpseCenter,
                corpseCenter + Vector3.up * 0.45f,
                corpseCenter - fwd * 0.55f + Vector3.up * 0.15f,
                corpseCenter + fwd * 0.50f + Vector3.up * 0.15f,
                spiritPos
            };

            for (int i = 0; i < aimPoints.Length; i++)
            {
                Vector3 vp = aimCam.WorldToViewportPoint(aimPoints[i]);
                if (vp.z > 0.25f && vp.x >= 0.08f && vp.x <= 0.92f && vp.y >= 0.02f && vp.y <= 0.98f)
                    return true;
            }
            return false;
        }

        private IEnumerator BriefSightingFlickerRoutine()
        {
            if (_isScreamerActive) yield break;
            SetInteriorLightsState(true, 0.28f);
            yield return new WaitForSeconds(0.07f);
            if (_isScreamerActive) yield break;
            SetInteriorLightsState(true, 1.05f);
            yield return new WaitForSeconds(0.06f);
            if (_isScreamerActive) yield break;
            SetInteriorLightsState(true, 0.42f);
            yield return new WaitForSeconds(0.08f);
            if (_isScreamerActive) yield break;
            SetInteriorLightsState(true, 1.0f);
        }

        private void HandleCorpsePhotographed(Texture2D capturedPhoto)
        {
            if (_screamerTriggered) return;
            _screamerTriggered = true;
            StartCoroutine(PhotoScreamerRoutine());
        }

        private IEnumerator PhotoScreamerRoutine()
        {
            _isScreamerActive = true;

            if (watchtowerSpirit != null)
                watchtowerSpirit.SetActive(false);

            var camCtrl = PhotoCameraController.Instance;
            if (camCtrl != null)
            {
                camCtrl.ForceStowImmediately();
                camCtrl.ExternalFovOverride = true;
            }

            NotebookUI.Instance?.ToggleNotebook(false, 0);
            SubtitleUI.Instance?.Clear();

            var player = FindAnyObjectByType<PlayerController>();
            if (player != null)
                player.ControlsLocked = true;
            PlayerController.LockCursor(true);

            Camera mainCam = Camera.main;
            Transform camPivot = (player != null && player.CameraPivot != null)
                ? player.CameraPivot
                : (mainCam != null ? mainCam.transform : null);

            Vector3 savedCamLocalPos = camPivot != null ? camPivot.localPosition : Vector3.zero;
            Quaternion savedCamLocalRot = camPivot != null ? camPivot.localRotation : Quaternion.identity;
            float savedFov = mainCam != null ? mainCam.fieldOfView : 62f;

            // Spawn the terrifying 3D lunging ghost centered on its HEAD pivot right in front of Main Camera (Layer 0)!
            GameObject scarePivot = null;
            GameObject scareGhost = null;
            Light strobeLight = null;
            GameObject canvasGo = null;
            Image flashOverlay = null;
            Image[] glitchBars = null;
            var runtimeMaterials = new List<Material>();
            var outlineMats = new List<Material>();
            var echoMats = new List<Material>();

            GameObject spiritSource = jumpscareSpiritPrefab != null ? jumpscareSpiritPrefab : watchtowerSpirit;
            if (spiritSource != null && mainCam != null)
            {
                scarePivot = new GameObject("Watchtower_ScreamerPivot_Runtime");
                scarePivot.transform.SetParent(mainCam.transform, false);
                scarePivot.transform.localPosition = new Vector3(0f, -0.02f, 1.72f);
                scarePivot.transform.localRotation = Quaternion.identity;

                scareGhost = Instantiate(spiritSource, scarePivot.transform);
                scareGhost.name = "Watchtower_ScreamerGhost_Runtime";
                scareGhost.SetActive(true);
                SetLayerRecursively(scareGhost, 0); // Default layer so Main Camera renders it directly!

                foreach (var col in scareGhost.GetComponentsInChildren<Collider>(true))
                    Destroy(col);

                // Place head center (y ~ 1.05 * 1.20 = 1.26) right at scarePivot origin so head-roll/twitch stays DEAD-CENTER!
                scareGhost.transform.localScale = Vector3.one * 1.20f;
                scareGhost.transform.localPosition = new Vector3(0f, -1.25f, 0f);
                scareGhost.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                // Boost shader contrast & VHS tearing on runtime material copies for intense jumpscare impact
                foreach (var r in scareGhost.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.materials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null) continue;
                        runtimeMaterials.Add(m);
                        if (m.shader != null && m.shader.name.Contains("SpiritOutline"))
                        {
                            m.SetFloat("_CoreAlpha", 0.78f);
                            m.SetFloat("_RimAlpha", 1.0f);
                            m.SetFloat("_RimIntensity", 2.8f);
                            m.SetFloat("_GlitchStrength", 0.052f);
                            outlineMats.Add(m);
                        }
                        else if (m.shader != null && m.shader.name.Contains("SpiritGlitchEcho"))
                        {
                            m.SetFloat("_EchoAlpha", 0.58f);
                            m.SetFloat("_SliceShift", 0.11f);
                            echoMats.Add(m);
                        }
                    }
                }

                // Add sunken hollow eye sockets, eerie pinpoint pupils, and gaping screaming mouth flush on the face surface
                AddScreamerFacialFeatures(scareGhost.transform, runtimeMaterials);

                // Harsh flickering strobe light right in front of the player to blast the dark cabin walls behind the ghost
                var lightGo = new GameObject("ScreamerStrobeLight");
                lightGo.transform.SetParent(mainCam.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.05f, 0.25f);
                strobeLight = lightGo.AddComponent<Light>();
                strobeLight.type = LightType.Point;
                strobeLight.range = 4.0f;
                strobeLight.intensity = 3.2f;
                strobeLight.color = new Color(1.0f, 0.12f, 0.08f);
                strobeLight.shadows = LightShadows.None;
            }

            // Fullscreen dark-crimson strobe + razor-thin VHS tear lines overlay
            CreateScreamerOverlay(out canvasGo, out flashOverlay, out glitchBars);

            // Unleash the procedural horror shriek!
            ProceduralAudioManager.Instance?.PlayJumpscareScream(1.0f);

            float elapsed = 0f;
            float lungeDur = 0.11f;
            float totalActive = Mathf.Max(0.8f, screamerDuration);

            while (elapsed < totalActive)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float norm = Mathf.Clamp01(elapsed / totalActive);

                // Explosive lunge from z=1.72 -> z=0.54, then violent head-centered possession twitching DEAD-CENTER!
                if (scarePivot != null)
                {
                    float lungeT = Mathf.Clamp01(elapsed / lungeDur);
                    float lungeEase = 1f - Mathf.Pow(1f - lungeT, 3f);

                    float baseZ = Mathf.Lerp(1.72f, 0.54f, lungeEase);
                    float baseY = Mathf.Lerp(-0.04f, -0.02f, lungeEase);

                    float twitchAmp = lungeT >= 0.85f ? 1f : 0.20f;
                    float jx = (Mathf.PerlinNoise(elapsed * 44f, 1.3f) - 0.5f) * 0.045f * twitchAmp;
                    float jy = (Mathf.PerlinNoise(2.7f, elapsed * 48f) - 0.5f) * 0.042f * twitchAmp;
                    float jz = Mathf.Sin(elapsed * 58f) * 0.036f * twitchAmp;

                    scarePivot.transform.localPosition = new Vector3(jx, baseY + jy, Mathf.Max(0.46f, baseZ + jz));

                    // Frantic horror head-snap & Dutch roll around the HEAD pivot (stays locked dead-center!)
                    float rollSnap = ((Mathf.FloorToInt(elapsed * 22f) % 2) == 0 ? 1f : -1f) * (8f + 11f * Mathf.Sin(elapsed * 46f)) * twitchAmp;
                    float yawSnap = (Mathf.PerlinNoise(elapsed * 36f, 9.1f) - 0.5f) * 22f * twitchAmp;
                    float pitchSnap = (Mathf.PerlinNoise(4.2f, elapsed * 38f) - 0.5f) * 14f * twitchAmp;
                    scarePivot.transform.localRotation = Quaternion.Euler(pitchSnap, yawSnap, rollSnap);

                    // Stark uncanny corpse-pale spectral face flickering with violent crimson VHS echoes
                    bool crimsonBeat = (Mathf.FloorToInt(elapsed * 20f) % 4) == 0;
                    Color rimCol = crimsonBeat
                        ? new Color(1.65f, 0.12f, 0.10f, 1f)
                        : new Color(1.25f, 1.40f, 1.55f, 1f);
                    Color coreCol = crimsonBeat
                        ? new Color(0.18f, 0.03f, 0.04f, 1f)
                        : new Color(0.26f, 0.31f, 0.36f, 1f);
                    for (int i = 0; i < outlineMats.Count; i++)
                    {
                        outlineMats[i].SetColor("_RimColor", rimCol);
                        outlineMats[i].SetColor("_CoreColor", coreCol);
                    }
                    Color echoCol = crimsonBeat
                        ? new Color(1.85f, 0.08f, 0.06f, 1f)
                        : new Color(0.95f, 1.18f, 1.38f, 1f);
                    for (int i = 0; i < echoMats.Count; i++)
                        echoMats[i].SetColor("_EchoColor", echoCol);
                }

                // Violent camera shake + FOV punch
                if (camPivot != null)
                {
                    float shakeStrength = Mathf.Lerp(1.0f, 0.55f, norm);
                    float sp = (Mathf.PerlinNoise(elapsed * 52f, 0.5f) - 0.5f) * 9.5f * shakeStrength;
                    float sy = (Mathf.PerlinNoise(0.8f, elapsed * 49f) - 0.5f) * 8.5f * shakeStrength;
                    float sr = (Mathf.PerlinNoise(elapsed * 44f, 5.2f) - 0.5f) * 15f * shakeStrength;
                    camPivot.localRotation = savedCamLocalRot * Quaternion.Euler(sp, sy, sr);

                    float px = (Mathf.PerlinNoise(elapsed * 60f, 3.1f) - 0.5f) * 0.026f * shakeStrength;
                    float py = (Mathf.PerlinNoise(7.4f, elapsed * 60f) - 0.5f) * 0.024f * shakeStrength;
                    camPivot.localPosition = savedCamLocalPos + new Vector3(px, py, 0f);
                }

                if (mainCam != null)
                {
                    float targetFov = elapsed < 0.12f
                        ? Mathf.Lerp(savedFov, 44f, elapsed / 0.12f)
                        : 45f + Mathf.Sin(elapsed * 52f) * 3.2f;
                    mainCam.fieldOfView = targetFov;
                }

                // Plunge cabin lights near-dark so the corpse-pale ghost face pops starkly out of black shadow!
                int tick = Mathf.FloorToInt(elapsed * 22f);
                bool pulseDim = (tick % 4) == 0;
                SetInteriorLightsState(pulseDim, pulseDim ? 0.12f : 0f);
                if (strobeLight != null)
                {
                    strobeLight.enabled = true;
                    strobeLight.intensity = pulseDim ? 1.8f : 0.45f;
                    strobeLight.color = (tick % 3 == 0)
                        ? new Color(0.76f, 0.86f, 1.0f)
                        : new Color(0.85f, 0.06f, 0.04f);
                }

                // Subtle cold-dark / crimson strobe + razor-sharp brief pitch-black horror blink frames
                if (flashOverlay != null)
                {
                    if (elapsed < 0.05f)
                        flashOverlay.color = new Color(1f, 0.98f, 0.98f, Mathf.Lerp(0.70f, 0.05f, elapsed / 0.05f));
                    else if (tick == 7 || tick == 16)
                        flashOverlay.color = new Color(0f, 0f, 0f, 0.90f);
                    else if ((tick % 4) == 0)
                        flashOverlay.color = new Color(0.24f, 0.005f, 0.005f, 0.18f);
                    else
                        flashOverlay.color = new Color(0.0f, 0.0f, 0.0f, 0.08f);
                }

                // Disable artificial solid UI bars — let the authentic VHS post-process & ghost shader tearing shine!
                if (glitchBars != null)
                {
                    for (int i = 0; i < glitchBars.Length; i++)
                        if (glitchBars[i] != null && glitchBars[i].enabled) glitchBars[i].enabled = false;
                }

                yield return null;
            }

            // Hard blackout snap as ghost vanishes!
            if (flashOverlay != null)
                flashOverlay.color = new Color(0f, 0f, 0f, 0.98f);
            if (glitchBars != null)
            {
                for (int i = 0; i < glitchBars.Length; i++)
                    if (glitchBars[i] != null) glitchBars[i].enabled = false;
            }

            if (scarePivot != null) Destroy(scarePivot);
            else if (scareGhost != null) Destroy(scareGhost);
            if (strobeLight != null) Destroy(strobeLight.gameObject);
            for (int i = 0; i < runtimeMaterials.Count; i++)
                if (runtimeMaterials[i] != null) Destroy(runtimeMaterials[i]);

            yield return new WaitForSeconds(0.18f);

            // Restore camera cleanly & fade out blackout
            if (camPivot != null)
            {
                camPivot.localPosition = savedCamLocalPos;
                camPivot.localRotation = savedCamLocalRot;
            }
            if (mainCam != null)
                mainCam.fieldOfView = savedFov;
            if (camCtrl != null)
                camCtrl.ExternalFovOverride = false;

            SetInteriorLightsState(true, 0.45f);

            if (flashOverlay != null)
            {
                float fade = 0f;
                while (fade < 0.22f)
                {
                    fade += Time.deltaTime;
                    flashOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.98f, 0f, fade / 0.22f));
                    yield return null;
                }
            }

            if (canvasGo != null) Destroy(canvasGo);

            SetInteriorLightsState(true, 0.95f);
            _isScreamerActive = false;

            if (player != null)
                player.ControlsLocked = false;
            PlayerController.LockCursor(true);

            if (!string.IsNullOrEmpty(postScreamerLine))
                SubtitleUI.Instance?.Show(postScreamerLine, 4.2f);
        }

        private static void AddScreamerFacialFeatures(Transform ghostRoot, List<Material> cleanupList)
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
            if (unlitShader == null) return;

            var darkVoidMat = new Material(unlitShader);
            darkVoidMat.color = new Color(0.01f, 0.0f, 0.005f, 1f);
            if (darkVoidMat.HasProperty("_BaseColor"))
                darkVoidMat.SetColor("_BaseColor", new Color(0.01f, 0.0f, 0.005f, 1f));
            darkVoidMat.renderQueue = 3020; // Render cleanly OVER SpiritOutline (Transparent+10 = 3010)
            cleanupList.Add(darkVoidMat);

            var eyeGlowMat = new Material(unlitShader);
            Color glowCol = new Color(1.0f, 0.94f, 0.92f, 1f);
            eyeGlowMat.color = glowCol;
            if (eyeGlowMat.HasProperty("_BaseColor"))
                eyeGlowMat.SetColor("_BaseColor", glowCol);
            eyeGlowMat.renderQueue = 3022;
            cleanupList.Add(eyeGlowMat);

            // Deep-set, narrow, menacingly slanted hollow eye sockets + tiny cold pinpoint glints
            float[] eyeX = new[] { -0.035f, 0.035f };
            float[] eyeTilt = new[] { -14f, 14f };
            for (int i = 0; i < eyeX.Length; i++)
            {
                var socket = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                socket.name = i == 0 ? "ScreamerEyeSocket_L" : "ScreamerEyeSocket_R";
                Destroy(socket.GetComponent<Collider>());
                socket.transform.SetParent(ghostRoot, false);
                socket.transform.localPosition = new Vector3(eyeX[i], 1.074f, 0.136f);
                socket.transform.localRotation = Quaternion.Euler(0f, 0f, eyeTilt[i]);
                socket.transform.localScale = new Vector3(0.028f, 0.017f, 0.012f);
                socket.layer = 0;
                socket.GetComponent<Renderer>().sharedMaterial = darkVoidMat;

                var pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pupil.name = i == 0 ? "ScreamerEyePupil_L" : "ScreamerEyePupil_R";
                Destroy(pupil.GetComponent<Collider>());
                pupil.transform.SetParent(ghostRoot, false);
                pupil.transform.localPosition = new Vector3(eyeX[i] * 0.94f, 1.073f, 0.144f);
                pupil.transform.localScale = new Vector3(0.0042f, 0.0042f, 0.004f);
                pupil.layer = 0;
                pupil.GetComponent<Renderer>().sharedMaterial = eyeGlowMat;
            }

            // Narrow, unnaturally distended dark screaming jaw hollow
            var mouth = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mouth.name = "ScreamerMouthHollow";
            Destroy(mouth.GetComponent<Collider>());
            mouth.transform.SetParent(ghostRoot, false);
            mouth.transform.localPosition = new Vector3(0f, 1.008f, 0.123f);
            mouth.transform.localScale = new Vector3(0.022f, 0.052f, 0.014f);
            mouth.layer = 0;
            mouth.GetComponent<Renderer>().sharedMaterial = darkVoidMat;
        }

        private static void CreateScreamerOverlay(out GameObject canvasGo, out Image flashOverlay, out Image[] glitchBars)
        {
            canvasGo = new GameObject("WatchtowerScreamerCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9990;

            var flashGo = new GameObject("ScreamerFlashOverlay");
            flashGo.transform.SetParent(canvasGo.transform, false);
            var fRt = flashGo.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            flashOverlay = flashGo.AddComponent<Image>();
            flashOverlay.color = new Color(1f, 1f, 1f, 0.75f);
            flashOverlay.raycastTarget = false;

            glitchBars = new Image[4];
            for (int i = 0; i < glitchBars.Length; i++)
            {
                var barGo = new GameObject($"VHSGlitchBar_{i}");
                barGo.transform.SetParent(canvasGo.transform, false);
                var bRt = barGo.AddComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0.2f * i);
                bRt.anchorMax = new Vector2(1f, 0.2f * i + 0.02f);
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
                var img = barGo.AddComponent<Image>();
                img.color = new Color(0.95f, 0.12f, 0.12f, 0.28f);
                img.raycastTarget = false;
                glitchBars[i] = img;
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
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
            _vignette.intensity.value = _isScreamerActive
                ? 0.72f
                : Mathf.Clamp01(redVignetteIntensity * eased + pulse);
            _vignette.smoothness.value = redVignetteSmoothness;

            if (_chromatic != null)
            {
                if (_isScreamerActive)
                {
                    _chromatic.intensity.value = 1.0f;
                }
                else
                {
                    float cPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (pulseSpeed * 1.4f));
                    _chromatic.intensity.value = madnessChromaticIntensity * eased * (0.72f + 0.28f * cPulse);
                }
            }
        }
    }
}
