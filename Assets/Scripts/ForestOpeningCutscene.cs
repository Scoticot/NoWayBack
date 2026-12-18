using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// First-person opening cutscene at the start of ForestLocation:
    /// 1) Daniel exits his parked rusty pickup beside the trailhead barrier (car door open + step out + heavy door slam).
    /// 2) He unfolds and studies his old paper trail map (Daniel_OldMap.fbx).
    /// 3) Suddenly, a muffled distant ambulance siren echoes from far down the empty forest highway.
    /// 4) Daniel lowers the map, turns toward the distant highway sound, and wonders aloud how an ambulance
    ///    could possibly be driving out here in the middle of nowhere, then turns back toward the trail as control unlocks.
    /// </summary>
    public class ForestOpeningCutscene : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Transform pickupTransform;
        [SerializeField] private Transform trailLookTarget;
        [SerializeField] private GameObject mapAssetPrefab;
        [SerializeField] private AudioClip ambulanceSirenClip;

        [Header("Distant Siren Settings")]
        [SerializeField] private Vector3 sirenWorldOrigin = new Vector3(-52f, 4.5f, -69f);
        [SerializeField] private float sirenPeakVolume = 0.34f;
        [SerializeField] private float sirenLowPassHz = 1150f;

        [Header("Dialogue (Subtitles Only)")]
        [SerializeField] private string reactionLine1 = "Сирена скорой?.. В такой глуши?";
        [SerializeField] private string reactionLine2 = "Откуда ей тут взяться... Ближайший город в десятках километров отсюда.";

        public bool IsPlaying { get; private set; }
        public bool HasCompleted { get; private set; }
        public bool SirenPlayed { get; private set; }
        public int CurrentPhase { get; private set; }

        private IEnumerator Start()
        {
            IsPlaying = true;
            CurrentPhase = 0;

            // Pure black overlay on frame 0 so fade-in from Main Menu is seamless with zero flash
            var fadeCanvasGo = new GameObject("OpeningCutsceneFadeCanvas");
            var canvas = fadeCanvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9998;

            var fadeImgGo = new GameObject("FadeBlack");
            fadeImgGo.transform.SetParent(fadeCanvasGo.transform, false);
            var rect = fadeImgGo.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var fadeImg = fadeImgGo.AddComponent<Image>();
            fadeImg.color = Color.black;
            fadeImg.raycastTarget = false;

            var player = FindAnyObjectByType<PlayerController>();
            var flashlight = FindAnyObjectByType<FlashlightController>();
            var terrain = FindAnyObjectByType<Terrain>();

            if (player != null)
                player.ControlsLocked = true;
            PlayerController.LockCursor(true);
            PhotoCameraController.Instance?.ForceStowImmediately();
            ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);

            // Sunset scene starts with flashlight OFF
            if (flashlight != null)
                flashlight.ForceState(false);

            yield return null;

            if (pickupTransform == null)
            {
                var pGo = GameObject.Find("Daniel_Pickup");
                if (pGo != null) pickupTransform = pGo.transform;
            }
            if (trailLookTarget == null)
            {
                var bGo = GameObject.Find("Start_Forest_Barrier");
                if (bGo != null) trailLookTarget = bGo.transform;
            }

            Transform camPivot = player != null && player.CameraPivot != null
                ? player.CameraPivot
                : (Camera.main != null ? Camera.main.transform : null);

            if (player == null || camPivot == null)
            {
                Destroy(fadeCanvasGo);
                if (player != null) player.ControlsLocked = false;
                IsPlaying = false;
                HasCompleted = true;
                yield break;
            }

            var cc = player.GetComponent<CharacterController>();

            // Compute exact driver-side exit coordinates beside Daniel_Pickup (front is -Z local, left/driver door is +X local)
            Vector3 exitStartPos;
            Vector3 exitStandPos;
            if (pickupTransform != null)
            {
                exitStartPos = pickupTransform.TransformPoint(new Vector3(1.22f, 0f, -0.45f));
                exitStandPos = pickupTransform.TransformPoint(new Vector3(1.88f, 0f, -0.22f));
            }
            else
            {
                exitStartPos = player.transform.position;
                exitStandPos = player.transform.position;
            }

            if (terrain != null)
            {
                exitStartPos.y = terrain.SampleHeight(exitStartPos) + terrain.transform.position.y + 0.04f;
                exitStandPos.y = terrain.SampleHeight(exitStandPos) + terrain.transform.position.y + 0.04f;
            }

            // Facing directions:
            // - Trail/Barrier forward (where Daniel is headed after getting out)
            Vector3 trailDir = trailLookTarget != null
                ? (trailLookTarget.position - exitStandPos)
                : (pickupTransform != null ? -pickupTransform.forward : Vector3.forward);
            trailDir.y = 0f;
            if (trailDir.sqrMagnitude < 0.01f) trailDir = Vector3.forward;
            trailDir.Normalize();
            Quaternion trailYaw = Quaternion.LookRotation(trailDir, Vector3.up);

            // - Initial cab exit gaze (angled slightly out of driver door toward side/front)
            Vector3 cabOutDir = pickupTransform != null
                ? (pickupTransform.right * 0.72f - pickupTransform.forward * 0.69f)
                : trailDir;
            cabOutDir.y = 0f;
            cabOutDir.Normalize();
            Quaternion exitStartYaw = Quaternion.LookRotation(cabOutDir, Vector3.up);

            // - Distant highway siren gaze (looking back-left along the empty sunset highway)
            Vector3 sirenDir = sirenWorldOrigin - exitStandPos;
            sirenDir.y = 0f;
            if (sirenDir.sqrMagnitude < 0.01f) sirenDir = new Vector3(-0.92f, 0f, -0.39f);
            sirenDir.Normalize();
            Quaternion sirenYaw = Quaternion.LookRotation(sirenDir, Vector3.up);

            // Position Daniel right at the cab exit threshold, seated low before stepping out
            const float standEyeY = 1.62f;
            const float seatedEyeY = 1.12f;

            if (cc != null) cc.enabled = false;
            player.transform.position = exitStartPos;
            player.transform.rotation = exitStartYaw;
            camPivot.localPosition = new Vector3(0f, seatedEyeY, 0f);
            camPivot.localRotation = Quaternion.Euler(8f, 0f, -3.5f);

            // Prepare 3D open map rig attached to camera (initially tucked below view)
            GameObject mapRig = null;
            Light mapFillLight = null;
            Vector3 mapStowedPos = new Vector3(0.0f, -0.34f, 0.34f);
            Quaternion mapStowedRot = Quaternion.Euler(-28f, 180f, 0f);
            Vector3 mapHeldPos = new Vector3(0.0f, -0.065f, 0.365f);
            Quaternion mapHeldRot = Quaternion.Euler(-11f, 180f, 0f);
            Vector3 mapLoweredPos = new Vector3(0.04f, -0.22f, 0.34f);
            Quaternion mapLoweredRot = Quaternion.Euler(-24f, 174f, -6f);

            if (mapAssetPrefab != null)
            {
                mapRig = Instantiate(mapAssetPrefab, camPivot);
                mapRig.name = "OpeningCutscene_DanielOldMap";
                mapRig.transform.localPosition = mapStowedPos;
                mapRig.transform.localRotation = mapStowedRot;
                mapRig.transform.localScale = Vector3.one;

                var openMap = mapRig.transform.Find("OldMap_Open");
                var crumpledMap = mapRig.transform.Find("OldMap_Crumpled");
                if (openMap != null)
                {
                    openMap.localPosition = Vector3.zero;
                    openMap.localRotation = Quaternion.identity;
                    openMap.gameObject.SetActive(true);
                }
                if (crumpledMap != null)
                    crumpledMap.gameObject.SetActive(false);

                mapRig.SetActive(false);

                var fillGo = new GameObject("OpeningMapFillLight");
                fillGo.transform.SetParent(camPivot, false);
                fillGo.transform.localPosition = new Vector3(0.04f, 0.05f, 0.14f);
                mapFillLight = fillGo.AddComponent<Light>();
                mapFillLight.type = LightType.Point;
                mapFillLight.color = new Color(1.0f, 0.88f, 0.72f);
                mapFillLight.range = 0.45f;
                mapFillLight.intensity = 0f;
                mapFillLight.shadows = LightShadows.None;
            }

            // =========================================================================
            // PHASE 1 (0.0 -> 1.55s): Open car door, step out onto gravel & shut door!
            // =========================================================================
            CurrentPhase = 1;
            ProceduralAudioManager.Instance?.PlayCarDoorOpen(0.82f);

            float dur1 = 1.55f;
            float t = 0f;
            bool stepSoundPlayed = false;
            bool doorSlamPlayed = false;

            while (t < dur1)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur1);

                // Fade from black smoothly in first 0.75s
                float fadeA = 1f - Smooth(Mathf.Clamp01(t / 0.75f));
                fadeImg.color = new Color(0f, 0f, 0f, fadeA);

                // Step out of cab onto gravel & rise from seated -> standing eye height
                float stepU = Smooth(Mathf.Clamp01(u / 0.72f));
                Vector3 pos = Vector3.Lerp(exitStartPos, exitStandPos, stepU);
                if (terrain != null)
                    pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y + 0.04f;
                player.transform.position = pos;

                // Subtle step bounce as boots touch gravel
                float stepBounce = Mathf.Sin(stepU * Mathf.PI) * 0.045f;
                float eyeY = Mathf.Lerp(seatedEyeY, standEyeY, stepU) + stepBounce;

                if (!stepSoundPlayed && u >= 0.42f)
                {
                    stepSoundPlayed = true;
                    ProceduralAudioManager.Instance?.PlayFootstep();
                }

                // Turn smoothly toward the forest barrier/trail while shutting the pickup door
                float turnU = Smooth(Mathf.Clamp01((u - 0.35f) / 0.65f));
                player.transform.rotation = Quaternion.Slerp(exitStartYaw, trailYaw, turnU);

                // Heavy metal door slam + subtle thud jolt at u = 0.78
                float slamJolt = 0f;
                if (!doorSlamPlayed && u >= 0.78f)
                {
                    doorSlamPlayed = true;
                    ProceduralAudioManager.Instance?.PlayCarDoorSlam(0.92f);
                }
                if (doorSlamPlayed)
                {
                    float dtSlam = (u - 0.78f) / 0.22f;
                    slamJolt = Mathf.Sin(dtSlam * Mathf.PI * 2f) * Mathf.Exp(-dtSlam * 5f) * 1.4f;
                }

                float pitch = Mathf.Lerp(8f, 2f, stepU) + slamJolt;
                float roll = Mathf.Lerp(-3.5f, 0f, stepU) + slamJolt * 0.8f;
                camPivot.localPosition = new Vector3(0f, eyeY, 0f);
                camPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);
                yield return null;
            }

            if (cc != null) cc.enabled = true;
            Destroy(fadeCanvasGo);
            camPivot.localPosition = new Vector3(0f, standEyeY, 0f);

            // =========================================================================
            // PHASE 2 (1.55 -> 4.25s): Unfold 3D map & check the trail entrance
            // =========================================================================
            CurrentPhase = 2;
            if (mapRig != null)
                mapRig.SetActive(true);
            ProceduralAudioManager.Instance?.PlayPaperRustle(0.75f);

            float dur2 = 2.70f;
            t = 0f;
            while (t < dur2)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur2);

                if (u < 0.28f)
                {
                    // Lift map into view and look down at it
                    float k = Smooth(u / 0.28f);
                    camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 13.5f, k), 0f, 0f);
                    if (mapRig != null)
                    {
                        mapRig.transform.localPosition = Vector3.Lerp(mapStowedPos, mapHeldPos, k);
                        mapRig.transform.localRotation = Quaternion.Slerp(mapStowedRot, mapHeldRot, k);
                    }
                    if (mapFillLight != null)
                        mapFillLight.intensity = Mathf.Lerp(0f, 0.032f, k);
                }
                else if (u < 0.62f)
                {
                    // Briefly glance up at the forest barrier & info board ahead, comparing with map
                    float k = Smooth((u - 0.28f) / 0.34f);
                    float glanceUp = Mathf.Sin(k * Mathf.PI);
                    camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(13.5f, 1.5f, glanceUp), Mathf.Sin(k * Mathf.PI) * -6f, 0f);
                    if (mapRig != null)
                    {
                        float sway = Mathf.Sin(t * 2.2f) * 0.0025f;
                        mapRig.transform.localPosition = mapHeldPos + new Vector3(sway, -0.035f * glanceUp, 0f);
                        mapRig.transform.localRotation = mapHeldRot;
                    }
                }
                else
                {
                    // Study map closely right before the distant siren cuts through the silence
                    float sway = Mathf.Sin(t * 2.0f) * 0.0025f;
                    camPivot.localRotation = Quaternion.Euler(13.5f, 0f, 0f);
                    if (mapRig != null)
                        mapRig.transform.localPosition = mapHeldPos + new Vector3(sway, 0f, 0f);
                }

                yield return null;
            }

            // =========================================================================
            // PHASE 3 (4.25 -> 8.85s): Distant ambulance siren! Turn toward highway & reflect
            // =========================================================================
            CurrentPhase = 3;
            AudioSource distantSirenSrc = SpawnDistantSirenAudio(sirenWorldOrigin);
            SirenPlayed = true;

            // Brief 0.45s pause as the distant siren first registers, then Daniel freezes & turns toward it!
            t = 0f;
            while (t < 0.45f)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / 0.45f);
                camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(13.5f, 7f, Smooth(u)), 0f, 0f);
                if (mapRig != null)
                    mapRig.transform.localPosition = Vector3.Lerp(mapHeldPos, mapHeldPos + new Vector3(0f, -0.02f, 0f), Smooth(u));
                yield return null;
            }

            // Lower map + turn smoothly around toward the distant highway sound!
            ProceduralAudioManager.Instance?.PlayPaperRustle(0.55f, 0.94f);
            float turnDur = 1.15f;
            t = 0f;
            Quaternion turnStartYaw = player.transform.rotation;
            Quaternion turnStartCamRot = camPivot.localRotation;

            while (t < turnDur)
            {
                t += Time.deltaTime;
                float s = Smooth(t / turnDur);
                player.transform.rotation = Quaternion.Slerp(turnStartYaw, sirenYaw, s);
                camPivot.localRotation = Quaternion.Slerp(turnStartCamRot, Quaternion.Euler(0.5f, 0f, 0f), s);
                if (mapRig != null)
                {
                    mapRig.transform.localPosition = Vector3.Lerp(mapHeldPos, mapLoweredPos, s);
                    mapRig.transform.localRotation = Quaternion.Slerp(mapHeldRot, mapLoweredRot, s);
                }
                if (mapFillLight != null)
                    mapFillLight.intensity = Mathf.Lerp(0.032f, 0f, s);
                yield return null;
            }

            // Thoughtful Line 1 while gazing down the empty sunset highway
            SubtitleUI.Instance?.Show(reactionLine1, 2.6f);

            // Scan slightly left and right down the empty road — nothing in sight!
            float scanDur = 2.95f;
            t = 0f;
            bool line2Shown = false;
            while (t < scanDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / scanDur);

                float scanYaw;
                if (u < 0.45f)
                    scanYaw = Mathf.Lerp(0f, -14f, Smooth(u / 0.45f));
                else
                    scanYaw = Mathf.Lerp(-14f, 11f, Smooth((u - 0.45f) / 0.55f));

                camPivot.localRotation = Quaternion.Euler(0.5f + Mathf.Sin(t * 1.4f) * 0.6f, scanYaw, 0f);

                if (!line2Shown && t >= 2.35f)
                {
                    line2Shown = true;
                    SubtitleUI.Instance?.Show(reactionLine2, 4.0f);
                }

                yield return null;
            }

            // =========================================================================
            // PHASE 4 (8.85 -> 9.85s): Tuck map away, turn back toward forest trail & unlock!
            // =========================================================================
            CurrentPhase = 4;
            ProceduralAudioManager.Instance?.PlayPaperRustle(0.50f, 0.88f);

            float finishDur = 0.95f;
            t = 0f;
            Quaternion backStartYaw = player.transform.rotation;
            Quaternion backStartCamRot = camPivot.localRotation;

            while (t < finishDur)
            {
                t += Time.deltaTime;
                float s = Smooth(t / finishDur);
                player.transform.rotation = Quaternion.Slerp(backStartYaw, trailYaw, s);
                camPivot.localRotation = Quaternion.Slerp(backStartCamRot, Quaternion.identity, s);
                if (mapRig != null)
                {
                    mapRig.transform.localPosition = Vector3.Lerp(mapLoweredPos, mapStowedPos, s);
                    mapRig.transform.localRotation = Quaternion.Slerp(mapLoweredRot, mapStowedRot, s);
                }
                yield return null;
            }

            if (mapRig != null) Destroy(mapRig);
            if (mapFillLight != null) Destroy(mapFillLight.gameObject);

            camPivot.localPosition = new Vector3(0f, standEyeY, 0f);
            camPivot.localRotation = Quaternion.identity;

            player.ControlsLocked = false;
            PlayerController.LockCursor(true);
            IsPlaying = false;
            HasCompleted = true;

            // Let the distant ambulance siren finish fading out organically even after player regains control
            if (distantSirenSrc != null)
                StartCoroutine(FadeOutAndCleanupSiren(distantSirenSrc, 3.2f));
        }

        private AudioSource SpawnDistantSirenAudio(Vector3 originPos)
        {
            if (ambulanceSirenClip == null)
            {
                ProceduralAudioManager.Instance?.PlayAmbulanceSiren(0.32f);
                return null;
            }

            var go = new GameObject("OpeningDistantAmbulanceSiren");
            go.transform.position = originPos;

            var src = go.AddComponent<AudioSource>();
            src.clip = ambulanceSirenClip;
            src.loop = false;
            src.playOnAwake = false;
            // Subtle 3D panning toward highway while keeping guaranteed audible distance presence
            src.spatialBlend = 0.72f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 20f;
            src.maxDistance = 140f;
            src.dopplerLevel = 0.35f;
            src.volume = 0f;

            // Muffle harsh high frequencies so the siren genuinely sounds far away through forest pines
            var lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = sirenLowPassHz;

            src.Play();
            StartCoroutine(DistantSirenEnvelopeRoutine(src));
            return src;
        }

        private IEnumerator DistantSirenEnvelopeRoutine(AudioSource src)
        {
            if (src == null) yield break;
            // Smooth swell in from afar over 1.2s, hold softly as it passes far down the highway
            float fadeIn = 1.25f;
            float t = 0f;
            while (t < fadeIn && src != null)
            {
                t += Time.deltaTime;
                src.volume = Mathf.Lerp(0f, sirenPeakVolume, Smooth(t / fadeIn));
                yield return null;
            }
            if (src != null)
                src.volume = sirenPeakVolume;
        }

        private IEnumerator FadeOutAndCleanupSiren(AudioSource src, float fadeDur)
        {
            if (src == null) yield break;
            float startVol = src.volume;
            float t = 0f;
            while (t < fadeDur && src != null)
            {
                t += Time.deltaTime;
                src.volume = Mathf.Lerp(startVol, 0f, Smooth(t / fadeDur));
                yield return null;
            }
            if (src != null)
            {
                src.Stop();
                Destroy(src.gameObject);
            }
        }

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
