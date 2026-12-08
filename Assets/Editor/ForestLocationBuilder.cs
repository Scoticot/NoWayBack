#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;
using NoWayBack;

namespace NoWayBack.Editor
{
    public static class ForestLocationBuilder
    {
        private const string ScenePath = "Assets/Scenes/ForestLocation.unity";
        private const string TreesFolder = "Assets/Models/Forest/Trees";
        private const string TexFolder = "Assets/Models/Forest/Trees/Textures";
        private const string MatFolder = "Assets/Models/Forest/Trees/Materials";
        private const string TerrainFolder = "Assets/Models/Forest/TerrainData";

        [MenuItem("NoWayBack/Build Forest Location Scene (New Trees + Terrain)")]
        public static void BuildForestLocation()
        {
            EnsureDir(MatFolder);
            EnsureDir(TerrainFolder);

            // 1. Configure imported textures (alpha transparency + retro filter)
            Texture2D texBark = ConfigTex($"{TexFolder}/FTF_Bark.png", false, FilterMode.Point);
            Texture2D texConifer = ConfigTex($"{TexFolder}/FTF_ConiferBranch.png", true, FilterMode.Bilinear);
            Texture2D texBroad = ConfigTex($"{TexFolder}/FTF_BroadleafBranch.png", true, FilterMode.Bilinear);
            Texture2D texFloor = ConfigTex($"{TexFolder}/FTF_ForestFloor.png", false, FilterMode.Point);
            Texture2D texTrail = ConfigTex($"{TexFolder}/FTF_DirtTrail.png", false, FilterMode.Point);
            Texture2D texGrass = ConfigTex($"{TexFolder}/FTF_TallGrass.png", true, FilterMode.Bilinear);

            // 2. Create proper URP Lit materials (Alpha Clip + Double-Sided for foliage & grass!)
            Material matBarkPine = CreateOrUpdateUrpMat($"{MatFolder}/URP_Bark_Pine.mat", texBark, new Color(1.0f, 0.96f, 0.92f), false, false, 0.06f);
            Material matBarkDark = CreateOrUpdateUrpMat($"{MatFolder}/URP_Bark_Dark.mat", texBark, new Color(0.75f, 0.72f, 0.70f), false, false, 0.05f);
            Material matBarkDead = CreateOrUpdateUrpMat($"{MatFolder}/URP_Bark_Dead.mat", texBark, new Color(0.88f, 0.76f, 0.72f), false, false, 0.05f);
            Material matConiferPine = CreateOrUpdateUrpMat($"{MatFolder}/URP_Conifer_Pine.mat", texConifer, Color.white, true, true, 0.08f);
            Material matConiferSpruce = CreateOrUpdateUrpMat($"{MatFolder}/URP_Conifer_Spruce.mat", texConifer, new Color(0.82f, 0.96f, 0.94f), true, true, 0.08f);
            Material matBroadleaf = CreateOrUpdateUrpMat($"{MatFolder}/URP_Broadleaf.mat", texBroad, new Color(1.0f, 1.0f, 0.92f), true, true, 0.08f);
            Material matGrass = CreateOrUpdateUrpMat($"{MatFolder}/URP_TallGrass.mat", texGrass, new Color(0.95f, 0.95f, 0.88f), true, true, 0.05f);

            // 3. Create new clean scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Deep dark night sky with stars + cold night fog
            Color nightFog = new Color(0.018f, 0.026f, 0.045f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = nightFog;
            RenderSettings.fogDensity = 0.028f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.045f, 0.06f, 0.095f);

            // Assign custom Starry Night Skybox material
            Shader skyShader = Shader.Find("NoWayBack/NightSkyStars");
            if (skyShader != null)
            {
                string skyMatPath = $"{MatFolder}/URP_NightSkyStars.mat";
                Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
                if (skyMat == null)
                {
                    skyMat = new Material(skyShader);
                    AssetDatabase.CreateAsset(skyMat, skyMatPath);
                }
                else
                {
                    skyMat.shader = skyShader;
                }
                EditorUtility.SetDirty(skyMat);
                RenderSettings.skybox = skyMat;
            }

            GameObject moonObj = new GameObject("Moonlight");
            Light moon = moonObj.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.45f, 0.56f, 0.82f);
            moon.intensity = 0.24f;
            moon.shadows = LightShadows.Soft;
            moonObj.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            // Post-Processing Volume (subtle film grain + vignette like Fears to Fathom / Mouthwashing)
            GameObject volObj = new GameObject("GlobalVolume");
            Volume vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            string volPath = $"{TerrainFolder}/ForestLocationVolume.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(volPath) != null)
                AssetDatabase.DeleteAsset(volPath);
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, volPath);
            var vig = profile.Add<Vignette>(true);
            vig.color.Override(new Color(0.02f, 0.03f, 0.06f));
            vig.intensity.Override(0.36f);
            vig.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vig, profile);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.32f);
            AssetDatabase.AddObjectToAsset(grain, profile);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // 4. Build Terrain (160x160m) with gentle hills far from trail + wide smooth shoulders along trail
            float size = 160f;
            float maxHeight = 10f;
            Terrain terrain = CreateForestTerrain(size, maxHeight, texFloor, texTrail);

            // 5. Load all 25 tree FBX assets and scatter them naturally across the Terrain
            var livingTrees = new List<GameObject>();
            var smallTrees = new List<GameObject>();
            var deadTrees = new List<GameObject>();

            string[] species = { "PineClassic", "SpruceDense", "PineGnarled", "BroadleafForest", "DeadSnag" };
            string[] sizes = { "XS", "S", "M", "L", "XL" };

            foreach (string sp in species)
            {
                foreach (string sz in sizes)
                {
                    string fbxPath = $"{TreesFolder}/Tree_{sp}_{sz}.fbx";
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    if (prefab == null) continue;

                    if (sp == "DeadSnag")
                        deadTrees.Add(prefab);
                    else if (sz == "XS" || sz == "S")
                        smallTrees.Add(prefab);
                    else
                        livingTrees.Add(prefab);
                }
            }

            GameObject treesRoot = new GameObject("Forest_Trees");
            var rng = new System.Random(2026);
            int placed = 0;

            // Place ~145 varied trees following terrain elevation & keeping the winding trail clear!
            for (int attempt = 0; attempt < 420 && placed < 145; attempt++)
            {
                float wx = (float)(rng.NextDouble() * 140.0 - 70.0);
                float wz = (float)(rng.NextDouble() * 140.0 - 70.0);
                float distToTrail = DistanceToWindingTrail(wx, wz);

                // Keep main walking trail & starting clearing open
                if (distToTrail < 3.4f) continue;
                if (Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, -52f)) < 7f) continue;

                // Pick species/size by distance from trail & zone (younger trees near trail, giant L/XL deeper, dead near north ravine)
                GameObject chosen;
                if (wz > 34f && deadTrees.Count > 0 && rng.NextDouble() < 0.45)
                    chosen = deadTrees[rng.Next(deadTrees.Count)];
                else if (distToTrail < 7.5f && smallTrees.Count > 0 && rng.NextDouble() < 0.55)
                    chosen = smallTrees[rng.Next(smallTrees.Count)];
                else if (livingTrees.Count > 0)
                    chosen = livingTrees[rng.Next(livingTrees.Count)];
                else
                    continue;

                float wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y - 0.15f;
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(chosen);
                inst.transform.SetParent(treesRoot.transform);
                inst.transform.position = new Vector3(wx, wy, wz);
                inst.transform.rotation = Quaternion.Euler(
                    (float)(rng.NextDouble() * 3.0 - 1.5),
                    (float)(rng.NextDouble() * 360.0),
                    (float)(rng.NextDouble() * 3.0 - 1.5));
                float uniformVar = (float)(0.88 + rng.NextDouble() * 0.24);
                inst.transform.localScale = Vector3.one * uniformVar;

                // Assign clean URP double-sided materials
                AssignTreeMaterials(inst, chosen.name, matBarkPine, matBarkDark, matBarkDead, matConiferPine, matConiferSpruce, matBroadleaf);

                // Add trunk capsule collider so player can't walk through trees
                var cap = inst.AddComponent<CapsuleCollider>();
                cap.radius = 0.28f;
                cap.height = 5.0f;
                cap.center = new Vector3(0f, 2.5f, 0f);

                placed++;
            }

            // 6. Generate Lush Tall Grass Mesh along trail edges & forest floor (Fears to Fathom look!)
            BuildGrassFieldMesh(terrain, matGrass, rng);

            // 7. Full Player + Managers + UI (Walk, Sprint, Crouch, Flashlight, PhotoCamera, Notebook+Map, Subtitles)
            GameObject managers = new GameObject("_Managers");
            var audioMgr = managers.AddComponent<ProceduralAudioManager>();
            var nbOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Notebook_Open.mp3");
            if (nbOpenClip != null) audioMgr.SetNotebookOpenClip(nbOpenClip);
            var stepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Footsteps_Trail.mp3");
            if (stepClip != null) audioMgr.SetFootstepClip(stepClip);
            var shutterClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Camera_Shutter.mp3");
            if (shutterClip != null) audioMgr.SetCameraShutterClip(shutterClip);
            NotebookUI notebookUI = managers.AddComponent<NotebookUI>();
            SubtitleUI subtitleUI = managers.AddComponent<SubtitleUI>();
            DialogueManager dialogueMgr = managers.AddComponent<DialogueManager>();

            float startZ = -52f;
            float startX = MainTrailCenterX(startZ);
            float nextX = MainTrailCenterX(startZ + 6f);
            float startY = terrain.SampleHeight(new Vector3(startX, 0f, startZ)) + terrain.transform.position.y + 0.15f;

            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(startX, startY, startZ);
            Vector3 lookDir = new Vector3(nextX - startX, 0f, 6f).normalized;
            playerObj.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);

            var cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;

            playerObj.AddComponent<PlayerController>();
            var interactSys = playerObj.AddComponent<InteractionSystem>();
            var photoCam = playerObj.AddComponent<PhotoCameraController>();

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(playerObj.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 160f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = nightFog;
            camObj.AddComponent<AudioListener>();
            var urpCam = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            GameObject flashObj = new GameObject("Flashlight");
            flashObj.transform.SetParent(camObj.transform, false);
            flashObj.transform.localPosition = new Vector3(0.22f, -0.18f, 0.2f);
            Light spot = flashObj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 38f;
            spot.spotAngle = 58f;
            spot.innerSpotAngle = 28f;
            spot.intensity = 16.0f;
            spot.shadows = LightShadows.Soft;
            flashObj.AddComponent<FlashlightController>();

            // EventSystem (New Input System) + Full HUD/Notebook/Camera UI
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
            BuildLocationUI(interactSys, subtitleUI, photoCam, notebookUI, dialogueMgr);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[NoWayBack] ForestLocation built! Placed {placed} trees + full Player on trail + tall grass at {ScenePath}");
        }

        private static void BuildLocationUI(
            InteractionSystem interactSys,
            SubtitleUI subtitleUI,
            PhotoCameraController photoCam,
            NotebookUI notebookUI,
            DialogueManager dialogueMgr)
        {
            GameObject canvasObj = new GameObject("GameUI_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            canvasObj.AddComponent<GraphicRaycaster>();

            var hint = CreateUIText(canvasObj.transform, "ControlsHint",
                "WASD: Ходьба | Shift: Спринт | Ctrl: Присед | F: Фонарик | ПКМ/Q: Камера | ЛКМ: Фото | TAB: Блокнот | M: Карта | E: Взаимод.",
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -24), new Vector2(-32, 32), 14, TextAlignmentOptions.Left);
            hint.color = new Color(0.85f, 0.85f, 0.85f, 0.7f);

            var promptTmp = CreateUIText(canvasObj.transform, "InteractPrompt", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(460, 36), 20, TextAlignmentOptions.Center);
            interactSys.SetPromptText(promptTmp);

            var subTmp = CreateUIText(canvasObj.transform, "Subtitles", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 68), new Vector2(920, 70), 22, TextAlignmentOptions.Center);
            subtitleUI.SetTextComponent(subTmp);

            // Camera Viewfinder & Flash
            GameObject vf = CreateUIPanel(canvasObj.transform, "CameraViewfinder", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0.04f, 0f, 0.12f));
            CreateUIPanel(vf.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(0, 48), new Color(0, 0, 0, 0.75f));
            CreateUIPanel(vf.transform, "BottomBar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 24), new Vector2(0, 48), new Color(0, 0, 0, 0.75f));
            CreateUIText(vf.transform, "RecLabel", "● REC   [ЛКМ — СДЕЛАТЬ СНИМОК]   [ПКМ/Q — УБРАТЬ]",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(700, 32), 18, TextAlignmentOptions.Center).color = new Color(0.95f, 0.25f, 0.25f);

            GameObject flashObj = CreateUIPanel(canvasObj.transform, "CameraFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0));
            Image flashImg = flashObj.GetComponent<Image>();
            flashImg.raycastTarget = false;

            GameObject glitchObj = CreateUIPanel(canvasObj.transform, "AccidentGlitchOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.35f, 0.02f, 0.02f, 0.92f));
            var glitchTmp = CreateUIText(glitchObj.transform, "GlitchLabel", "", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 120), 34, TextAlignmentOptions.Center);
            photoCam.SetUI(vf, flashImg, glitchObj, glitchTmp);

            // Notebook + Map
            GameObject nbRoot = CreateUIPanel(canvasObj.transform, "NotebookPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 520), new Color(0.14f, 0.13f, 0.11f, 0.96f));
            Button tabNotes = CreateUIButton(nbRoot.transform, "Tab_Notes", "ЗАПИСИ", new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));
            Button tabPhotos = CreateUIButton(nbRoot.transform, "Tab_Photos", "ФОТОУЛИКИ", new Vector2(0, 1), new Vector2(0, 1), new Vector2(305, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));
            Button tabMap = CreateUIButton(nbRoot.transform, "Tab_Map", "КАРТА", new Vector2(0, 1), new Vector2(0, 1), new Vector2(500, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));
            var nbHeader = CreateUIText(nbRoot.transform, "NbHeader", "БЛОКНОТ", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(700, 36), 24, TextAlignmentOptions.Left);
            var nbBody = CreateUIText(nbRoot.transform, "NbBody", "", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(700, 220), 19, TextAlignmentOptions.TopLeft);
            var nbPageNum = CreateUIText(nbRoot.transform, "NbPageNum", "", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(200, 30), 16, TextAlignmentOptions.Center);

            GameObject photoHolder = new GameObject("PhotoDisplay");
            photoHolder.transform.SetParent(nbRoot.transform, false);
            var photoRt = photoHolder.AddComponent<RectTransform>();
            photoRt.anchorMin = photoRt.anchorMax = new Vector2(0.5f, 0.5f);
            photoRt.anchoredPosition = new Vector2(0, -105);
            photoRt.sizeDelta = new Vector2(340, 190);
            RawImage photoRaw = photoHolder.AddComponent<RawImage>();
            GameObject tornObj = CreateUIPanel(photoHolder.transform, "TornOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.92f, 0.9f, 0.85f, 0.35f));

            GameObject mapRoot = CreateUIPanel(nbRoot.transform, "KholatPaperMap", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -68), new Vector2(640, 260), new Color(0.76f, 0.70f, 0.56f, 1f));
            var mapText = CreateUIText(mapRoot.transform, "MapDiagram",
                "                (O) ОВРАГ  [Север — конец тропы]\n                      |\n                      |----->  (O) ДОМ ЛЕСНИЧЕГО [Восток]\n                      |\n   (O) ВЫШКА ----+\n                      |\n                [x] ОПУШКА / ДЕРЕВНЯ (Старт)",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 230), 19, TextAlignmentOptions.Left);
            mapText.color = new Color(0.14f, 0.1f, 0.08f);

            Button prevBtn = CreateUIButton(nbRoot.transform, "PrevPageBtn", "<", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(36, 70), new Color(0.28f, 0.25f, 0.2f));
            Button nextBtn = CreateUIButton(nbRoot.transform, "NextPageBtn", ">", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(36, 70), new Color(0.28f, 0.25f, 0.2f));

            notebookUI.BindUI(nbRoot, nbHeader, nbBody, nbPageNum, photoRaw, tornObj, mapRoot, tabNotes, tabPhotos, tabMap, prevBtn, nextBtn);
            notebookUI.GiveMap(); // Map available immediately for exploring the forest location

            GameObject dlgRoot = CreateUIPanel(canvasObj.transform, "DialoguePanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 140), new Vector2(880, 230), new Color(0.06f, 0.06f, 0.08f, 0.94f));
            var dlgSpeaker = CreateUIText(dlgRoot.transform, "Speaker", "", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -26), new Vector2(-48, 30), 20, TextAlignmentOptions.Left);
            var dlgLine = CreateUIText(dlgRoot.transform, "Line", "", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -84), new Vector2(-48, 90), 19, TextAlignmentOptions.TopLeft);
            Button c1 = CreateUIButton(dlgRoot.transform, "Choice1", "", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(820, 36), new Color(0.16f, 0.16f, 0.2f));
            Button c2 = CreateUIButton(dlgRoot.transform, "Choice2", "", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(820, 36), new Color(0.16f, 0.16f, 0.2f));
            dialogueMgr.BindUI(dlgRoot, dlgSpeaker, dlgLine, c1, c1.GetComponentInChildren<TextMeshProUGUI>(), c2, c2.GetComponentInChildren<TextMeshProUGUI>());
        }

        private static GameObject CreateUIPanel(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color col)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            obj.AddComponent<Image>().color = col;
            return obj;
        }

        private static TextMeshProUGUI CreateUIText(Transform parent, string name, string text, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text; tmp.fontSize = fontSize; tmp.alignment = align; tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateUIButton(Transform parent, string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color bg)
        {
            GameObject obj = CreateUIPanel(parent, name, aMin, aMax, pos, size, bg);
            Button btn = obj.AddComponent<Button>();
            CreateUIText(obj.transform, "Label", label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17, TextAlignmentOptions.Center);
            return btn;
        }

        /// <summary>
        /// Winding main forest trail X(z) + side branch east around z=6..14
        /// </summary>
        private static float MainTrailCenterX(float z)
        {
            return Mathf.Sin(z * 0.048f) * 6.5f + Mathf.Cos(z * 0.022f) * 3.0f;
        }

        private static float DistanceToWindingTrail(float wx, float wz)
        {
            float dMain = Mathf.Abs(wx - MainTrailCenterX(wz));
            // Side branch heading East from z = 8 toward x = +38
            float dBranch = 999f;
            if (wx > MainTrailCenterX(8f) - 1f && wx < 42f)
            {
                float branchZ = 8f + Mathf.Sin((wx - 5f) * 0.12f) * 3.2f;
                dBranch = Mathf.Abs(wz - branchZ);
            }
            return Mathf.Min(dMain, dBranch);
        }

        private static Terrain CreateForestTerrain(float size, float maxHeight, Texture2D floorTex, Texture2D trailTex)
        {
            string tdPath = $"{TerrainFolder}/ForestTerrainData.asset";
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath) != null)
                AssetDatabase.DeleteAsset(tdPath);

            TerrainData td = new TerrainData();
            int hmRes = 257;
            td.heightmapResolution = hmRes;
            td.size = new Vector3(size, maxHeight, size);
            // IMPORTANT: Save TerrainData as an asset BEFORE setting layers & alphamaps so trail weights persist!
            AssetDatabase.CreateAsset(td, tdPath);

            float[,] heights = new float[hmRes, hmRes];
            for (int y = 0; y < hmRes; y++)
            {
                float wz = (y / (float)(hmRes - 1) - 0.5f) * size;
                for (int x = 0; x < hmRes; x++)
                {
                    float wx = (x / (float)(hmRes - 1) - 0.5f) * size;

                    // Gentle rolling hills away from trail (reduced bumpy high-frequency noise)
                    float h = Mathf.PerlinNoise((wx + 120f) * 0.018f, (wz + 120f) * 0.018f) * 0.34f
                            + Mathf.PerlinNoise((wx + 310f) * 0.045f, (wz + 310f) * 0.045f) * 0.04f;

                    // Rise gently toward outer forest boundaries
                    float edge = Mathf.Clamp01((Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz)) - 46f) / 34f);
                    h += edge * edge * 0.34f;

                    // Subtle dip for north ravine area (z > 44)
                    float ravineDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(MainTrailCenterX(50f), 50f));
                    if (ravineDist < 16f)
                        h -= (1f - ravineDist / 16f) * 0.10f;

                    // Wide, smooth flat shoulder around trails (6m flat + 16m gentle SmoothStep blend into hills)
                    float dTrail = DistanceToWindingTrail(wx, wz);
                    float t = Mathf.Clamp01((dTrail - 6.0f) / 16.0f);
                    float smoothBlend = t * t * (3f - 2f * t);
                    float smoothTrailH = 0.22f + Mathf.PerlinNoise(wx * 0.006f + 10f, wz * 0.006f + 10f) * 0.03f;
                    h = Mathf.Lerp(smoothTrailH, h, smoothBlend);

                    heights[y, x] = Mathf.Clamp01(h);
                }
            }
            td.SetHeights(0, 0, heights);

            // Terrain Layers (Grass Forest Floor + Dirt Trail)
            TerrainLayer layerFloor = CreateTerrainLayer($"{TerrainFolder}/Layer_ForestFloor.terrainlayer", floorTex, new Vector2(6f, 6f));
            TerrainLayer layerTrail = CreateTerrainLayer($"{TerrainFolder}/Layer_DirtTrail.terrainlayer", trailTex, new Vector2(4.5f, 4.5f));
            td.terrainLayers = new[] { layerFloor, layerTrail };

            // Splatmap painting: organic fuzzy dirt trail cutting through dark mossy grass
            int alphaRes = 256;
            td.alphamapResolution = alphaRes;
            float[,,] splat = new float[alphaRes, alphaRes, 2];
            for (int y = 0; y < alphaRes; y++)
            {
                float wz = (y / (float)(alphaRes - 1) - 0.5f) * size;
                for (int x = 0; x < alphaRes; x++)
                {
                    float wx = (x / (float)(alphaRes - 1) - 0.5f) * size;
                    float dTrail = DistanceToWindingTrail(wx, wz);
                    float edgeNoise = (Mathf.PerlinNoise(wx * 0.35f + 50f, wz * 0.35f + 50f) - 0.5f) * 1.45f;
                    float dirtWeight = 1f - Mathf.Clamp01((dTrail + edgeNoise - 1.35f) / 1.55f);
                    splat[y, x, 0] = 1f - dirtWeight;
                    splat[y, x, 1] = dirtWeight;
                }
            }
            td.SetAlphamaps(0, 0, splat);
            EditorUtility.SetDirty(td);
            AssetDatabase.SaveAssets();

            GameObject terrainObj = Terrain.CreateTerrainGameObject(td);
            terrainObj.name = "ForestTerrain";
            terrainObj.transform.position = new Vector3(-size * 0.5f, 0f, -size * 0.5f);
            return terrainObj.GetComponent<Terrain>();
        }

        private static TerrainLayer CreateTerrainLayer(string path, Texture2D diffuse, Vector2 tileSize)
        {
            if (AssetDatabase.LoadAssetAtPath<TerrainLayer>(path) != null)
                AssetDatabase.DeleteAsset(path);
            TerrainLayer layer = new TerrainLayer();
            layer.diffuseTexture = diffuse;
            layer.tileSize = tileSize;
            layer.smoothness = 0.05f;
            layer.metallic = 0f;
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        private static void BuildGrassFieldMesh(Terrain terrain, Material matGrass, System.Random rng)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            int tufts = 1400;
            for (int i = 0; i < tufts; i++)
            {
                // Concentrate tufts densely near trail borders (3m..24m) and across forest floor
                float wz = (float)(rng.NextDouble() * 124.0 - 62.0);
                float trailX = MainTrailCenterX(wz);
                float wx = (i < 900)
                    ? trailX + (rng.NextDouble() < 0.5 ? -1f : 1f) * (float)(2.1 + rng.NextDouble() * 14.0)
                    : (float)(rng.NextDouble() * 124.0 - 62.0);

                if (DistanceToWindingTrail(wx, wz) < 1.95f) continue;

                float wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrain.transform.position.y - 0.05f;
                float w = (float)(0.85 + rng.NextDouble() * 0.75);
                float h = (float)(0.65 + rng.NextDouble() * 0.65);
                float yaw0 = (float)(rng.NextDouble() * Mathf.PI);

                // 2 crossed quads per grass clump (classic PS1 / FTF lush tall grass!)
                for (int q = 0; q < 2; q++)
                {
                    float ang = yaw0 + q * (Mathf.PI * 0.5f);
                    Vector3 right = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (w * 0.5f);
                    Vector3 basePos = new Vector3(wx, wy, wz);

                    int bi = verts.Count;
                    verts.Add(basePos - right);
                    verts.Add(basePos + right);
                    verts.Add(basePos + right + Vector3.up * h);
                    verts.Add(basePos - right + Vector3.up * h);

                    uvs.Add(new Vector2(0, 0));
                    uvs.Add(new Vector2(1, 0));
                    uvs.Add(new Vector2(1, 1));
                    uvs.Add(new Vector2(0, 1));

                    norms.Add(Vector3.up);
                    norms.Add(Vector3.up);
                    norms.Add(Vector3.up);
                    norms.Add(Vector3.up);

                    tris.Add(bi); tris.Add(bi + 2); tris.Add(bi + 1);
                    tris.Add(bi); tris.Add(bi + 3); tris.Add(bi + 2);
                }
            }

            Mesh grassMesh = new Mesh();
            grassMesh.indexFormat = IndexFormat.UInt32;
            grassMesh.SetVertices(verts);
            grassMesh.SetUVs(0, uvs);
            grassMesh.SetNormals(norms);
            grassMesh.SetTriangles(tris, 0);
            grassMesh.RecalculateBounds();

            string meshPath = $"{TerrainFolder}/ForestTallGrassMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(grassMesh, meshPath);

            GameObject grassObj = new GameObject("Forest_TallGrass");
            var mf = grassObj.AddComponent<MeshFilter>();
            mf.sharedMesh = grassMesh;
            var mr = grassObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = matGrass;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AssignTreeMaterials(
            GameObject inst, string name,
            Material barkPine, Material barkDark, Material barkDead,
            Material coniferPine, Material coniferSpruce, Material broadleaf)
        {
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (name.Contains("DeadSnag"))
                    {
                        mats[i] = barkDead;
                    }
                    else if (name.Contains("Broadleaf"))
                    {
                        mats[i] = (i == 0) ? barkDark : broadleaf;
                    }
                    else if (name.Contains("SpruceDense"))
                    {
                        mats[i] = (i == 0) ? barkDark : coniferSpruce;
                    }
                    else // PineClassic / PineGnarled
                    {
                        mats[i] = (i == 0) ? barkPine : coniferPine;
                    }
                }
                mr.sharedMaterials = mats;
            }
        }

        private static Texture2D ConfigTex(string path, bool alphaTransparency, FilterMode filter)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.alphaIsTransparency = alphaTransparency;
                ti.filterMode = filter;
                ti.mipmapEnabled = true;
                ti.wrapMode = alphaTransparency ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateOrUpdateUrpMat(string path, Texture2D mainTex, Color tint, bool alphaClip, bool doubleSided, float smoothness)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetTexture("_BaseMap", mainTex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_SpecularHighlights", 0f);

            if (alphaClip)
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.36f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (doubleSided)
            {
                mat.SetFloat("_Cull", 0f); // Render both sides of foliage & grass cards!
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
#endif
