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

        [Header("UI References")]
        [SerializeField] private GameObject viewfinderRoot;
        [SerializeField] private Image flashOverlay;
        [SerializeField] private GameObject glitchOverlayRoot;
        [SerializeField] private TextMeshProUGUI glitchLabel;

        public bool IsCameraEquipped { get; private set; }
        public bool IsCameraRaised { get; private set; }
        public bool IsFullyRaised => IsCameraEquipped && IsCameraRaised && _raiseLerp >= 0.72f;
        public bool ExternalFovOverride { get; set; }
        public Camera LensRenderCamera => lensRenderCamera != null ? lensRenderCamera : _cam;

        private Camera _cam;
        private PlayerController _player;
        private readonly List<PhotoClueTarget> _allClues = new List<PhotoClueTarget>();
        private bool _isCapturing;
        private float _equipLerp;
        private float _raiseLerp;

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
                float targetFov = (IsCameraEquipped && IsCameraRaised) ? 54f : normalFov;
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 10f);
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

            StartCoroutine(CapturePhotoRoutine(hitClue));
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
            if (clue.TriggersCustomScreamer)
            {
                // Snap bright white flash briefly, then let the jumpscare erupt RIGHT OUT OF THE FLASH!
                if (flashOverlay != null)
                    flashOverlay.color = new Color(1f, 1f, 1f, 0.94f);
                yield return new WaitForSeconds(0.07f);
                if (cameraFlashLight != null) cameraFlashLight.enabled = false;
                if (flashOverlay != null) flashOverlay.color = new Color(1f, 1f, 1f, 0f);

                _isCapturing = false;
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
        }
    }
}
