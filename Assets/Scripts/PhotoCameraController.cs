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
        [SerializeField] private Vector3 hipLocalPos = new Vector3(0.18f, -0.15f, 0.34f);
        [SerializeField] private Vector3 hipLocalEuler = new Vector3(5f, 168f, 0f);
        [SerializeField] private Vector3 eyeLocalPos = new Vector3(0.0f, -0.008f, 0.20f);
        [SerializeField] private Vector3 eyeLocalEuler = new Vector3(0f, 180f, 0f);
        [SerializeField] private Light cameraFlashLight;

        [Header("UI References")]
        [SerializeField] private GameObject viewfinderRoot;
        [SerializeField] private Image flashOverlay;
        [SerializeField] private GameObject glitchOverlayRoot;
        [SerializeField] private TextMeshProUGUI glitchLabel;

        public bool IsCameraRaised { get; private set; }

        private Camera _cam;
        private PlayerController _player;
        private readonly List<PhotoClueTarget> _allClues = new List<PhotoClueTarget>();
        private bool _isCapturing;
        private float _raiseLerp;

        public void SetHeldCameraModel(Transform model, Light flashLight = null)
        {
            heldCameraModel = model;
            cameraFlashLight = flashLight;
            if (heldCameraModel != null)
            {
                heldCameraModel.localPosition = hipLocalPos;
                heldCameraModel.localRotation = Quaternion.Euler(hipLocalEuler);
            }
            if (cameraFlashLight != null) cameraFlashLight.enabled = false;
        }

        private void Awake()
        {
            Instance = this;
            _player = GetComponent<PlayerController>();
            _cam = Camera.main;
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

            if (_player != null && _player.ControlsLocked)
            {
                if (IsCameraRaised) SetCameraRaised(false);
                return;
            }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null || kb == null) return;

            // Right Click or Q toggles camera viewfinder
            if (mouse.rightButton.wasPressedThisFrame || kb.qKey.wasPressedThisFrame)
            {
                SetCameraRaised(!IsCameraRaised);
            }

            // Smooth FOV zoom + 3D Leica camera raise-to-eye animation (keep 3D model visible so player looks into the live LCD!)
            float targetFov = IsCameraRaised ? 54f : normalFov;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 10f);

            _raiseLerp = Mathf.MoveTowards(_raiseLerp, IsCameraRaised ? 1f : 0f, Time.deltaTime * 6.5f);
            if (heldCameraModel != null)
            {
                float s = _raiseLerp * _raiseLerp * (3f - 2f * _raiseLerp);
                float sway = Mathf.Sin(Time.time * 2.2f) * 0.003f * (1f - s);
                heldCameraModel.localPosition = Vector3.Lerp(hipLocalPos + new Vector3(0f, sway, 0f), eyeLocalPos, s);
                heldCameraModel.localRotation = Quaternion.Slerp(Quaternion.Euler(hipLocalEuler), Quaternion.Euler(eyeLocalEuler), s);
                if (!heldCameraModel.gameObject.activeSelf)
                    heldCameraModel.gameObject.SetActive(true);
            }

            // Keep live LCD render camera active (always rendering live preview on the back screen!)
            if (lensRenderCamera != null && !lensRenderCamera.enabled)
                lensRenderCamera.enabled = true;

            // Only show fullscreen UI viewfinder if there is NO live LCD camera attached
            if (viewfinderRoot != null)
            {
                bool showVf = (lensRenderCamera == null) && IsCameraRaised && _raiseLerp >= 0.85f && !_isCapturing;
                if (viewfinderRoot.activeSelf != showVf)
                    viewfinderRoot.SetActive(showVf);
            }

            // Left Click takes photo while raised
            if (IsCameraRaised && _raiseLerp >= 0.82f && !_isCapturing && mouse.leftButton.wasPressedThisFrame)
            {
                TryTakePhoto();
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

        private void TryTakePhoto()
        {
            Camera rayCam = lensRenderCamera != null ? lensRenderCamera : _cam;
            PhotoClueTarget hitClue = null;
            if (Physics.Raycast(rayCam.transform.position, rayCam.transform.forward, out RaycastHit hit, photoRange, ~0, QueryTriggerInteraction.Collide))
            {
                hitClue = hit.collider.GetComponentInParent<PhotoClueTarget>();
            }

            if (hitClue == null || hitClue.AlreadyPhotographed)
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
