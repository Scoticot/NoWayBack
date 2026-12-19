using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
    /// <summary>
    /// Handles photo viewfinder, clue tag checking, spirit reveal ONLY while aiming camera,
    /// glitch-frame flash (broken pickup / ambulance), and adding captured photos to the Notebook.
    /// </summary>
    public class PhotoCameraController : MonoBehaviour
    {
        public static PhotoCameraController Instance { get; private set; }

        [Header("Settings")]
        [SerializeField] private float photoRange = 14f;
        [SerializeField] private float cameraFov = 46f;
        [SerializeField] private float normalFov = 62f;

        [Header("3D Held Camera Model & Live LCD Screen")]
        [SerializeField] private Transform heldCameraModel;
        [SerializeField] private Camera lensRenderCamera;
        [SerializeField] private Vector3 stowedLocalPos = new Vector3(0.18f, -0.46f, 0.24f);
        [SerializeField] private Vector3 stowedLocalEuler = new Vector3(32f, 168f, 0f);
        [SerializeField] private Vector3 hipLocalPos = new Vector3(0.18f, -0.14f, 0.34f);
        [SerializeField] private Vector3 hipLocalEuler = new Vector3(4f, 168f, 0f);
        [SerializeField] private Vector3 eyeLocalPos = new Vector3(0.0f, 0.005f, 0.17f);
        [SerializeField] private Vector3 eyeLocalEuler = new Vector3(0f, 180f, 0f);
        [SerializeField] private Light cameraFlashLight;

        [Header("Photo Inspect Cutscene")]
        [SerializeField] private bool enablePhotoInspectCutscene = true;
        [SerializeField] private float inspectFov = 50f;
        [SerializeField] private float inspectHoldDuration = 2.45f;
        [SerializeField] private float inspectMinSkipTime = 1.25f;
        [SerializeField] private float inspectPrintBrightness = 0.62f;
        [SerializeField] private float inspectFillIntensity = 0.22f;

        [Header("UI References")]
        [SerializeField] private GameObject viewfinderRoot;
        [SerializeField] private Image flashOverlay;
        [SerializeField] private GameObject glitchOverlayRoot;
        [SerializeField] private TextMeshProUGUI glitchLabel;

        public bool IsCameraEquipped { get; private set; }
        public bool IsCameraRaised { get; private set; }
        public bool IsInspectingPhoto { get; private set; }
        public bool IsFullyRaised => IsCameraEquipped && IsCameraRaised && _raiseLerp >= 0.72f;
        public bool ExternalFovOverride { get; set; }
        public Camera LensRenderCamera => lensRenderCamera != null ? lensRenderCamera : _cam;

        private Camera _cam;
        private PlayerController _player;
        private readonly List<PhotoClueTarget> _allClues = new List<PhotoClueTarget>();
        private bool _isCapturing;
        private float _equipLerp;
        private float _raiseLerp;

        // Active photo-inspect cutscene state (kept for safe cleanup if interrupted)
        private Coroutine _activeCaptureCoroutine;
        private PolaroidPhotoRig _activeInspectRig;
        private Transform _inspectCamPivot;
        private Quaternion _inspectStartCamRot;
        private bool _hasInspectStartCamRot;
        private PhotoClueTarget _inspectPendingClue;
        private Texture2D _inspectPendingSnap;
        private bool _inspectClueTriggered;
        private float _inspectTargetFov;

        public void SetHeldCameraModel(Transform model, Light flashLight = null)
        {
            heldCameraModel = model;
            cameraFlashLight = flashLight;
            if (heldCameraModel != null)
            {
                heldCameraModel.localPosition = stowedLocalPos;
                heldCameraModel.localRotation = Quaternion.Euler(stowedLocalEuler);
                heldCameraModel.gameObject.SetActive(false);
            }
            if (cameraFlashLight != null) cameraFlashLight.enabled = false;
        }

        private void Awake()
        {
            Instance = this;
            _player = GetComponent<PlayerController>();
            _cam = Camera.main;

            // Start with camera stowed away (press Q to equip)
            IsCameraEquipped = false;
            IsCameraRaised = false;
            _equipLerp = 0f;
            _raiseLerp = 0f;
            if (heldCameraModel != null)
            {
                heldCameraModel.localPosition = stowedLocalPos;
                heldCameraModel.localRotation = Quaternion.Euler(stowedLocalEuler);
                heldCameraModel.gameObject.SetActive(false);
            }
            if (lensRenderCamera != null) lensRenderCamera.enabled = false;
        }

        public void StowCamera()
        {
            IsCameraEquipped = false;
            SetCameraRaised(false);
        }

        public void ForceStowImmediately()
        {
            AbortInspectCutscene(unlockControls: false, flushPendingClue: true);
            IsCameraEquipped = false;
            SetCameraRaised(false);
            _equipLerp = 0f;
            _raiseLerp = 0f;
            if (heldCameraModel != null)
            {
                heldCameraModel.localPosition = stowedLocalPos;
                heldCameraModel.localRotation = Quaternion.Euler(stowedLocalEuler);
                heldCameraModel.gameObject.SetActive(false);
            }
            if (lensRenderCamera != null) lensRenderCamera.enabled = false;
            if (viewfinderRoot != null) viewfinderRoot.SetActive(false);
            if (cameraFlashLight != null) cameraFlashLight.enabled = false;
            if (flashOverlay != null) flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        }

        private void OnDisable()
        {
            bool sceneAlive = gameObject.scene.isLoaded;
            AbortInspectCutscene(unlockControls: false, flushPendingClue: sceneAlive);
        }

        private void OnDestroy()
        {
            AbortInspectCutscene(unlockControls: false, flushPendingClue: false);
            if (Instance == this) Instance = null;
        }

        private void AbortInspectCutscene(bool unlockControls, bool flushPendingClue)
        {
            if (_activeCaptureCoroutine != null)
            {
                StopCoroutine(_activeCaptureCoroutine);
                _activeCaptureCoroutine = null;
            }

            if (_activeInspectRig != null)
            {
                _activeInspectRig.Dispose();
                _activeInspectRig = null;
            }

            if (flushPendingClue && _inspectPendingClue != null && !_inspectClueTriggered && _inspectPendingSnap != null)
            {
                _inspectClueTriggered = true;
                _inspectPendingClue.OnPhotographed(_inspectPendingSnap);
            }
            _inspectPendingClue = null;
            _inspectPendingSnap = null;
            _inspectClueTriggered = false;

            if (_hasInspectStartCamRot && _inspectCamPivot != null)
            {
                _inspectCamPivot.localRotation = _inspectStartCamRot;
            }
            _hasInspectStartCamRot = false;
            _inspectCamPivot = null;

            bool wasInspecting = IsInspectingPhoto;
            IsInspectingPhoto = false;
            _isCapturing = false;

            if (wasInspecting && _cam != null && !ExternalFovOverride)
                _cam.fieldOfView = normalFov;

            if (unlockControls && wasInspecting && _player != null)
            {
                _player.ControlsLocked = false;
                PlayerController.LockCursor(true);
            }
        }

        public void SetEquippedAndRaised(bool equipped, bool raised, bool snapImmediately = false)
        {
            IsCameraEquipped = equipped;
            SetCameraRaised(equipped && raised);
            if (snapImmediately)
            {
                _equipLerp = equipped ? 1f : 0f;
                _raiseLerp = (equipped && raised) ? 1f : 0f;
                if (heldCameraModel != null)
                {
                    heldCameraModel.gameObject.SetActive(equipped);
                    if (equipped)
                    {
                        heldCameraModel.localPosition = raised ? eyeLocalPos : hipLocalPos;
                        heldCameraModel.localRotation = Quaternion.Euler(raised ? eyeLocalEuler : hipLocalEuler);
                    }
                }
                if (lensRenderCamera != null) lensRenderCamera.enabled = equipped;
            }
        }

        public void RegisterClue(PhotoClueTarget clue)
        {
            if (!_allClues.Contains(clue))
                _allClues.Add(clue);
        }

        public void SetUI(GameObject viewfinder, Image flash, GameObject glitchRoot, TextMeshProUGUI glitchText)
        {
            viewfinderRoot = viewfinder;
            flashOverlay = flash;
            glitchOverlayRoot = glitchRoot;
            glitchLabel = glitchText;
            if (viewfinderRoot != null) viewfinderRoot.SetActive(false);
            if (glitchOverlayRoot != null) glitchOverlayRoot.SetActive(false);
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;

            bool locked = _player != null && _player.ControlsLocked;
            if (locked)
            {
                // Automatically stow camera whenever Notebook or Dialogue opens!
                if (IsCameraEquipped || IsCameraRaised)
                    StowCamera();
            }
            else
            {
                var mouse = Mouse.current;
                var kb = Keyboard.current;
                if (mouse != null && kb != null)
                {
                    // Q equips or stows the camera completely
                    if (kb.qKey.wasPressedThisFrame)
                    {
                        IsCameraEquipped = !IsCameraEquipped;
                        if (!IsCameraEquipped)
                            SetCameraRaised(false);
                    }

                    // Right Click raises/lowers camera to eye (only while equipped!)
                    if (IsCameraEquipped && mouse.rightButton.wasPressedThisFrame)
                    {
                        SetCameraRaised(!IsCameraRaised);
                    }

                    // Left Click takes photo while raised to eye
                    if (IsCameraEquipped && IsCameraRaised && _raiseLerp >= 0.82f && !_isCapturing && mouse.leftButton.wasPressedThisFrame)
                    {
                        TryTakePhoto();
                    }
                }
            }

            // Smooth FOV zoom + 2-stage animation (stowed <-> hip <-> eye)
            if (!ExternalFovOverride)
            {
                float targetFov = IsInspectingPhoto
                    ? _inspectTargetFov
                    : ((IsCameraEquipped && IsCameraRaised) ? 54f : normalFov);
                float fovSpeed = IsInspectingPhoto ? 5.5f : 10f;
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * fovSpeed);
            }

            _equipLerp = Mathf.MoveTowards(_equipLerp, IsCameraEquipped ? 1f : 0f, Time.deltaTime * 6.5f);
            _raiseLerp = Mathf.MoveTowards(_raiseLerp, (IsCameraEquipped && IsCameraRaised) ? 1f : 0f, Time.deltaTime * 6.5f);

            bool cameraVisible = _equipLerp > 0.01f;
            if (heldCameraModel != null)
            {
                if (heldCameraModel.gameObject.activeSelf != cameraVisible)
                    heldCameraModel.gameObject.SetActive(cameraVisible);

                if (cameraVisible)
                {
                    float e = _equipLerp * _equipLerp * (3f - 2f * _equipLerp);
                    float s = _raiseLerp * _raiseLerp * (3f - 2f * _raiseLerp);
                    float sway = Mathf.Sin(Time.time * 2.2f) * 0.003f * (1f - s);

                    Vector3 hipPosWithSway = hipLocalPos + new Vector3(0f, sway, 0f);
                    Vector3 basePos = Vector3.Lerp(stowedLocalPos, hipPosWithSway, e);
                    Quaternion baseRot = Quaternion.Slerp(Quaternion.Euler(stowedLocalEuler), Quaternion.Euler(hipLocalEuler), e);

                    heldCameraModel.localPosition = Vector3.Lerp(basePos, eyeLocalPos, s);
                    heldCameraModel.localRotation = Quaternion.Slerp(baseRot, Quaternion.Euler(eyeLocalEuler), s);
                }
            }

            // Render live LCD only when camera is actually out (saves GPU when stowed!)
            if (lensRenderCamera != null && lensRenderCamera.enabled != cameraVisible)
                lensRenderCamera.enabled = cameraVisible;

            // Only show fullscreen UI viewfinder if there is NO live LCD camera attached
            if (viewfinderRoot != null)
            {
                bool showVf = (lensRenderCamera == null) && IsCameraEquipped && IsCameraRaised && _raiseLerp >= 0.85f && !_isCapturing;
                if (viewfinderRoot.activeSelf != showVf)
                    viewfinderRoot.SetActive(showVf);
            }
        }

        private void SetCameraRaised(bool raised)
        {
            IsCameraRaised = raised;
            if (!raised && viewfinderRoot != null)
                viewfinderRoot.SetActive(false);

            // Toggle spirits that are ONLY visible through camera lens
            foreach (var clue in _allClues)
            {
                if (clue != null)
                    clue.OnCameraAimChanged(raised);
            }
        }

        public void TryTakePhoto()
        {
            if (_isCapturing) return;
            Camera rayCam = lensRenderCamera != null ? lensRenderCamera : _cam;
            if (rayCam == null) return;

            PhotoClueTarget hitClue = null;
            var hits = Physics.RaycastAll(rayCam.transform.position, rayCam.transform.forward, photoRange, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;

                var candidate = col.GetComponentInParent<PhotoClueTarget>();
                if (candidate != null && candidate.IsClueActive && !candidate.AlreadyPhotographed)
                {
                    hitClue = candidate;
                    break;
                }

                // Stop searching behind solid opaque world geometry (walls/doors/terrain)
                if (!col.isTrigger)
                    break;
            }

            if (hitClue == null || !hitClue.IsClueActive || hitClue.AlreadyPhotographed)
            {
                SubtitleUI.Instance?.Show("Это не нужно для расследования. Плёнку нужно оставить для более нужного.", 3.5f);
                return;
            }

            _activeCaptureCoroutine = StartCoroutine(CapturePhotoRoutine(hitClue));
        }

        private IEnumerator CapturePhotoRoutine(PhotoClueTarget clue)
        {
            _isCapturing = true;
            ProceduralAudioManager.Instance?.PlayCameraShutter();

            // Capture actual frame right before overlays
            if (viewfinderRoot != null) viewfinderRoot.SetActive(false);
            yield return new WaitForEndOfFrame();

            // Capture actual frame from the lens render camera (or main camera fallback)
            Camera captureCam = lensRenderCamera != null ? lensRenderCamera : _cam;
            Texture2D snap = new Texture2D(320, 240, TextureFormat.RGB24, false);
            RenderTexture rt = new RenderTexture(320, 240, 16);
            RenderTexture prev = captureCam.targetTexture;
            captureCam.targetTexture = rt;
            captureCam.Render();
            RenderTexture.active = rt;
            snap.ReadPixels(new Rect(0, 0, 320, 240), 0, 0);
            snap.Apply();
            captureCam.targetTexture = prev;
            RenderTexture.active = null;
            Destroy(rt);

            // Real 3D camera flash illuminating the dark forest + white screen flash
            if (cameraFlashLight != null) cameraFlashLight.enabled = true;
            if (clue.TriggersCustomScreamer && !enablePhotoInspectCutscene)
            {
                // Fallback when inspect cutscene is disabled: snap bright white flash straight into jumpscare
                if (flashOverlay != null)
                    flashOverlay.color = new Color(1f, 1f, 1f, 0.94f);
                yield return new WaitForSeconds(0.07f);
                if (cameraFlashLight != null) cameraFlashLight.enabled = false;
                if (flashOverlay != null) flashOverlay.color = new Color(1f, 1f, 1f, 0f);

                _isCapturing = false;
                _activeCaptureCoroutine = null;
                clue.OnPhotographed(snap);
                yield break;
            }

            if (flashOverlay != null)
            {
                flashOverlay.color = new Color(1f, 1f, 1f, 0.9f);
                float t = 0f;
                while (t < 0.25f)
                {
                    t += Time.deltaTime;
                    flashOverlay.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.9f, 0f, t / 0.25f));
                    if (cameraFlashLight != null && t > 0.12f) cameraFlashLight.enabled = false;
                    yield return null;
                }
                flashOverlay.color = new Color(1f, 1f, 1f, 0f);
            }
            if (cameraFlashLight != null) cameraFlashLight.enabled = false;

            // Optional 0.35s glitch vision (brief inexplicable flash — no direct spoilers!)
            if (clue.ShowAccidentGlitch && glitchOverlayRoot != null)
            {
                if (glitchLabel != null)
                    glitchLabel.text = "/// ... ///";
                glitchOverlayRoot.SetActive(true);
                ProceduralAudioManager.Instance?.PlayAmbulanceSiren(0.45f);
                yield return new WaitForSeconds(0.32f);
                glitchOverlayRoot.SetActive(false);
            }

            bool playInspect = enablePhotoInspectCutscene && _cam != null;

            if (playInspect)
            {
                yield return PlayPhotoInspectCutscene(clue, snap);
                _isCapturing = false;
                _activeCaptureCoroutine = null;
                yield break;
            }

            if (IsCameraRaised && viewfinderRoot != null)
                viewfinderRoot.SetActive(true);

            // Process clue outcome
            clue.OnPhotographed(snap);
            ProceduralAudioManager.Instance?.PlayNotebookWrite();

            if (clue.TearsPhotoAndTriggersMadness)
            {
                SetCameraRaised(false);
            }

            _isCapturing = false;
            _activeCaptureCoroutine = null;
        }

        private IEnumerator PlayPhotoInspectCutscene(PhotoClueTarget clue, Texture2D snap)
        {
            Transform camPivot = (_player != null && _player.CameraPivot != null)
                ? _player.CameraPivot
                : _cam.transform;

            _inspectCamPivot = camPivot;
            _inspectStartCamRot = camPivot.localRotation;
            _hasInspectStartCamRot = true;
            _inspectPendingClue = clue;
            _inspectPendingSnap = snap;
            _inspectClueTriggered = false;
            _inspectTargetFov = _cam != null ? _cam.fieldOfView : normalFov;

            IsInspectingPhoto = true;
            if (_player != null)
                _player.ControlsLocked = true;
            StowCamera();
            if (viewfinderRoot != null)
                viewfinderRoot.SetActive(false);

            float startPitch = _inspectStartCamRot.eulerAngles.x;
            if (startPitch > 180f) startPitch -= 360f;
            float lookPitch = Mathf.Clamp(startPitch + 8.5f, -76f, 76f);
            Quaternion midDownRot = Quaternion.Euler(Mathf.Lerp(startPitch, lookPitch, 0.50f), 0f, -0.7f);
            Quaternion inspectHeadRot = Quaternion.Euler(lookPitch, 0f, -1.6f);

            // Build 3D curved instant Polaroid card parented to the player's camera
            _activeInspectRig = new PolaroidPhotoRig(camPivot, snap);
            _activeInspectRig.SetDevelopProgress(0f, inspectPrintBrightness);
            _activeInspectRig.SetFillIntensity(0f);

            Transform rigT = _activeInspectRig.Root.transform;
            Vector3 startPos = new Vector3(0.048f, -0.235f, 0.285f);
            Quaternion startRot = Quaternion.Euler(36f, -14f, -16f);
            Vector3 holdStartPos = new Vector3(0.005f, 0.020f, 0.252f);
            Quaternion holdStartRot = Quaternion.Euler(-4.5f, 6.0f, 3.2f);
            Vector3 holdEndPos = new Vector3(-0.005f, 0.017f, 0.232f);
            Quaternion holdEndRot = Quaternion.Euler(-2.8f, -4.5f, -2.4f);
            Vector3 tuckPos = new Vector3(-0.175f, -0.235f, 0.260f);
            Quaternion tuckRot = Quaternion.Euler(24f, -18f, 22f);

            rigT.localPosition = startPos;
            rigT.localRotation = startRot;
            _activeInspectRig.Root.SetActive(false);

            // -----------------------------------------------------------------
            // PHASE 1 (0.42s): Lower camera & eject fresh instant photo
            // -----------------------------------------------------------------
            ProceduralAudioManager.Instance?.PlayPhotoEject(0.72f);
            float ejectDur = 0.42f;
            float t = 0f;
            while (t < ejectDur)
            {
                t += Time.deltaTime;
                float s = SmoothStep01(t / ejectDur);
                camPivot.localRotation = Quaternion.Slerp(_inspectStartCamRot, midDownRot, s);
                yield return null;
            }

            bool isScreamerClue = clue != null && clue.TriggersCustomScreamer;
            bool isTearClue = clue != null && clue.TearsPhotoAndTriggersMadness;
            bool deferClueUntilAfterInspect = isScreamerClue || isTearClue;

            // -----------------------------------------------------------------
            // PHASE 2 (0.58s): Pull out photo & lift smoothly up to Daniel's eyes
            // -----------------------------------------------------------------
            _activeInspectRig.Root.SetActive(true);
            ProceduralAudioManager.Instance?.PlayPaperRustle(0.58f, 1.12f);
            _inspectTargetFov = inspectFov;

            float liftDur = 0.58f;
            t = 0f;
            while (t < liftDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / liftDur);
                float ease = SmoothStep01(u);
                // Tiny subtle wrist overshoot arc on lift
                float arcY = Mathf.Sin(u * Mathf.PI) * 0.010f;
                Vector3 pos = Vector3.Lerp(startPos, holdStartPos, ease);
                pos.y += arcY;
                rigT.localPosition = pos;
                rigT.localRotation = Quaternion.Slerp(startRot, holdStartRot, ease);
                camPivot.localRotation = Quaternion.Slerp(midDownRot, inspectHeadRot, ease);

                _activeInspectRig.SetFillIntensity(Mathf.Lerp(0f, inspectFillIntensity, ease));
                _activeInspectRig.SetDevelopProgress(u * 0.22f, inspectPrintBrightness);

                // For normal clues, trigger outcome as photo reaches eye height so stinger & reaction line hit dramatically.
                // For screamer / madness clues, let Daniel watch the photo develop first before erupting!
                if (!deferClueUntilAfterInspect && !_inspectClueTriggered && u >= 0.72f && _inspectPendingClue != null)
                {
                    _inspectClueTriggered = true;
                    _inspectPendingClue.OnPhotographed(snap);
                }
                yield return null;
            }

            if (!deferClueUntilAfterInspect && !_inspectClueTriggered && _inspectPendingClue != null)
            {
                _inspectClueTriggered = true;
                _inspectPendingClue.OnPhotographed(snap);
            }

            // -----------------------------------------------------------------
            // PHASE 3: Photo develops & Daniel examines it closely
            // -----------------------------------------------------------------
            float holdDur = isScreamerClue
                ? Mathf.Max(1.65f, inspectHoldDuration * 0.72f)
                : Mathf.Max(inspectMinSkipTime, inspectHoldDuration);
            float madness = SanityDirector.Instance != null ? SanityDirector.Instance.Madness01 : 0f;
            float tremorAmp = isScreamerClue
                ? 0.00175f
                : Mathf.Lerp(0.00055f, 0.00145f, Mathf.Clamp01(madness + (isTearClue ? 0.55f : 0.15f)));
            t = 0f;
            while (t < holdDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / holdDur);
                float ease = SmoothStep01(u);

                // Develop from 22% -> 100% over the first ~1.05s of inspection
                float dev = Mathf.Lerp(0.22f, 1.0f, Mathf.Clamp01(t / 1.05f));
                _activeInspectRig.SetDevelopProgress(dev, inspectPrintBrightness);

                // Subtle organic handheld lean-in, breathing sway & tense micro-tremor
                float time = Time.time;
                float swayX = Mathf.Sin(time * 1.45f) * 0.0018f + Mathf.Sin(time * 14.3f) * tremorAmp;
                float swayY = Mathf.Cos(time * 1.95f) * 0.0015f + Mathf.Cos(time * 17.1f) * tremorAmp * 0.75f;
                float swayRoll = Mathf.Sin(time * 1.25f) * 0.65f + Mathf.Sin(time * 11.7f) * (tremorAmp * 260f);

                Vector3 pos = Vector3.Lerp(holdStartPos, holdEndPos, ease) + new Vector3(swayX, swayY, 0f);
                Quaternion rot = Quaternion.Slerp(holdStartRot, holdEndRot, ease) * Quaternion.Euler(0f, 0f, swayRoll);
                rigT.localPosition = pos;
                rigT.localRotation = rot;

                // Subtle head nod & tiny shift as he studies the developed image
                float headPitch = lookPitch + Mathf.Sin(u * Mathf.PI) * 1.4f;
                float headYaw = Mathf.Lerp(-0.6f, 0.8f, ease);
                camPivot.localRotation = Quaternion.Euler(headPitch, headYaw, Mathf.Lerp(-1.6f, 0.8f, ease));

                // Allow player to smoothly lower the photo early once it finishes developing (except screamer buildup)
                if (!isScreamerClue && t >= inspectMinSkipTime && WasInspectSkipPressed())
                    break;

                yield return null;
            }

            // -----------------------------------------------------------------
            // PHASE 4: Lower photo toward diary (or drop swiftly into screamer!)
            // -----------------------------------------------------------------
            ProceduralAudioManager.Instance?.PlayPaperRustle(isScreamerClue ? 0.68f : 0.50f, isScreamerClue ? 1.18f : 0.90f);
            if (!isScreamerClue)
                ProceduralAudioManager.Instance?.PlayNotebookWrite();
            _inspectTargetFov = normalFov;

            Vector3 leavePos = rigT.localPosition;
            Quaternion leaveRot = rigT.localRotation;
            Quaternion leaveHeadRot = camPivot.localRotation;
            float tuckDur = isScreamerClue ? 0.24f : 0.55f;
            t = 0f;
            while (t < tuckDur)
            {
                t += Time.deltaTime;
                float s = SmoothStep01(t / tuckDur);
                rigT.localPosition = Vector3.Lerp(leavePos, tuckPos, s);
                rigT.localRotation = Quaternion.Slerp(leaveRot, tuckRot, s);
                camPivot.localRotation = Quaternion.Slerp(leaveHeadRot, _inspectStartCamRot, s);
                _activeInspectRig.SetFillIntensity(Mathf.Lerp(inspectFillIntensity, 0f, s));
                yield return null;
            }

            // Clean up rig & runtime materials (snap stays owned by NotebookUI)
            if (_activeInspectRig != null)
            {
                _activeInspectRig.Dispose();
                _activeInspectRig = null;
            }
            camPivot.localRotation = _inspectStartCamRot;
            if (isScreamerClue && _cam != null && !ExternalFovOverride)
                _cam.fieldOfView = normalFov;

            PhotoClueTarget pendingClue = _inspectPendingClue;
            bool shouldFireDeferred = deferClueUntilAfterInspect && !_inspectClueTriggered && pendingClue != null;
            if (shouldFireDeferred)
                _inspectClueTriggered = true;

            _hasInspectStartCamRot = false;
            _inspectCamPivot = null;
            _inspectPendingClue = null;
            _inspectPendingSnap = null;
            _inspectClueTriggered = false;

            IsInspectingPhoto = false;
            _isCapturing = false;
            _activeCaptureCoroutine = null;

            // Unlock right before deferred event so a screamer listener re-locks synchronously on the same frame
            // (0-frame unlock gap), while preventing a soft-lock if no screamer listener is attached.
            if (_player != null)
            {
                _player.ControlsLocked = false;
                PlayerController.LockCursor(true);
            }

            if (shouldFireDeferred)
                pendingClue.OnPhotographed(snap);
        }

        private static bool WasInspectSkipPressed()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return true;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                return true;
            return false;
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
