using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NoWayBack
{
    /// <summary>
    /// Animates an endless night forest highway treadmill behind the Main Menu:
    /// road segments, guardrails, utility poles, and 3 depth layers of pines scroll seamlessly past
    /// while the rusty pickup gently bounces on suspension with warm headlights cutting through the mist.
    /// </summary>
    public class MenuDrivingBackdrop : MonoBehaviour
    {
        [Header("Driving Motion")]
        [SerializeField] private float driveSpeed = 12.0f;
        [SerializeField] private float minScrollX = -88f;
        [SerializeField] private float maxScrollX = 120f;

        [Header("Scene References")]
        [SerializeField] private Transform pickupRoot;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float wheelRadius = 0.39f;
        [SerializeField] private Vector3 wheelSpinAxis = Vector3.right;
        [SerializeField] private Transform roadContainer;
        [SerializeField] private Transform guardrailContainer;
        [SerializeField] private Transform polesContainer;
        [SerializeField] private Transform treesContainer;
        [SerializeField] private Transform menuCamera;
        [SerializeField] private Light[] headlightSpots;

        [Header("Suspension & Camera Feel")]
        [SerializeField] private float bounceAmplitude = 0.026f;
        [SerializeField] private float cameraParallax = 0.16f;
        [SerializeField] private bool playEngineHum = true;
        [SerializeField] private float engineVolume = 0.22f;

        private Vector3 _pickupBasePos;
        private Quaternion _pickupBaseRot;
        private Vector3 _camBasePos;
        private Quaternion _camBaseRot;
        private float[] _baseHeadlightIntensities;

        private readonly List<Transform> _roadItems = new List<Transform>();
        private readonly List<Transform> _railItems = new List<Transform>();
        private readonly List<Transform> _poleItems = new List<Transform>();
        private readonly List<Transform> _treeItems = new List<Transform>();

        private AudioSource _engineSource;
        private float _roadSpan;
        private float _railSpan;
        private float _poleSpan;
        private float _treeSpan;
        private float _volumeFade = 1f;

        public void FadeOutAudio(float duration)
        {
            StartCoroutine(FadeOutRoutine(duration));
        }

        private System.Collections.IEnumerator FadeOutRoutine(float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                _volumeFade = 1f - Mathf.Clamp01(t / Mathf.Max(0.1f, dur));
                yield return null;
            }
            _volumeFade = 0f;
        }

        private void Start()
        {
            if (pickupRoot != null)
            {
                _pickupBasePos = pickupRoot.localPosition;
                _pickupBaseRot = pickupRoot.localRotation;
            }
            if (menuCamera != null)
            {
                _camBasePos = menuCamera.localPosition;
                _camBaseRot = menuCamera.localRotation;
            }
            if (headlightSpots != null && headlightSpots.Length > 0)
            {
                _baseHeadlightIntensities = new float[headlightSpots.Length];
                for (int i = 0; i < headlightSpots.Length; i++)
                    _baseHeadlightIntensities[i] = headlightSpots[i] != null ? headlightSpots[i].intensity : 0f;
            }

            CollectChildren(roadContainer, _roadItems, out _roadSpan, 16.0f);
            CollectChildren(guardrailContainer, _railItems, out _railSpan, 7.92f);
            CollectChildren(polesContainer, _poleItems, out _poleSpan, 28.0f);
            CollectChildren(treesContainer, _treeItems, out _treeSpan, 0f);
            _treeSpan = maxScrollX - minScrollX;

            if (playEngineHum)
                SetupSubtleEngineHum();
        }

        private void CollectChildren(Transform container, List<Transform> target, out float totalSpan, float itemStep)
        {
            target.Clear();
            if (container != null)
            {
                for (int i = 0; i < container.childCount; i++)
                    target.Add(container.GetChild(i));
            }
            totalSpan = (itemStep > 0f && target.Count > 0) ? target.Count * itemStep : (maxScrollX - minScrollX);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            // Scroll everything along +X while pickup faces -X -> realistic continuous drive!
            ScrollList(_roadItems, driveSpeed * dt, _roadSpan, maxScrollX);
            ScrollList(_railItems, driveSpeed * dt, _railSpan, maxScrollX);
            ScrollList(_poleItems, driveSpeed * dt, _poleSpan, maxScrollX);
            ScrollList(_treeItems, driveSpeed * dt, _treeSpan, maxScrollX);

            // Physically accurate wheel spin synchronized with road speed (omega = v / R, zero slip!)
            if (wheels != null && wheels.Length > 0 && wheelRadius > 0.05f)
            {
                float spinDeg = (driveSpeed / wheelRadius) * Mathf.Rad2Deg * dt;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null)
                        wheels[i].Rotate(wheelSpinAxis, spinDeg, Space.Self);
                }
            }

            // Subtle realistic road bumps & suspension roll on the pickup
            if (pickupRoot != null)
            {
                float bump1 = Mathf.Sin(t * 7.8f) * 0.45f;
                float bump2 = (Mathf.PerlinNoise(t * 3.4f, 1.3f) - 0.5f) * 1.4f;
                float yOff = (bump1 + bump2) * bounceAmplitude;
                float zDrift = Mathf.Sin(t * 0.55f) * 0.14f;
                float pitch = (Mathf.PerlinNoise(t * 4.2f, 5.7f) - 0.5f) * 1.15f;
                float roll = Mathf.Sin(t * 1.3f) * 0.45f + (Mathf.PerlinNoise(t * 2.9f, 9.1f) - 0.5f) * 0.65f;

                pickupRoot.localPosition = _pickupBasePos + new Vector3(0f, yOff, zDrift);
                pickupRoot.localRotation = _pickupBaseRot * Quaternion.Euler(pitch, 0f, roll);
            }

            // Very subtle alternator shimmer on warm old headlights
            if (headlightSpots != null && _baseHeadlightIntensities != null)
            {
                float shimmer = 0.96f + 0.04f * Mathf.PerlinNoise(t * 13f, 2.2f);
                for (int i = 0; i < headlightSpots.Length; i++)
                {
                    if (headlightSpots[i] != null)
                        headlightSpots[i].intensity = _baseHeadlightIntensities[i] * shimmer;
                }
            }

            // Gentle handheld chase-camera breath + soft mouse parallax
            if (menuCamera != null)
            {
                Vector2 mNorm = Vector2.zero;
                var mouse = Mouse.current;
                if (mouse != null && Screen.width > 0 && Screen.height > 0)
                {
                    Vector2 mp = mouse.position.ReadValue();
                    mNorm.x = Mathf.Clamp((mp.x / Screen.width - 0.5f) * 2f, -1f, 1f);
                    mNorm.y = Mathf.Clamp((mp.y / Screen.height - 0.5f) * 2f, -1f, 1f);
                }

                float swayX = Mathf.Sin(t * 0.62f) * 0.045f + mNorm.x * cameraParallax;
                float swayY = Mathf.Sin(t * 1.15f) * 0.025f + mNorm.y * (cameraParallax * 0.45f);
                float roll = Mathf.Sin(t * 0.48f) * 0.35f;

                Vector3 targetPos = _camBasePos + new Vector3(swayX, swayY, 0f);
                menuCamera.localPosition = Vector3.Lerp(menuCamera.localPosition, targetPos, dt * 3.5f);
                menuCamera.localRotation = Quaternion.Slerp(menuCamera.localRotation, _camBaseRot * Quaternion.Euler(-mNorm.y * 0.8f, mNorm.x * 1.1f, roll), dt * 3.5f);
            }

            if (_engineSource != null)
                _engineSource.volume = engineVolume * _volumeFade;
        }

        private void ScrollList(List<Transform> items, float dx, float span, float wrapMaxX)
        {
            if (items.Count == 0 || span <= 0.1f) return;
            for (int i = 0; i < items.Count; i++)
            {
                Transform tr = items[i];
                if (tr == null) continue;
                Vector3 p = tr.position;
                p.x += dx;
                if (p.x > wrapMaxX)
                    p.x -= span;
                tr.position = p;
            }
        }

        private void SetupSubtleEngineHum()
        {
            // Soft warm low-frequency pickup engine + asphalt tire roll loop (loopable seamlessly)
            const int sr = 22050;
            const float dur = 4.0f;
            int n = (int)(sr * dur);
            var data = new float[n];
            var rng = new System.Random(1986);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                // Seamless integer-cycle frequencies over 4.0s
                float eng = Mathf.Sin(2f * Mathf.PI * 36f * t) * 0.28f
                          + Mathf.Sin(2f * Mathf.PI * 72f * t) * 0.16f
                          + Mathf.Sin(2f * Mathf.PI * 108f * t) * 0.06f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.045f; // muted asphalt tire hiss
                float lfo = 0.88f + 0.12f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                data[i] = Mathf.Clamp((eng + lp * 0.55f) * 0.45f * lfo, -0.9f, 0.9f);
            }

            var clip = AudioClip.Create("MenuPickupHum", n, 1, sr, false);
            clip.SetData(data, 0);

            _engineSource = gameObject.AddComponent<AudioSource>();
            _engineSource.clip = clip;
            _engineSource.loop = true;
            _engineSource.spatialBlend = 0f;
            _engineSource.volume = engineVolume;
            _engineSource.Play();
        }
    }
}
