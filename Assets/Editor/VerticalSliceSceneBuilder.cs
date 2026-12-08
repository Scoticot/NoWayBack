#if UNITY_EDITOR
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
    public static class VerticalSliceSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/VerticalSlice.unity";
        private const string ProfilePath = "Assets/Settings/VerticalSliceVolumeProfile.asset";

        [MenuItem("NoWayBack/Build Vertical Slice Greybox Scene")]
        public static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materials (URP Lit)
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material matGround = CreateMat(litShader, new Color(0.08f, 0.11f, 0.08f), 0.1f);
            Material matPath = CreateMat(litShader, new Color(0.16f, 0.14f, 0.11f), 0.05f);
            Material matTrunk = CreateMat(litShader, new Color(0.18f, 0.12f, 0.08f), 0.05f);
            Material matLeaves = CreateMat(litShader, new Color(0.06f, 0.15f, 0.08f), 0.05f);
            Material matDeadTree = CreateMat(litShader, new Color(0.11f, 0.05f, 0.05f), 0.05f);
            Material matWood = CreateMat(litShader, new Color(0.24f, 0.16f, 0.10f), 0.1f);
            Material matDoor = CreateMat(litShader, new Color(0.32f, 0.18f, 0.10f), 0.15f);
            Material matClue = CreateMat(litShader, new Color(0.75f, 0.65f, 0.30f), 0.3f, new Color(0.35f, 0.28f, 0.08f));
            Material matSpirit = CreateMat(litShader, new Color(0.05f, 0.05f, 0.07f), 0.0f, new Color(0.18f, 0.03f, 0.03f));
            Material matEyes = CreateMat(litShader, Color.white, 0f, new Color(2.5f, 2.2f, 1.3f));
            Material matBlurredFace = CreateMat(litShader, new Color(0.55f, 0.46f, 0.40f), 0f);
            Material matCoat = CreateMat(litShader, new Color(0.16f, 0.22f, 0.16f), 0.05f);
            Material matCorpse = CreateMat(litShader, new Color(0.26f, 0.22f, 0.20f), 0.05f);
            Material matNote = CreateMat(litShader, new Color(0.88f, 0.85f, 0.75f), 0.1f, new Color(0.15f, 0.14f, 0.1f));

            // Lighting & Atmosphere
            GameObject dirLightObj = new GameObject("Moonlight");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.45f, 0.52f, 0.72f);
            dirLight.intensity = 0.28f;
            dirLightObj.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            // Global URP Post-Processing Volume (properly attach sub-assets to profile)
            GameObject volObj = new GameObject("GlobalVolume");
            Volume vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null)
                AssetDatabase.DeleteAsset(ProfilePath);
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            EnsureDir(Path.GetDirectoryName(ProfilePath));
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var vig = profile.Add<Vignette>(true);
            vig.color.Override(Color.black);
            vig.intensity.Override(0.32f);
            vig.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vig, profile);
            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.08f);
            AssetDatabase.AddObjectToAsset(ca, profile);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.28f);
            AssetDatabase.AddObjectToAsset(grain, profile);
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // Managers
            GameObject managers = new GameObject("_Managers");
            var audioMgr = managers.AddComponent<ProceduralAudioManager>();
            var nbOpenClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Notebook_Open.mp3");
            if (nbOpenClip != null) audioMgr.SetNotebookOpenClip(nbOpenClip);
            SanityDirector sanityDirector = managers.AddComponent<SanityDirector>();
            NotebookUI notebookUI = managers.AddComponent<NotebookUI>();
            DialogueManager dialogueMgr = managers.AddComponent<DialogueManager>();
            SubtitleUI subtitleUI = managers.AddComponent<SubtitleUI>();

            // Ground & Forest Trail
            GameObject envRoot = new GameObject("Environment");
            GameObject ground = CreatePrim(PrimitiveType.Plane, "Ground", envRoot.transform, Vector3.zero, new Vector3(14f, 1f, 14f), matGround);
            // Trail leading North (Z: 0 -> 58)
            CreatePrim(PrimitiveType.Cube, "Trail_Main", envRoot.transform, new Vector3(0f, 0.02f, 28f), new Vector3(3.5f, 0.05f, 64f), matPath);
            // Branch to Cabin (East at Z=34)
            CreatePrim(PrimitiveType.Cube, "Trail_Cabin", envRoot.transform, new Vector3(7f, 0.02f, 34f), new Vector3(14f, 0.05f, 2.8f), matPath);

            // Living Forest
            GameObject livingForest = new GameObject("LivingForest");
            livingForest.transform.SetParent(envRoot.transform);
            var rng = new System.Random(1337);
            for (int i = 0; i < 65; i++)
            {
                float x = (float)(rng.NextDouble() * 84.0 - 42.0);
                float z = (float)(rng.NextDouble() * 88.0 - 12.0);
                // Keep trail, clearing, cabin, and ravine clear
                if (Mathf.Abs(x) < 4.5f && z > -6f && z < 65f) continue;
                if (x > 6f && x < 24f && z > 25f && z < 43f) continue;
                if (Mathf.Abs(x) < 10f && z > 48f && z < 64f) continue;
                CreateTree(livingForest.transform, new Vector3(x, 0f, z), matTrunk, matLeaves, false);
            }

            // 1. START: Forester NPC on Edge of Village (Z = 6)
            GameObject forester = new GameObject("Forester_NPC");
            forester.transform.position = new Vector3(2.4f, 0f, 6f);
            forester.transform.rotation = Quaternion.Euler(0f, -155f, 0f);
            CreatePrim(PrimitiveType.Capsule, "Body", forester.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.65f, 0.95f, 0.65f), matCoat);
            CreatePrim(PrimitiveType.Sphere, "BlurredHead", forester.transform, new Vector3(0f, 1.85f, 0f), new Vector3(0.42f, 0.48f, 0.42f), matBlurredFace);
            forester.AddComponent<ForesterNPC>();

            // 2. POINT 1: Watchtower & Carved Symbol Tree (Z = 20, X = -4)
            GameObject watchtower = new GameObject("Point1_Watchtower");
            watchtower.transform.position = new Vector3(-6.5f, 0f, 20f);
            CreatePrim(PrimitiveType.Cube, "Pillar1", watchtower.transform, new Vector3(-1.2f, 2.5f, -1.2f), new Vector3(0.25f, 5f, 0.25f), matWood);
            CreatePrim(PrimitiveType.Cube, "Pillar2", watchtower.transform, new Vector3(1.2f, 2.5f, -1.2f), new Vector3(0.25f, 5f, 0.25f), matWood);
            CreatePrim(PrimitiveType.Cube, "Pillar3", watchtower.transform, new Vector3(-1.2f, 2.5f, 1.2f), new Vector3(0.25f, 5f, 0.25f), matWood);
            CreatePrim(PrimitiveType.Cube, "Pillar4", watchtower.transform, new Vector3(1.2f, 2.5f, 1.2f), new Vector3(0.25f, 5f, 0.25f), matWood);
            CreatePrim(PrimitiveType.Cube, "Platform", watchtower.transform, new Vector3(0f, 5f, 0f), new Vector3(3.2f, 0.25f, 3.2f), matWood);

            GameObject clueTree = new GameObject("Clue1_SymbolTree");
            clueTree.transform.position = new Vector3(-3.4f, 0f, 20.5f);
            CreatePrim(PrimitiveType.Cylinder, "Trunk", clueTree.transform, new Vector3(0f, 2.5f, 0f), new Vector3(0.75f, 2.5f, 0.75f), matTrunk);
            CreatePrim(PrimitiveType.Cube, "CarvedSymbol_Amulet", clueTree.transform, new Vector3(0.4f, 1.5f, 0f), new Vector3(0.15f, 0.55f, 0.55f), matClue);
            var clue1 = clueTree.AddComponent<PhotoClueTarget>();
            clue1.Configure(
                "ФОТО 01 — ЗНАК У ВЫШКИ",
                "Вырезано ножом в спешке. Если здесь и правда секта — это мой главный кадр.",
                "ЗАПИСЬ 02 — ВЫШКА",
                "На дереве вырезан грубый знак, рядом висел странный оберег.\n" +
                "В момент щелчка затвора в глазах на секунду зарябило — будто вспышка дала красный засвет и чей-то свет в лицо. Надо меньше не спать.\n\n" +
                "<mark=#4CAF5055>Судя по карте Лесника, дальше по тропе на восток стоит его старый дом. Проверю, что внутри.</mark>",
                "Что это было за мерцание?.. Камера барахлит. Записал в блокнот [TAB].",
                true, false, 0.28f, null);

            // 3. POINT 2: Forester's Cabin with Door & Note (X = 14, Z = 34)
            GameObject cabin = new GameObject("Point2_ForesterCabin");
            cabin.transform.position = new Vector3(14f, 0f, 34f);
            CreatePrim(PrimitiveType.Cube, "Floor", cabin.transform, new Vector3(0f, 0.1f, 0f), new Vector3(7f, 0.2f, 7f), matWood);
            CreatePrim(PrimitiveType.Cube, "Roof", cabin.transform, new Vector3(0f, 3.5f, 0f), new Vector3(7.4f, 0.25f, 7.4f), matWood);
            CreatePrim(PrimitiveType.Cube, "WallBack", cabin.transform, new Vector3(3.4f, 1.8f, 0f), new Vector3(0.25f, 3.4f, 7f), matWood);
            CreatePrim(PrimitiveType.Cube, "WallNorth", cabin.transform, new Vector3(0f, 1.8f, 3.4f), new Vector3(7f, 3.4f, 0.25f), matWood);
            CreatePrim(PrimitiveType.Cube, "WallSouth", cabin.transform, new Vector3(0f, 1.8f, -3.4f), new Vector3(7f, 3.4f, 0.25f), matWood);
            // Front wall (West, facing trail) with doorway gap
            CreatePrim(PrimitiveType.Cube, "WallFrontLeft", cabin.transform, new Vector3(-3.4f, 1.8f, 2.2f), new Vector3(0.25f, 3.4f, 2.6f), matWood);
            CreatePrim(PrimitiveType.Cube, "WallFrontRight", cabin.transform, new Vector3(-3.4f, 1.8f, -2.2f), new Vector3(0.25f, 3.4f, 2.6f), matWood);
            CreatePrim(PrimitiveType.Cube, "WallFrontTop", cabin.transform, new Vector3(-3.4f, 3.0f, 0f), new Vector3(0.25f, 1.0f, 1.8f), matWood);

            // Cabin Hinged Door
            GameObject doorPivot = new GameObject("CabinDoorPivot");
            doorPivot.transform.SetParent(cabin.transform);
            doorPivot.transform.localPosition = new Vector3(-3.4f, 0.2f, -0.9f);
            GameObject doorMesh = CreatePrim(PrimitiveType.Cube, "CabinDoorMesh", doorPivot.transform, new Vector3(0f, 1.15f, 0.9f), new Vector3(0.14f, 2.3f, 1.75f), matDoor);
            var cabinDoor = doorMesh.AddComponent<DoorInteractable>();
            cabinDoor.Configure(doorPivot.transform, false);

            // Table + Note inside cabin
            CreatePrim(PrimitiveType.Cube, "Table", cabin.transform, new Vector3(1.2f, 0.55f, 0.5f), new Vector3(1.4f, 0.9f, 2.0f), matWood);
            GameObject noteObj = CreatePrim(PrimitiveType.Cube, "CabinNote", cabin.transform, new Vector3(1.0f, 1.04f, 0.5f), new Vector3(0.45f, 0.04f, 0.35f), matNote);
            var notePickup = noteObj.AddComponent<NotePickup>();
            notePickup.Configure(
                "ЗАПИСЬ 03 — ДОМ ЛЕСНИЧЕГО",
                "В доме бардак, будто хозяин уходил в панике. На столе нашёл лист:\n" +
                "«Он смотрит из-за сосен. Два холодных огня в тумане. Не гаси свет. ОВРАГ. СМОТРИ ВНИЗ.»\n" +
                "Но меня пробрал мороз от другого: я вгляделся в буквы. Чёрт возьми... Это мой почерк.\n\n" +
                "<mark=#4CAF5055>На обороте указан Овраг на севере, в конце главной тропы. Нужно дойти туда и закончить это.</mark>",
                0.55f);

            // Shadow Watcher with Two Glowing Eyes behind tree (appears after cabin)
            GameObject watcher = new GameObject("TreeShadowWatcher");
            watcher.transform.position = new Vector3(-5.5f, 0f, 43f);
            CreatePrim(PrimitiveType.Capsule, "ShadowBody", watcher.transform, new Vector3(0f, 1.6f, 0f), new Vector3(0.8f, 1.6f, 0.6f), matSpirit);
            CreatePrim(PrimitiveType.Sphere, "EyeLeft", watcher.transform, new Vector3(-0.16f, 2.55f, 0.32f), Vector3.one * 0.13f, matEyes);
            CreatePrim(PrimitiveType.Sphere, "EyeRight", watcher.transform, new Vector3(0.16f, 2.55f, 0.32f), Vector3.one * 0.13f, matEyes);
            watcher.AddComponent<TreeShadowWatcher>();

            // 4. POINT 3: Ravine Corpse + Hidden Child Spirit (Z = 56)
            GameObject ravine = new GameObject("Point3_RavineCorpse");
            ravine.transform.position = new Vector3(0f, 0f, 56f);
            CreatePrim(PrimitiveType.Capsule, "CorpseBody", ravine.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 1.0f, 0.5f), matCorpse)
                .transform.rotation = Quaternion.Euler(90f, 25f, 0f);

            // Hidden Spirit of Daughter (ONLY visible when aiming PhotoCamera)
            GameObject childSpirit = new GameObject("HiddenSpirit_Daughter");
            childSpirit.transform.SetParent(ravine.transform);
            childSpirit.transform.localPosition = new Vector3(0.85f, 0f, 0.55f);
            CreatePrim(PrimitiveType.Capsule, "ChildBody", childSpirit.transform, new Vector3(0f, 0.52f, 0f), new Vector3(0.42f, 0.52f, 0.42f), matSpirit);
            CreatePrim(PrimitiveType.Sphere, "ChildHead", childSpirit.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.32f, 0.34f, 0.32f), matSpirit);
            CreatePrim(PrimitiveType.Cube, "RibbonHint", childSpirit.transform, new Vector3(0f, 1.32f, -0.05f), new Vector3(0.28f, 0.1f, 0.12f), matNote);

            var clueRavine = ravine.AddComponent<PhotoClueTarget>();
            clueRavine.Configure(
                "ФОТО 02 — ОВРАГ (ПОРВАНО)",
                "Не надо было нажимать. Не надо было смотреть. Рядом с телом сидел ребёнок...",
                "", "", "",
                false, true, 1f, childSpirit);

            // 5. FINALE: Dead Trees Tunnel + Solitary Door (activates on Madness Event, Z = 58 -> 78)
            GameObject deadTunnel = new GameObject("DeadTreesTunnel_Finale");
            deadTunnel.transform.SetParent(envRoot.transform);
            for (int i = 0; i < 9; i++)
            {
                float z = 59f + i * 2.2f;
                CreateTree(deadTunnel.transform, new Vector3(-2.6f, 0f, z), matDeadTree, matDeadTree, true);
                CreateTree(deadTunnel.transform, new Vector3(2.6f, 0f, z), matDeadTree, matDeadTree, true);
                if (i % 3 == 1)
                {
                    // Watching child silhouettes peeking behind dead trees
                    GameObject sil = CreatePrim(PrimitiveType.Capsule, "WatchingChild_" + i, deadTunnel.transform, new Vector3(i % 2 == 0 ? -3.4f : 3.4f, 0.6f, z + 0.6f), new Vector3(0.38f, 0.6f, 0.38f), matSpirit);
                    CreatePrim(PrimitiveType.Sphere, "Head", sil.transform, new Vector3(0f, 1.25f, 0f), new Vector3(0.75f, 0.5f, 0.75f), matSpirit);
                }
            }
            // Solitary Final Door at Z = 79
            GameObject finalDoorFrame = new GameObject("FinalEndingDoor");
            finalDoorFrame.transform.SetParent(deadTunnel.transform);
            finalDoorFrame.transform.position = new Vector3(0f, 0f, 79f);
            CreatePrim(PrimitiveType.Cube, "FrameLeft", finalDoorFrame.transform, new Vector3(-0.95f, 1.3f, 0f), new Vector3(0.2f, 2.6f, 0.25f), matDeadTree);
            CreatePrim(PrimitiveType.Cube, "FrameRight", finalDoorFrame.transform, new Vector3(0.95f, 1.3f, 0f), new Vector3(0.2f, 2.6f, 0.25f), matDeadTree);
            CreatePrim(PrimitiveType.Cube, "FrameTop", finalDoorFrame.transform, new Vector3(0f, 2.6f, 0f), new Vector3(2.1f, 0.2f, 0.25f), matDeadTree);
            GameObject finalDoorMesh = CreatePrim(PrimitiveType.Cube, "DarknessDoor", finalDoorFrame.transform, new Vector3(0f, 1.25f, 0f), new Vector3(1.7f, 2.5f, 0.14f), matSpirit);
            var endDoorComp = finalDoorMesh.AddComponent<DoorInteractable>();
            endDoorComp.Configure(finalDoorMesh.transform, true);

            // PLAYER (First-Person, No Jump, Flashlight, Camera, Interaction)
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(0f, 0.1f, 0f);
            var cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var playerCtrl = playerObj.AddComponent<PlayerController>();
            var interactSys = playerObj.AddComponent<InteractionSystem>();
            var photoCam = playerObj.AddComponent<PhotoCameraController>();

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(playerObj.transform);
            camObj.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 90f;
            camObj.AddComponent<AudioListener>();
            var urpCam = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            GameObject flashObj = new GameObject("Flashlight");
            flashObj.transform.SetParent(camObj.transform);
            flashObj.transform.localPosition = new Vector3(0.22f, -0.18f, 0.2f);
            flashObj.AddComponent<Light>();
            flashObj.AddComponent<FlashlightController>();

            // EVENT SYSTEM (New Input System)
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            // UI CANVAS
            BuildUI(interactSys, subtitleUI, photoCam, notebookUI, dialogueMgr, sanityDirector, vol, dirLight, livingForest, deadTunnel, watcher);

            // Save Scene
            EnsureDir(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[NoWayBack] VerticalSlice Greybox scene built successfully at " + ScenePath);
        }

        private static void BuildUI(
            InteractionSystem interactSys,
            SubtitleUI subtitleUI,
            PhotoCameraController photoCam,
            NotebookUI notebookUI,
            DialogueManager dialogueMgr,
            SanityDirector sanityDirector,
            Volume vol,
            Light dirLight,
            GameObject livingForest,
            GameObject deadTunnel,
            GameObject watcher)
        {
            GameObject canvasObj = new GameObject("GameUI_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            canvasObj.AddComponent<GraphicRaycaster>();

            // Crosshair dot
            CreatePanel(canvasObj.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6), new Color(1, 1, 1, 0.7f));

            // Controls hint (top-left)
            var controlsHint = CreateText(canvasObj.transform, "ControlsHint",
                "WASD: Ходьба | Shift: Спринт | Ctrl: Присед | F: Фонарик | ПКМ/Q: Камера | ЛКМ: Фото | TAB: Блокнот | M: Карта | E: Взаимод.",
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -24), new Vector2(-32, 32), 14, TextAlignmentOptions.Left);
            controlsHint.color = new Color(0.85f, 0.85f, 0.85f, 0.7f);

            // Interaction Prompt (center-below)
            var promptTmp = CreateText(canvasObj.transform, "InteractPrompt", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(460, 36), 20, TextAlignmentOptions.Center);
            interactSys.SetPromptText(promptTmp);

            // Subtitles (bottom-center)
            var subTmp = CreateText(canvasObj.transform, "Subtitles", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 68), new Vector2(920, 70), 22, TextAlignmentOptions.Center);
            subtitleUI.SetTextComponent(subTmp);

            // Camera Viewfinder
            GameObject vf = CreatePanel(canvasObj.transform, "CameraViewfinder", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0.04f, 0f, 0.12f));
            CreatePanel(vf.transform, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(0, 48), new Color(0, 0, 0, 0.75f));
            CreatePanel(vf.transform, "BottomBar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 24), new Vector2(0, 48), new Color(0, 0, 0, 0.75f));
            CreateText(vf.transform, "RecLabel", "● REC   [ЛКМ — СДЕЛАТЬ СНИМОК]   [ПКМ/Q — УБРАТЬ]",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(700, 32), 18, TextAlignmentOptions.Center).color = new Color(0.95f, 0.25f, 0.25f);

            // Flash Overlay
            GameObject flashObj = CreatePanel(canvasObj.transform, "CameraFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0));
            Image flashImg = flashObj.GetComponent<Image>();
            flashImg.raycastTarget = false;

            // Glitch Accident Overlay (0.4s)
            GameObject glitchObj = CreatePanel(canvasObj.transform, "AccidentGlitchOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.35f, 0.02f, 0.02f, 0.92f));
            var glitchTmp = CreateText(glitchObj.transform, "GlitchLabel", "",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 120), 34, TextAlignmentOptions.Center);
            glitchTmp.color = Color.white;
            photoCam.SetUI(vf, flashImg, glitchObj, glitchTmp);

            // NOTEBOOK PANEL (3 Tabs: Notes, Photos, Kholat Map + Page Arrows)
            GameObject nbRoot = CreatePanel(canvasObj.transform, "NotebookPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 520), new Color(0.14f, 0.13f, 0.11f, 0.96f));
            Button tabNotes = CreateButton(nbRoot.transform, "Tab_Notes", "ЗАПИСИ", new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));
            Button tabPhotos = CreateButton(nbRoot.transform, "Tab_Photos", "ФОТОУЛИКИ", new Vector2(0, 1), new Vector2(0, 1), new Vector2(305, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));
            Button tabMap = CreateButton(nbRoot.transform, "Tab_Map", "КАРТА", new Vector2(0, 1), new Vector2(0, 1), new Vector2(500, -28), new Vector2(180, 38), new Color(0.24f, 0.22f, 0.18f));

            var nbHeader = CreateText(nbRoot.transform, "NbHeader", "БЛОКНОТ", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(700, 36), 24, TextAlignmentOptions.Left);
            var nbBody = CreateText(nbRoot.transform, "NbBody", "", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(700, 220), 19, TextAlignmentOptions.TopLeft);
            var nbPageNum = CreateText(nbRoot.transform, "NbPageNum", "", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(200, 30), 16, TextAlignmentOptions.Center);

            // Photo RawImage inside Notebook
            GameObject photoHolder = new GameObject("PhotoDisplay");
            photoHolder.transform.SetParent(nbRoot.transform, false);
            var photoRt = photoHolder.AddComponent<RectTransform>();
            photoRt.anchorMin = photoRt.anchorMax = new Vector2(0.5f, 0.5f);
            photoRt.anchoredPosition = new Vector2(0, -105);
            photoRt.sizeDelta = new Vector2(340, 190);
            RawImage photoRaw = photoHolder.AddComponent<RawImage>();

            GameObject tornObj = CreatePanel(photoHolder.transform, "TornOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.92f, 0.9f, 0.85f, 0.35f));
            CreateText(tornObj.transform, "TornText", "/// ФОТО ПОРВАНО ///", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320, 40), 22, TextAlignmentOptions.Center).color = new Color(0.75f, 0.05f, 0.05f);

            // Paper Map (Kholat style - no online player marker)
            GameObject mapRoot = CreatePanel(nbRoot.transform, "KholatPaperMap", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -68), new Vector2(640, 260), new Color(0.76f, 0.70f, 0.56f, 1f));
            var mapText = CreateText(mapRoot.transform, "MapDiagram",
                "                (O) ОВРАГ  [Север — конец тропы]\n" +
                "                      |\n" +
                "                      |----->  (O) ДОМ ЛЕСНИЧЕГО [Восток]\n" +
                "                      |\n" +
                "   (O) ВЫШКА ----+\n" +
                "                      |\n" +
                "                [x] ОПУШКА / ДЕРЕВНЯ (Старт)",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 230), 19, TextAlignmentOptions.Left);
            mapText.color = new Color(0.14f, 0.1f, 0.08f);

            // Page Turn Arrows (left & right edge)
            Button prevBtn = CreateButton(nbRoot.transform, "PrevPageBtn", "<", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(36, 70), new Color(0.28f, 0.25f, 0.2f));
            Button nextBtn = CreateButton(nbRoot.transform, "NextPageBtn", ">", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(36, 70), new Color(0.28f, 0.25f, 0.2f));

            notebookUI.BindUI(nbRoot, nbHeader, nbBody, nbPageNum, photoRaw, tornObj, mapRoot, tabNotes, tabPhotos, tabMap, prevBtn, nextBtn);

            // DIALOGUE PANEL (Mouthwashing style)
            GameObject dlgRoot = CreatePanel(canvasObj.transform, "DialoguePanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 140), new Vector2(880, 230), new Color(0.06f, 0.06f, 0.08f, 0.94f));
            var dlgSpeaker = CreateText(dlgRoot.transform, "Speaker", "ЛЕСНИК", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -26), new Vector2(-48, 30), 20, TextAlignmentOptions.Left);
            dlgSpeaker.color = new Color(0.85f, 0.72f, 0.42f);
            var dlgLine = CreateText(dlgRoot.transform, "Line", "", new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -84), new Vector2(-48, 90), 19, TextAlignmentOptions.TopLeft);
            Button c1 = CreateButton(dlgRoot.transform, "Choice1", "Вариант 1", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(820, 36), new Color(0.16f, 0.16f, 0.2f));
            Button c2 = CreateButton(dlgRoot.transform, "Choice2", "Вариант 2", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(820, 36), new Color(0.16f, 0.16f, 0.2f));
            dialogueMgr.BindUI(dlgRoot, dlgSpeaker, dlgLine, c1, c1.GetComponentInChildren<TextMeshProUGUI>(), c2, c2.GetComponentInChildren<TextMeshProUGUI>());

            // ENDING SCREEN (Black screen + Ambulance audio)
            GameObject endRoot = CreatePanel(canvasObj.transform, "EndingScreen", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
            var endTmp = CreateText(endRoot.transform, "EndingText", "", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 240), 34, TextAlignmentOptions.Center);
            endTmp.color = Color.white;

            sanityDirector.BindReferences(vol, dirLight, livingForest, deadTunnel, watcher, endRoot, endTmp);
        }

        private static Material CreateMat(Shader shader, Color color, float smoothness, Color? emission = null)
        {
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            return mat;
        }

        private static GameObject CreatePrim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            var r = obj.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return obj;
        }

        private static void CreateTree(Transform parent, Vector3 pos, Material trunkMat, Material leafMat, bool dead)
        {
            GameObject t = new GameObject(dead ? "DeadTree" : "Tree");
            t.transform.SetParent(parent, false);
            t.transform.position = pos;
            CreatePrim(PrimitiveType.Cylinder, "Trunk", t.transform, new Vector3(0f, 3.2f, 0f), new Vector3(0.45f, 3.2f, 0.45f), trunkMat);
            if (!dead)
            {
                CreatePrim(PrimitiveType.Sphere, "Crown1", t.transform, new Vector3(0f, 6.2f, 0f), new Vector3(2.8f, 3.4f, 2.8f), leafMat);
            }
            else
            {
                var b1 = CreatePrim(PrimitiveType.Cylinder, "DeadBranch1", t.transform, new Vector3(0.6f, 4.6f, 0f), new Vector3(0.14f, 1.3f, 0.14f), trunkMat);
                b1.transform.localRotation = Quaternion.Euler(0, 0, -45f);
                var b2 = CreatePrim(PrimitiveType.Cylinder, "DeadBranch2", t.transform, new Vector3(-0.6f, 5.1f, 0.2f), new Vector3(0.12f, 1.2f, 0.12f), trunkMat);
                b2.transform.localRotation = Quaternion.Euler(15f, 0, 50f);
            }
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = obj.AddComponent<Image>();
            img.color = color;
            return obj;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bgColor)
        {
            GameObject obj = CreatePanel(parent, name, anchorMin, anchorMax, pos, size, bgColor);
            Button btn = obj.AddComponent<Button>();
            var tmp = CreateText(obj.transform, "Label", label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 17, TextAlignmentOptions.Center);
            tmp.color = Color.white;
            return btn;
        }

        private static void EnsureDir(string dir)
        {
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
        }
    }
}
#endif
