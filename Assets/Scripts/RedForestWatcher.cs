using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Peeking shadow figure behind a gnarled dead tree in RedForestNightmare.
    /// Tracks the player with glowing pale-white eyes, sways eerily while watching,
    /// and smoothly darts back behind its tree trunk when the player gets close or shines the flashlight on it.
    /// </summary>
    public class RedForestWatcher : MonoBehaviour
    {
        [Header("Peeking & Hiding")]
        [SerializeField] private Vector3 hideLocalOffset = new Vector3(1.15f, -0.10f, 0.35f);
        [SerializeField] private float approachHideDistance = 10.5f;
        [SerializeField] private float flashlightHideDistance = 17.0f;
        [SerializeField] private float flashlightConeAngle = 15.0f;
        [SerializeField] private float flashlightStareThreshold = 0.32f;
        [SerializeField] private float hideSlideSpeed = 5.2f;

        [Header("Idle Sway")]
        [SerializeField] private float swayAmplitude = 0.045f;
        [SerializeField] private float swaySpeed = 1.6f;

        private static int _hiddenReactionCount;

        private Vector3 _peekPos;
        private Vector3 _hidePos;
        private Vector3 _baseScale;
        private float _phase;
        private float _flashlightTimer;
        private float _hideBlend;
        private bool _isHiding;
        private Transform _player;

        public void ConfigureHideOffset(Vector3 worldHideOffset)
        {
            hideLocalOffset = worldHideOffset;
        }

        private void Start()
        {
            _peekPos = transform.position;
            _hidePos = _peekPos + hideLocalOffset;
            _baseScale = transform.localScale;
            _phase = Random.Range(0f, Mathf.PI * 2f);

            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCounters()
        {
            _hiddenReactionCount = 0;
        }

        private void Update()
        {
            if (_player == null)
            {
                var pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _player = pc.transform;
                else return;
            }

            // Always rotate to keep pale eyes locked onto the player while peeking
            Vector3 toPlayer = _player.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (dist > 0.05f && _hideBlend < 0.85f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 6f);
            }

            if (!_isHiding)
            {
                // Subtle eerie flashlight electromagnetic flutter when watching close by
                if (dist < 14f)
                {
                    float prox = Mathf.Clamp01(1f - (dist - 5f) / 9f) * 0.45f;
                    FlashlightController.Instance?.ReportSpiritProximity(prox);
                }

                // Condition 1: player walks close to this tree
                if (dist <= approachHideDistance)
                {
                    BeginHiding();
                }
                // Condition 2: player aims flashlight directly at the peeking shadow
                else if (dist <= flashlightHideDistance)
                {
                    var flash = FlashlightController.Instance;
                    if (flash != null && flash.IsOn)
                    {
                        Transform lt = flash.LightTransform;
                        Vector3 eyeWorld = transform.position + Vector3.up * 1.75f;
                        Vector3 toEye = (eyeWorld - lt.position).normalized;
                        if (Vector3.Angle(lt.forward, toEye) <= flashlightConeAngle)
                        {
                            _flashlightTimer += Time.deltaTime;
                            if (_flashlightTimer >= flashlightStareThreshold)
                                BeginHiding();
                        }
                        else
                        {
                            _flashlightTimer = Mathf.Max(0f, _flashlightTimer - Time.deltaTime * 1.5f);
                        }
                    }
                }
            }

            if (_isHiding)
            {
                _hideBlend = Mathf.MoveTowards(_hideBlend, 1f, Time.deltaTime * hideSlideSpeed);
                float eased = _hideBlend * _hideBlend * (3f - 2f * _hideBlend);
                transform.position = Vector3.Lerp(_peekPos, _hidePos, eased);
                transform.localScale = Vector3.Lerp(_baseScale, _baseScale * 0.45f, eased);
                if (_hideBlend >= 0.99f)
                    gameObject.SetActive(false);
            }
            else
            {
                float t = Time.time * swaySpeed + _phase;
                Vector3 sway = new Vector3(Mathf.Sin(t) * swayAmplitude, Mathf.Sin(t * 0.7f) * 0.03f, 0f);
                transform.position = _peekPos + sway;
            }
        }

        private void BeginHiding()
        {
            if (_isHiding) return;
            _isHiding = true;
            _hiddenReactionCount++;

            if (_hiddenReactionCount == 1)
            {
                SubtitleUI.Instance?.Show("Кто там?! Они... прячутся за деревьями.", 3.2f);
                ProceduralAudioManager.Instance?.PlayHorrorStinger(0.45f);
            }
            else if (_hiddenReactionCount == 4)
            {
                SubtitleUI.Instance?.Show("Они все смотрят... просто иди к двери.", 3.0f);
            }
        }
    }
}
