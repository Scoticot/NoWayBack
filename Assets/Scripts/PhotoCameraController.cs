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

        [Header("3D Held Camera Model")]
        [SerializeField] private Transform heldCameraModel;
        [SerializeField] private Vector3 hipLocalPos = new Vector3(0.20f, -0.17f, 0.34f);
        [SerializeField] private Vector3 hipLocalEuler = new Vector3(6f, -14f, 4f);
        [SerializeField] private Vector3 eyeLocalPos = new Vector3(0.045f, -0.028f, 0.12f);
        [SerializeField] private Vector3 eyeLocalEuler = Vector3.zero;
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

            // Smooth FOV zoom + 3D Leica camera raise-to-eye animation
            float targetFov = IsCameraRaised ? cameraFov : normalFov;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 10f);

            _raiseLerp = Mathf.MoveTowards(_raiseLerp, IsCameraRaised ? 1f : 0f, Time.deltaTime * 6.5f);
            if (heldCameraModel != null)
            {
                float s = _raiseLerp * _raiseLerp * (3f - 2f * _raiseLerp);
                float sway = Mathf.Sin(Time.time * 2.2f) * 0.003f * (1f - s);
                heldCameraModel.localPosition = Vector3.Lerp(hipLocalPos + new Vector3(0f, sway, 0f), eyeLocalPos, s);
                heldCameraModel.localRotation = Quaternion.Slerp(Quaternion.Euler(hipLocalEuler), Quaternion.Euler(eyeLocalEuler), s);
                // Hide 3D body once pressed right up to eye so player sees cleanly through optical viewfinder
                bool show3D = _raiseLerp < 0.88f;
                if (heldCameraModel.gameObject.activeSelf != show3D)
                    heldCameraModel.gameObject.SetActive(show3D);
            }
            if (viewfinderRoot != null)
            {
                bool showVf = IsCameraRaised && _raiseLerp >= 0.85f && !_isCapturing;
                if (viewfinderRoot.activeSelf != showVf)
                    viewfinderRoot.SetActive(showVf);
            }

            // Left Click takes photo while raised
            if (IsCameraRaised && _raiseLerp >= 0.85f && !_isCapturing && mouse.leftButton.wasPressedThisFrame)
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
            PhotoClueTarget hitClue = null;
            if (Physics.Raycast(_cam.transform.position, _cam.transform.forward, out RaycastHit hit, photoRange))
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

            Texture2D snap = new Texture2D(320, 180, TextureFormat.RGB24, false);
            RenderTexture rt = new RenderTexture(320, 180, 16);
            RenderTexture prev = _cam.targetTexture;
            _cam.targetTexture = rt;
            _cam.Render();
            RenderTexture.active = rt;
            snap.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
            snap.Apply();
            _cam.targetTexture = prev;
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
