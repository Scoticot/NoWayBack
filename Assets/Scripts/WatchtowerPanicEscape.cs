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
    /// After Daniel sees the mauled corpse inside the watchtower, climbs ALL the way back down off the stairs
    /// onto clear forest ground (never while still on any stair step or railing), triggers a smooth,
    /// obstacle-free first-person panic sprint into the forest as the fog turns blood-red,
    /// culminating in a stumble/blackout and seamless transition to RedForestNightmare.
    /// </summary>
    public class WatchtowerPanicEscape : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WatchtowerCorpseRevealEvent revealEvent;
        [SerializeField] private string targetSceneName = "RedForestNightmare";

        [Header("Descent Detection (Strict Ground Off-Stairs)")]
        [SerializeField] private float groundOffsetThreshold = 0.55f;
        [SerializeField] private float minHorizontalDistanceToTrigger = 6.0f;
        [SerializeField] private float maxGroundWaitSeconds = 0.85f;

        [Header("Panic Sprint Settings")]
        [SerializeField] private float sprintSpeed = 6.2f;
        [SerializeField] private float totalSequenceDuration = 6.2f;
        [SerializeField] private Vector3 preferredEscapeDir = new Vector3(-0.24f, 0f, -0.97f);

        public bool EscapeTriggered => _triggered;
        public float TotalSprintDistanceMoved { get; private set; }
        public int StuckRecoveryCount { get; private set; }

        private bool _triggered;
        private float _groundHeight;
        private float _onGroundTimer;
        private PlayerController _player;
        private Terrain _terrain;

        private void Awake()
        {
            if (revealEvent == null)
                revealEvent = GetComponentInChildren<WatchtowerCorpseRevealEvent>(true);

            _terrain = FindAnyObjectByType<Terrain>();
            if (_terrain != null)
                _groundHeight = _terrain.SampleHeight(transform.position) + _terrain.transform.position.y;
            else
                _groundHeight = transform.position.y;
        }

        private void Update()
        {
            if (_triggered) return;
            if (revealEvent == null || !revealEvent.HasSeenCorpse || revealEvent.IsScreamerPlaying) return;

            if (_player == null)
                _player = FindAnyObjectByType<PlayerController>();
            if (_player == null) return;

            if (_terrain == null)
                _terrain = FindAnyObjectByType<Terrain>();

            Vector3 pPos = _player.transform.position;
            float localGroundY = _terrain != null
                ? _terrain.SampleHeight(pPos) + _terrain.transform.position.y
                : _groundHeight;

            // 1. Must actually be down at terrain elevation (NOT halfway down the stairs!)
            bool atGroundLevel = pPos.y <= localGroundY + groundOffsetThreshold;
            if (!atGroundLevel)
            {
                _onGroundTimer = 0f;
                return;
            }

            // 2. Feet must be standing on real Terrain — NEVER on Watchtower_Collision stairs/landings!
            if (!IsStandingOnClearTerrain(pPos))
            {
                _onGroundTimer = 0f;
                return;
            }

            // 3. Must be clear of the tower base & bottom stair footprint (~5.7m radius)
            Vector2 deltaXZ = new Vector2(pPos.x - transform.position.x, pPos.z - transform.position.z);
            float distXZ = deltaXZ.magnitude;
            if (distXZ < 5.35f)
            {
                _onGroundTimer = 0f;
                return;
            }

            _onGroundTimer += Time.deltaTime;
            bool clearPastStairs = distXZ >= minHorizontalDistanceToTrigger && _onGroundTimer >= 0.25f;
            bool farEnoughImmediately = distXZ >= minHorizontalDistanceToTrigger + 1.2f;
            bool lingeredOnGroundOutsideBase = _onGroundTimer >= maxGroundWaitSeconds;

            if (clearPastStairs || farEnoughImmediately || lingeredOnGroundOutsideBase)
            {
                TriggerEscapeNow();
            }
        }

        private bool IsStandingOnClearTerrain(Vector3 playerPos)
        {
            Vector3 probeOrigin = playerPos + Vector3.up * 0.65f;
            var hits = Physics.RaycastAll(probeOrigin, Vector3.down, 1.55f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (_player != null && col.transform.IsChildOf(_player.transform)) continue;

                // If standing directly over any part of the watchtower/stairs, DO NOT trigger yet!
                if (col.transform.IsChildOf(transform))
                    return false;

                if (col is TerrainCollider)
                    return true;

                // Any non-watchtower solid ground surface
                return true;
            }

            return false;
        }

        public void TriggerEscapeNow()
        {
            if (_triggered) return;
            _triggered = true;
            StartCoroutine(PanicEscapeRoutine());
        }

        private float CastClearance(Vector3 origin, Vector3 dir, float radius, float maxDist, out RaycastHit nearestHit)
        {
            nearestHit = default;
            var hits = Physics.SphereCastAll(origin, radius, dir, maxDist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (_player != null && col.transform.IsChildOf(_player.transform)) continue;
                if (col is TerrainCollider) continue;

                nearestHit = hits[i];
                return hits[i].distance;
            }
            return maxDist;
        }

        private Vector3 PickClearEscapeDirection(Vector3 playerPos)
        {
            Vector3 awayFromTower = playerPos - transform.position;
            awayFromTower.y = 0f;
            if (awayFromTower.sqrMagnitude < 0.04f)
                awayFromTower = preferredEscapeDir;
            awayFromTower.Normalize();

            Vector3 pref = preferredEscapeDir;
            pref.y = 0f;
            if (pref.sqrMagnitude < 0.01f) pref = Vector3.back;
            pref.Normalize();

            Vector3 probeOrigin = playerPos + Vector3.up * 1.05f;
            const float scanDist = 22f;

            Vector3 bestDir = awayFromTower;
            float bestScore = -9999f;

            for (int i = 0; i < 16; i++)
            {
                float angle = i * 22.5f;
                Vector3 candidate = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                float clearDist = CastClearance(probeOrigin, candidate, 0.52f, scanDist, out RaycastHit hit);

                bool hitsTower = hit.collider != null && hit.collider.transform.IsChildOf(transform);
                float awayDot = Vector3.Dot(candidate, awayFromTower);
                float prefDot = Vector3.Dot(candidate, pref);

                float score = clearDist * 2.2f + awayDot * 10f + prefDot * 8f;

                // Strongly avoid running back into the watchtower or into a nearby tree
                if (hitsTower) score -= 80f;
                if (awayDot < 0.0f) score -= 28f;
                if (clearDist < 6.0f) score -= 45f;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = candidate;
                }
            }

            return bestDir.normalized;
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
            PhotoCameraController.Instance?.ForceStowImmediately();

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

            // Pick a guaranteed unobstructed corridor pointing AWAY from the watchtower base!
            Vector3 runDir = PickClearEscapeDirection(_player.transform.position);
            Quaternion startYaw = _player.transform.rotation;
            Quaternion targetYaw = Quaternion.LookRotation(runDir, Vector3.up);

            float startEyeY = camPivot != null ? camPivot.localPosition.y : 1.62f;
            const float standEyeY = 1.62f;
            float startPitch = 0f;
            if (camPivot != null)
            {
                startPitch = camPivot.localRotation.eulerAngles.x;
                if (startPitch > 180f) startPitch -= 360f;
            }

            // Beat 1: Immediate panic shock!
            ProceduralAudioManager.Instance?.PlayHorrorStinger(0.95f);
            SubtitleUI.Instance?.Show("Господи... кто-то внизу! Надо убираться отсюда! БЕГИ!", 2.3f);

            TotalSprintDistanceMoved = 0f;
            StuckRecoveryCount = 0;

            float elapsed = 0f;
            bool line2Shown = false;
            bool line3Shown = false;
            bool stumbleStingerPlayed = false;
            float verticalVel = -2f;
            float bobPhase = 0f;

            Vector3 lastCheckPos = _player.transform.position;
            float stuckCheckTimer = 0f;

            while (elapsed < totalSequenceDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float norm = Mathf.Clamp01(elapsed / totalSequenceDuration);

                // Wild electromagnetic flashlight flicker throughout panic sprint
                flash?.ReportSpiritProximity(Mathf.Lerp(0.75f, 1.0f, norm));

                // Stage 1 (0..0.68s): whip turn smoothly toward clear escape corridor
                float turnT = Mathf.Clamp01(elapsed / 0.68f);
                float smoothTurn = turnT * turnT * (3f - 2f * turnT);

                // 3-whisker dynamic obstacle steering so Daniel NEVER snags on watchtower beams or tree trunks!
                if (elapsed > 0.35f && elapsed < totalSequenceDuration - 0.85f)
                {
                    Vector3 probeOrigin = _player.transform.position + Vector3.up * 1.05f;
                    float centerClear = CastClearance(probeOrigin, runDir, 0.48f, 4.5f, out RaycastHit centerHit);
                    if (centerClear < 4.2f)
                    {
                        Vector3 leftDir = Quaternion.Euler(0f, -34f, 0f) * runDir;
                        Vector3 rightDir = Quaternion.Euler(0f, 34f, 0f) * runDir;
                        float leftClear = CastClearance(probeOrigin, leftDir, 0.45f, 6.5f, out _);
                        float rightClear = CastClearance(probeOrigin, rightDir, 0.45f, 6.5f, out _);

                        Vector3 steerTarget = (rightClear >= leftClear) ? rightDir : leftDir;
                        float urgency = centerClear < 2.0f ? 11f : 6.5f;
                        runDir = Vector3.Slerp(runDir, steerTarget, dt * urgency).normalized;
                        runDir.y = 0f;
                        runDir.Normalize();
                        targetYaw = Quaternion.LookRotation(runDir, Vector3.up);
                    }
                }

                if (elapsed <= 0.68f)
                {
                    _player.transform.rotation = Quaternion.Slerp(startYaw, targetYaw, smoothTurn);
                }
                else
                {
                    float weaveYaw = Mathf.Sin(elapsed * 4.4f) * 4.0f;
                    float glance = 0f;
                    if (elapsed > 2.2f && elapsed < 3.0f)
                    {
                        float g = Mathf.Sin(((elapsed - 2.2f) / 0.8f) * Mathf.PI);
                        glance = g * 24f;
                    }
                    Quaternion desired = targetYaw * Quaternion.Euler(0f, weaveYaw + glance, 0f);
                    _player.transform.rotation = Quaternion.Slerp(_player.transform.rotation, desired, dt * 8.5f);
                }

                // Move forward once turn is underway, slowing cleanly into the final stumble
                float moveBlend = Mathf.Clamp01((elapsed - 0.32f) / 0.38f) * Mathf.Clamp01((totalSequenceDuration - 0.55f - elapsed) / 0.55f);
                float curSpeed = sprintSpeed * moveBlend;

                Vector3 prevPos = _player.transform.position;
                if (cc != null)
                {
                    // Ensure standing capsule height cleanly if player was crouching
                    if (cc.height < 1.75f)
                    {
                        cc.height = Mathf.MoveTowards(cc.height, 1.8f, dt * 4f);
                        cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
                    }

                    if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
                    else verticalVel += -20f * dt;

                    Vector3 step = runDir * curSpeed + Vector3.up * verticalVel;
                    cc.Move(step * dt);
                }
                Vector3 movedDelta = _player.transform.position - prevPos;
                movedDelta.y = 0f;
                TotalSprintDistanceMoved += movedDelta.magnitude;

                // Anti-stuck safety net: if ever impeded by an unforeseen rock/trunk/post, immediately re-pick open lane!
                if (moveBlend > 0.55f && elapsed < totalSequenceDuration - 1.1f)
                {
                    stuckCheckTimer += dt;
                    if (stuckCheckTimer >= 0.25f)
                    {
                        Vector3 disp = _player.transform.position - lastCheckPos;
                        disp.y = 0f;
                        float expected = curSpeed * stuckCheckTimer;
                        if (disp.magnitude < expected * 0.32f)
                        {
                            runDir = PickClearEscapeDirection(_player.transform.position);
                            targetYaw = Quaternion.LookRotation(runDir, Vector3.up);
                            StuckRecoveryCount++;
                        }
                        lastCheckPos = _player.transform.position;
                        stuckCheckTimer = 0f;
                    }
                }
                else
                {
                    lastCheckPos = _player.transform.position;
                    stuckCheckTimer = 0f;
                }

                ProceduralAudioManager.Instance?.SetFootstepMoving(moveBlend > 0.2f, true, false);

                // Smooth camera transition from current pitch -> frantic head-bob -> final stumble drop
                if (camPivot != null)
                {
                    float camBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.45f));
                    float eyeY = Mathf.Lerp(startEyeY, standEyeY, camBlend);

                    bobPhase += dt * (12.8f + norm * 3.0f) * Mathf.Max(0.25f, moveBlend);
                    float bobY = Mathf.Sin(bobPhase) * 0.056f * moveBlend;
                    float bobX = Mathf.Cos(bobPhase * 0.5f) * 0.030f * moveBlend;

                    float stumbleT = Mathf.Clamp01((elapsed - (totalSequenceDuration - 1.25f)) / 1.0f);
                    float stumbleEase = stumbleT * stumbleT;

                    float targetPitch = Mathf.Sin(bobPhase * 0.5f) * 2.6f * moveBlend + stumbleEase * 32f;
                    float pitch = Mathf.Lerp(startPitch, targetPitch, camBlend);
                    float roll = Mathf.Sin(bobPhase * 0.5f + 0.6f) * 4.2f * moveBlend - stumbleEase * 18f;

                    camPivot.localPosition = new Vector3(bobX, eyeY + bobY - stumbleEase * 0.55f, 0f);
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

                // Blood-red fog takeover begins quickly (0.55s) so forest silhouettes & trees rushing past are visible even with dead flashlight!
                float redFogT = Mathf.Clamp01((elapsed - 0.55f) / 2.85f);
                float redFogSmooth = redFogT * redFogT * (3f - 2f * redFogT);
                RenderSettings.fogColor = Color.Lerp(origFogColor, nightmareFogColor, redFogSmooth);
                RenderSettings.fogDensity = Mathf.Lerp(origFogDensity, 0.125f, redFogSmooth);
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
