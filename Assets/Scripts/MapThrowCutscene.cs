using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// First-person opening cutscene upon entering DeepForestLocation:
    /// fades in from black into the dark deep forest, Daniel checks his useless old trail map,
    /// peers left/right into the dark pines in frustration, crumples the 3D map, hurls it onto
    /// the dirt trail ahead of him, and says: "Из-за этой карты я только потерялся...".
    /// The crumpled map remains physically lying on the trail floor afterward.
    /// </summary>
    public class MapThrowCutscene : MonoBehaviour
    {
        public static bool PendingFromTransition { get; private set; }
        private static bool _playedThisSession;

        [Header("3D Map Prefab (Daniel_OldMap.fbx containing OldMap_Open & OldMap_Crumpled)")]
        [SerializeField] private GameObject mapAssetPrefab;
        [SerializeField] private bool playWhenStartingSceneDirectly = true;

        [Header("Dialogue")]
        [SerializeField] private string lineText = "Из-за этой карты я только потерялся...";

        public static void MarkPendingFromTransition()
        {
            PendingFromTransition = true;
        }

        private IEnumerator Start()
        {
            bool shouldPlay = PendingFromTransition ||
                              (playWhenStartingSceneDirectly && !_playedThisSession && !NotebookUI.HasForesterMapSaved());

            if (!shouldPlay)
                yield break;

            PendingFromTransition = false;
            _playedThisSession = true;

            // Create immediate pure-black fade-in overlay on frame 0 so there is zero flash after scene load
            var fadeCanvasGo = new GameObject("CutsceneFadeCanvas");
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

            if (player != null)
                player.ControlsLocked = true;
            PlayerController.LockCursor(true);
            PhotoCameraController.Instance?.StowCamera();
            ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);

            // Wait one frame for camera & UI singletons to finish Awake/Start
            yield return null;

            Transform camPivot = player != null && player.CameraPivot != null
                ? player.CameraPivot
                : (Camera.main != null ? Camera.main.transform : null);

            if (camPivot == null)
            {
                Destroy(fadeCanvasGo);
                if (player != null) player.ControlsLocked = false;
                yield break;
            }

            // Ensure flashlight is ON (located at local z=0.44 on Main Camera, so map held at z=0.355 sits cleanly behind the beam!)
            if (flashlight != null)
            {
                flashlight.ForceState(true);
                flashlight.CutsceneIntensityScale = 1.0f;
            }

            // Spawn 3D open + crumpled map pair attached to camera pivot
            GameObject mapRig = null;
            Transform openMap = null;
            Transform crumpledMap = null;
            Light mapReadLight = null;

            if (mapAssetPrefab != null)
            {
                mapRig = Instantiate(mapAssetPrefab, camPivot);
                mapRig.name = "Cutscene_DanielOldMap";
                mapRig.transform.localPosition = new Vector3(0f, -0.32f, 0.35f);
                mapRig.transform.localRotation = Quaternion.Euler(-22f, 180f, 0f);
                mapRig.transform.localScale = Vector3.one;

                openMap = mapRig.transform.Find("OldMap_Open");
                crumpledMap = mapRig.transform.Find("OldMap_Crumpled");

                if (openMap != null)
                {
                    openMap.localPosition = Vector3.zero;
                    openMap.localRotation = Quaternion.identity;
                    openMap.gameObject.SetActive(true);
                }
                if (crumpledMap != null)
                {
                    crumpledMap.localPosition = Vector3.zero;
                    crumpledMap.localRotation = Quaternion.identity;
                    crumpledMap.gameObject.SetActive(false);
                }

                // Calibrated low-intensity close reading light (zero bloom at 0.23m under postExposure +0.9!)
                var fillGo = new GameObject("MapReadFillLight");
                fillGo.transform.SetParent(camPivot, false);
                fillGo.transform.localPosition = new Vector3(0.04f, 0.05f, 0.13f);
                mapReadLight = fillGo.AddComponent<Light>();
                mapReadLight.type = LightType.Point;
                mapReadLight.color = new Color(1.0f, 0.94f, 0.82f);
                mapReadLight.range = 0.44f;
                mapReadLight.intensity = 0.058f;
                mapReadLight.shadows = LightShadows.None;
            }

            Vector3 heldPos = new Vector3(0.0f, -0.055f, 0.355f);
            Quaternion heldRot = Quaternion.Euler(-12f, 180f, 0f);
            Vector3 stowedPos = new Vector3(0.0f, -0.32f, 0.33f);
            Quaternion stowedRot = Quaternion.Euler(-30f, 180f, 0f);

            // ------------------------------------------------------------------
            // PHASE 1 (0.0 -> 0.95s): Smooth fade-in from black + lift map into view
            // ------------------------------------------------------------------
            ProceduralAudioManager.Instance?.PlayPaperRustle(0.75f);
            float dur1 = 0.95f;
            float t = 0f;
            while (t < dur1)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur1);
                float s = Smooth(u);

                fadeImg.color = new Color(0f, 0f, 0f, 1f - s);
                camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 14f, s), 0f, 0f);

                if (mapRig != null)
                {
                    mapRig.transform.localPosition = Vector3.Lerp(stowedPos, heldPos, s);
                    mapRig.transform.localRotation = Quaternion.Slerp(stowedRot, heldRot, s);
                }
                yield return null;
            }
            Destroy(fadeCanvasGo);

            // ------------------------------------------------------------------
            // PHASE 2 (0.95 -> 2.75s): Peer left & right into dark forest vs useless map
            // ------------------------------------------------------------------
            float dur2 = 1.80f;
            t = 0f;
            bool rustlePlayed = false;
            while (t < dur2)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur2);

                float yaw;
                float pitch;
                float mapDrop;
                if (u < 0.34f)
                {
                    // Look up & left into dark pines
                    float k = Smooth(u / 0.34f);
                    yaw = Mathf.Lerp(0f, -26f, k);
                    pitch = Mathf.Lerp(14f, 1f, k);
                    mapDrop = Mathf.Lerp(0f, -0.08f, k);
                }
                else if (u < 0.72f)
                {
                    // Swing gaze right across dark trail
                    float k = Smooth((u - 0.34f) / 0.38f);
                    yaw = Mathf.Lerp(-26f, 23f, k);
                    pitch = Mathf.Lerp(1f, 3f, k);
                    mapDrop = -0.08f;
                }
                else
                {
                    // Drop gaze back to useless map in frustration
                    float k = Smooth((u - 0.72f) / 0.28f);
                    yaw = Mathf.Lerp(23f, 0f, k);
                    pitch = Mathf.Lerp(3f, 15f, k);
                    mapDrop = Mathf.Lerp(-0.08f, 0.01f, k);
                    if (!rustlePlayed && k > 0.35f)
                    {
                        rustlePlayed = true;
                        ProceduralAudioManager.Instance?.PlayPaperRustle(0.80f, 1.06f);
                    }
                }

                camPivot.localRotation = Quaternion.Euler(pitch, yaw, -yaw * 0.08f);
                if (mapRig != null)
                {
                    float tremble = u > 0.78f ? Mathf.Sin(t * 44f) * 0.008f : Mathf.Sin(t * 2.5f) * 0.003f;
                    mapRig.transform.localPosition = heldPos + new Vector3(tremble, mapDrop, 0f);
                    mapRig.transform.localRotation = heldRot * Quaternion.Euler(0f, 0f, tremble * 320f);
                }
                yield return null;
            }

            // ------------------------------------------------------------------
            // PHASE 3 (2.75 -> 3.45s): Speak subtitle & angrily crumple map!
            // ------------------------------------------------------------------
            SubtitleUI.Instance?.Show(lineText, 4.4f);
            ProceduralAudioManager.Instance?.PlayPaperCrumple(0.92f);

            float dur3 = 0.55f;
            t = 0f;
            bool swappedToCrumpled = false;
            Vector3 crumpleTargetPos = new Vector3(0.08f, -0.08f, 0.34f);

            while (t < dur3)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur3);
                float shake = Mathf.Sin(t * 58f) * (1f - u) * 0.014f;

                camPivot.localRotation = Quaternion.Euler(15f + shake * 80f, shake * 60f, shake * 120f);

                if (mapRig != null)
                {
                    mapRig.transform.localPosition = Vector3.Lerp(heldPos, crumpleTargetPos, Smooth(u)) + new Vector3(shake, -shake * 0.5f, 0f);
                    if (!swappedToCrumpled && u < 0.58f)
                    {
                        // Visually crunch the open map inward before swapping to the 3D crumpled ball!
                        float sq = 1f - (u / 0.58f) * 0.58f;
                        if (openMap != null)
                        {
                            openMap.localScale = new Vector3(sq, sq * 0.85f, 1.2f + (1f - sq) * 2.5f);
                            openMap.localRotation = Quaternion.Euler(u * 45f, u * 35f, shake * 400f);
                        }
                    }
                    else if (!swappedToCrumpled)
                    {
                        swappedToCrumpled = true;
                        if (openMap != null) openMap.gameObject.SetActive(false);
                        if (crumpledMap != null)
                        {
                            crumpledMap.gameObject.SetActive(true);
                            crumpledMap.localScale = Vector3.one * 1.15f;
                        }
                    }
                    else if (crumpledMap != null)
                    {
                        float k = (u - 0.58f) / 0.42f;
                        crumpledMap.localScale = Vector3.Lerp(Vector3.one * 1.15f, Vector3.one, Smooth(k));
                    }
                }
                yield return null;
            }

            // ------------------------------------------------------------------
            // PHASE 4 (3.45 -> 3.80s): Angry throw wind-up & snap launch!
            // ------------------------------------------------------------------
            Vector3 windupPos = new Vector3(0.22f, 0.02f, 0.25f);
            Vector3 releasePos = new Vector3(0.03f, -0.02f, 0.52f);

            // Brief wind-up (0.18s)
            t = 0f;
            while (t < 0.18f)
            {
                t += Time.deltaTime;
                float s = Smooth(t / 0.18f);
                camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(15f, 8f, s), Mathf.Lerp(0f, 8f, s), Mathf.Lerp(0f, -3.5f, s));
                if (mapRig != null)
                    mapRig.transform.localPosition = Vector3.Lerp(crumpleTargetPos, windupPos, s);
                yield return null;
            }

            // Snap throw impulse (0.14s)
            ProceduralAudioManager.Instance?.PlayPaperToss(0.75f);
            t = 0f;
            while (t < 0.14f)
            {
                t += Time.deltaTime;
                float s = Smooth(t / 0.14f);
                camPivot.localRotation = Quaternion.Euler(Mathf.Lerp(8f, 18f, s), Mathf.Lerp(8f, -3f, s), Mathf.Lerp(-3.5f, 3.0f, s));
                if (mapRig != null)
                    mapRig.transform.localPosition = Vector3.Lerp(windupPos, releasePos, s);
                if (mapReadLight != null)
                    mapReadLight.intensity = Mathf.Lerp(0.058f, 0f, s);
                yield return null;
            }
            if (mapReadLight != null)
                Destroy(mapReadLight.gameObject);

            // Detach the 3D crumpled map into world space and simulate realistic ballistic throw + ground bounce!
            Transform thrownProp = null;
            if (crumpledMap != null)
            {
                crumpledMap.SetParent(null, true);
                crumpledMap.name = "Discarded_OldMap_Crumpled";
                crumpledMap.localScale = Vector3.one * 1.15f;
                thrownProp = crumpledMap;
            }
            if (mapRig != null)
                Destroy(mapRig);

            Vector3 throwDir = (camPivot.forward + Vector3.up * 0.22f).normalized;
            Vector3 vel = throwDir * 4.55f + camPivot.right * 0.12f;
            Vector3 spin = new Vector3(520f, 340f, 610f);
            bool bounced = false;
            bool landed = false;

            // ------------------------------------------------------------------
            // PHASE 5 (3.80 -> 5.15s): Watch crumpled map fly, bounce & settle on the dark trail
            // ------------------------------------------------------------------
            float dur5 = 1.35f;
            t = 0f;
            while (t < dur5)
            {
                float dt = Time.deltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / dur5);

                if (thrownProp != null && !landed)
                {
                    vel.y -= 13.5f * dt;
                    Vector3 cur = thrownProp.position;
                    Vector3 next = cur + vel * dt;

                    // Raycast downward cleanly ignoring player capsule so map lands accurately on Terrain / trail
                    var hits = Physics.RaycastAll(cur + Vector3.up * 0.35f, Vector3.down, 6.0f, ~0, QueryTriggerInteraction.Ignore);
                    float bestGroundY = float.NegativeInfinity;
                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (player != null && hits[h].transform.IsChildOf(player.transform))
                            continue;
                        if (hits[h].point.y > bestGroundY && hits[h].point.y <= cur.y + 0.30f)
                            bestGroundY = hits[h].point.y;
                    }

                    if (bestGroundY > float.NegativeInfinity)
                    {
                        float floorY = bestGroundY + 0.055f;
                        if (next.y <= floorY && vel.y < 0f)
                        {
                            next.y = floorY;
                            if (!bounced)
                            {
                                bounced = true;
                                vel.y = Mathf.Abs(vel.y) * 0.26f;
                                vel.x *= 0.40f;
                                vel.z *= 0.40f;
                                spin *= 0.45f;
                                ProceduralAudioManager.Instance?.PlayPaperRustle(0.45f, 0.78f);
                            }
                            else
                            {
                                vel = Vector3.zero;
                                spin = Vector3.zero;
                                landed = true;
                            }
                        }
                    }

                    thrownProp.position = next;
                    if (!landed)
                        thrownProp.Rotate(spin * dt, Space.World);
                }

                // Follow the thrown map smoothly down onto the dirt trail!
                float followPitch = u < 0.55f
                    ? Mathf.Lerp(18f, 22f, Smooth(u / 0.55f))
                    : Mathf.Lerp(22f, 16f, Smooth((u - 0.55f) / 0.45f));
                float followYaw = Mathf.Lerp(-3f, 0f, Smooth(u));
                float followRoll = Mathf.Lerp(3f, 0f, Smooth(u));
                camPivot.localRotation = Quaternion.Euler(followPitch, followYaw, followRoll);
                yield return null;
            }

            // ------------------------------------------------------------------
            // PHASE 6 (5.15 -> 5.90s): Level gaze smoothly back to horizon & unlock player!
            // ------------------------------------------------------------------
            Quaternion endStartRot = camPivot.localRotation;
            float dur6 = 0.75f;
            t = 0f;
            while (t < dur6)
            {
                t += Time.deltaTime;
                camPivot.localRotation = Quaternion.Slerp(endStartRot, Quaternion.identity, Smooth(t / dur6));
                yield return null;
            }
            camPivot.localRotation = Quaternion.identity;
            if (flashlight != null)
                flashlight.CutsceneIntensityScale = 1.0f;

            if (player != null)
                player.ControlsLocked = false;
            PlayerController.LockCursor(true);
        }

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }
    }
}
