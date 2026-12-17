using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Attached to Fire_Watchtower in DeepForestLocation.
    /// After Daniel sees the mauled corpse inside the watchtower and climbs back down to ground level,
    /// triggers a frantic first-person cinematic panic sprint into the forest as the fog turns blood-red,
    /// culminating in a disorienting stumble/blackout and seamless transition to RedForestNightmare.
    /// </summary>
    public class WatchtowerPanicEscape : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WatchtowerCorpseRevealEvent revealEvent;
        [SerializeField] private string targetSceneName = "RedForestNightmare";

        [Header("Descent Detection")]
        [SerializeField] private float groundOffsetThreshold = 2.5f;
        [SerializeField] private float minHorizontalDistanceToTrigger = 3.2f;
        [SerializeField] private float maxGroundWaitSeconds = 0.55f;

        [Header("Panic Sprint Settings")]
        [SerializeField] private float sprintSpeed = 6.2f;
        [SerializeField] private float totalSequenceDuration = 6.2f;
        [SerializeField] private Vector3 preferredEscapeDir = new Vector3(-0.24f, 0f, -0.97f);

        public bool EscapeTriggered => _triggered;

        private bool _triggered;
        private float _groundHeight;
        private float _onGroundTimer;
        private PlayerController _player;

        private void Awake()
        {
            if (revealEvent == null)
                revealEvent = GetComponentInChildren<WatchtowerCorpseRevealEvent>(true);

            var terrain = FindAnyObjectByType<Terrain>();
            if (terrain != null)
                _groundHeight = terrain.SampleHeight(transform.position) + terrain.transform.position.y;
            else
                _groundHeight = transform.position.y;
        }

        private void Update()
        {
            if (_triggered) return;
            if (revealEvent == null || !revealEvent.HasSeenCorpse) return;

            if (_player == null)
                _player = FindAnyObjectByType<PlayerController>();
            if (_player == null) return;

            // Wait until the player has climbed all the way back down to ground level around the watchtower base
            Vector3 pPos = _player.transform.position;
            float localGroundY = _groundHeight;
            var terrain = FindAnyObjectByType<Terrain>();
            if (terrain != null)
                localGroundY = terrain.SampleHeight(pPos) + terrain.transform.position.y;

            bool atGroundLevel = pPos.y <= localGroundY + groundOffsetThreshold;
            if (!atGroundLevel)
            {
                _onGroundTimer = 0f;
                return;
            }

            _onGroundTimer += Time.deltaTime;
            Vector2 deltaXZ = new Vector2(pPos.x - transform.position.x, pPos.z - transform.position.z);
            if (deltaXZ.magnitude >= minHorizontalDistanceToTrigger || _onGroundTimer >= maxGroundWaitSeconds)
            {
                TriggerEscapeNow();
            }
        }

        public void TriggerEscapeNow()
        {
            if (_triggered) return;
            _triggered = true;
            StartCoroutine(PanicEscapeRoutine());
        }

        private IEnumerator PanicEscapeRoutine()
        {
            if (_player == null)
                _player = FindAnyObjectByType<PlayerController>();
            if (_player == null) yield break;

            var cc = _player.GetComponent<CharacterController>();
            Transform camPivot = _player.CameraPivot != null
                ? _player.CameraPivot
                : (Camera.main != null ? Camera.main.transform : null);

            // Close notebook/camera cleanly BEFORE locking player controls for the panic flight
            var nb = NotebookUI.Instance;
            if (nb != null) nb.ToggleNotebook(false, 0);
            PhotoCameraController.Instance?.StowCamera();

            // Lock manual input; keep flashlight dead if its battery already died at the watchtower
            _player.ControlsLocked = true;
            PlayerController.LockCursor(true);
            var flash = FlashlightController.Instance;
            if (flash != null && !flash.IsBatteryDead) flash.ForceState(true);

            // Create crimson-to-black screen fade overlay
            var overlayImg = CreateOverlayImage();

            // Save original fog settings so we smoothly warp night fog into blood-red nightmare fog
            bool origFog = RenderSettings.fog;
            FogMode origFogMode = RenderSettings.fogMode;
            Color origFogColor = RenderSettings.fogColor;
            float origFogDensity = RenderSettings.fogDensity;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color nightmareFogColor = new Color(0.42f, 0.032f, 0.025f, 1f);

            // Runtime crimson surge volume for intense tunnel-vision panic
            var volGo = new GameObject("PanicEscape_CrimsonVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 80f;
            vol.weight = 0f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var vig = prof.Add<Vignette>(true);
            vig.active = true;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.70f, 0.01f, 0.01f, 1f);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.62f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.48f;
            var chrom = prof.Add<ChromaticAberration>(true);
            chrom.active = true;
            chrom.intensity.overrideState = true;
            chrom.intensity.value = 0.85f;
            vol.profile = prof;

            // Compute clean escape direction away from the watchtower base (biased downhill along approach trail)
            Vector3 awayFromTower = _player.transform.position - transform.position;
            awayFromTower.y = 0f;
            Vector3 pref = preferredEscapeDir;
            pref.y = 0f;
            if (pref.sqrMagnitude < 0.01f) pref = Vector3.back;
            pref.Normalize();

            Vector3 runDir = awayFromTower.sqrMagnitude > 0.25f
                ? (awayFromTower.normalized * 0.55f + pref * 0.45f).normalized
                : pref;

            Quaternion startYaw = _player.transform.rotation;
            Quaternion targetYaw = Quaternion.LookRotation(runDir, Vector3.up);
            float baseEyeY = camPivot != null ? camPivot.localPosition.y : 1.62f;

            // Beat 1: Immediate panic shock!
            ProceduralAudioManager.Instance?.PlayHorrorStinger(0.95f);
            SubtitleUI.Instance?.Show("Господи... кто-то внизу! Надо убираться отсюда! БЕГИ!", 2.3f);

            float elapsed = 0f;
            bool line2Shown = false;
            bool line3Shown = false;
            bool stumbleStingerPlayed = false;
            float verticalVel = -2f;
            float bobPhase = 0f;

            while (elapsed < totalSequenceDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float norm = Mathf.Clamp01(elapsed / totalSequenceDuration);

                // Wild electromagnetic flashlight flicker throughout panic sprint
                flash?.ReportSpiritProximity(Mathf.Lerp(0.75f, 1.0f, norm));

                // Stage 1 (0..0.75s): whip turn toward escape trail, then burst into sprint
                float turnT = Mathf.Clamp01(elapsed / 0.72f);
                float smoothTurn = turnT * turnT * (3f - 2f * turnT);

                // Gentle dynamic obstacle steering so Daniel never gets stuck on a tree trunk!
                if (elapsed > 0.65f && elapsed < totalSequenceDuration - 0.9f)
                {
                    Vector3 probeOrigin = _player.transform.position + Vector3.up * 1.0f;
                    if (Physics.SphereCast(probeOrigin, 0.42f, runDir, out RaycastHit obs, 2.8f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (obs.collider.GetComponent<TerrainCollider>() == null)
                        {
                            Vector3 right = Vector3.Cross(Vector3.up, runDir).normalized;
                            float sideSign = Vector3.Dot(obs.normal, right) >= 0f ? 1f : -1f;
                            runDir = Vector3.Slerp(runDir, (runDir + right * sideSign * 0.9f).normalized, dt * 5.5f).normalized;
                            targetYaw = Quaternion.LookRotation(runDir, Vector3.up);
                        }
                    }
                }

                if (elapsed <= 0.75f)
                {
                    _player.transform.rotation = Quaternion.Slerp(startYaw, targetYaw, smoothTurn);
                }
                else
                {
                    // Subtle frantic panic weave while sprinting
                    float weaveYaw = Mathf.Sin(elapsed * 4.4f) * 4.5f;
                    // Brief terrified micro-glance sideways around t = 2.4s
                    float glance = 0f;
                    if (elapsed > 2.2f && elapsed < 3.0f)
                    {
                        float g = Mathf.Sin(((elapsed - 2.2f) / 0.8f) * Mathf.PI);
                        glance = g * 26f;
                    }
                    Quaternion desired = targetYaw * Quaternion.Euler(0f, weaveYaw + glance, 0f);
                    _player.transform.rotation = Quaternion.Slerp(_player.transform.rotation, desired, dt * 8f);
                }

                // Move forward once turn is mostly done, slowing as Daniel stumbles at the end
                float moveBlend = Mathf.Clamp01((elapsed - 0.45f) / 0.40f) * Mathf.Clamp01((totalSequenceDuration - 0.55f - elapsed) / 0.55f);
                float curSpeed = sprintSpeed * moveBlend;

                if (cc != null)
                {
                    if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
                    else verticalVel += -20f * dt;

                    Vector3 step = runDir * curSpeed + Vector3.up * verticalVel;
                    cc.Move(step * dt);
                }

                ProceduralAudioManager.Instance?.SetFootstepMoving(moveBlend > 0.2f, true, false);

                // Frantic head-bob, roll sway, and final stumble pitch drop!
                if (camPivot != null)
                {
                    bobPhase += dt * (12.8f + norm * 3.0f) * Mathf.Max(0.25f, moveBlend);
                    float bobY = Mathf.Sin(bobPhase) * 0.058f * moveBlend;
                    float bobX = Mathf.Cos(bobPhase * 0.5f) * 0.032f * moveBlend;

                    float stumbleT = Mathf.Clamp01((elapsed - (totalSequenceDuration - 1.25f)) / 1.0f);
                    float stumbleEase = stumbleT * stumbleT;

                    float pitch = Mathf.Sin(bobPhase * 0.5f) * 2.6f * moveBlend + stumbleEase * 32f;
                    float roll = Mathf.Sin(bobPhase * 0.5f + 0.6f) * 4.2f * moveBlend - stumbleEase * 18f;

                    camPivot.localPosition = new Vector3(bobX, baseEyeY + bobY - stumbleEase * 0.55f, 0f);
                    camPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);
                }

                // Panic subtitles timed to the sprint
                if (!line2Shown && elapsed >= 2.15f)
                {
                    line2Shown = true;
                    SubtitleUI.Instance?.Show("Чёрт, чёрт, чёрт... куда я бегу?! Где тропа?!", 2.0f);
                }
                if (!line3Shown && elapsed >= 4.15f)
                {
                    line3Shown = true;
                    SubtitleUI.Instance?.Show("Нет... почему всё вокруг красное?!", 1.8f);
                }
                if (!stumbleStingerPlayed && elapsed >= totalSequenceDuration - 1.35f)
                {
                    stumbleStingerPlayed = true;
                    ProceduralAudioManager.Instance?.PlayHorrorStinger(1.0f);
                }

                // Blood-red fog takeover starting halfway through the sprint!
                float redFogT = Mathf.Clamp01((elapsed - 2.3f) / 2.6f);
                float redFogSmooth = redFogT * redFogT * (3f - 2f * redFogT);
                RenderSettings.fogColor = Color.Lerp(origFogColor, nightmareFogColor, redFogSmooth);
                RenderSettings.fogDensity = Mathf.Lerp(origFogDensity, 0.14f, redFogSmooth);
                vol.weight = redFogSmooth;

                // Crimson flash -> pitch-black fade in the final 1.25 seconds
                float fadeT = Mathf.Clamp01((elapsed - (totalSequenceDuration - 1.25f)) / 1.15f);
                if (fadeT > 0f && overlayImg != null)
                {
                    Color flashCol = Color.Lerp(new Color(0.45f, 0.02f, 0.02f, 1f), Color.black, Mathf.Clamp01(fadeT * 1.35f));
                    flashCol.a = fadeT * fadeT * (3f - 2f * fadeT);
                    overlayImg.color = flashCol;
                }

                yield return null;
            }

            ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);
            if (overlayImg != null) overlayImg.color = Color.black;

            // Brief breathless beat in total darkness before waking in the Red Forest
            yield return new WaitForSeconds(0.45f);

            if (prof != null) Destroy(prof);
            if (volGo != null) Destroy(volGo);

            if (Application.CanStreamedLevelBeLoaded(targetSceneName))
            {
                PlayerPrefs.SetString(MainMenuController.SavedScenePrefKey, targetSceneName);
                PlayerPrefs.Save();
                SceneManager.LoadScene(targetSceneName);
            }
            else
            {
                Debug.LogError($"[WatchtowerPanicEscape] Target scene '{targetSceneName}' is not in Build Settings!");
                RenderSettings.fog = origFog;
                RenderSettings.fogMode = origFogMode;
                RenderSettings.fogColor = origFogColor;
                RenderSettings.fogDensity = origFogDensity;
                _player.ControlsLocked = false;
                if (overlayImg != null) Destroy(overlayImg.transform.root.gameObject);
            }
        }

        private static Image CreateOverlayImage()
        {
            var canvasGo = new GameObject("PanicEscapeFadeCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var imgGo = new GameObject("FadeOverlay");
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = imgGo.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = false;
            return img;
        }
    }
}
