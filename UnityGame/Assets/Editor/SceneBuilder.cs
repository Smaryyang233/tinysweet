using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TinySweet.UnityGame.Editor
{
    /// <summary>
    /// Reproducibly builds the v0.6 realistic post-apocalyptic Unity 6 world:
    /// - Weathered PBR textures & URP Lit materials
    /// - WastelandProfile VolumeProfile (ACES + ColorAdjustments + Vignette + subtle Bloom) & SSAO
    /// - Survivor_Humanoid.controller Animator
    /// - Master open-world scene (WorldMap_Master.unity, index 0)
    /// - Detailed additive sub-scene Settlement_00_Shelter07.unity (index 1) with named ModelSlots
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string StartupScenePath = WorldMapCatalog.MasterScenePath;
        public const string Shelter07ScenePath = WorldMapCatalog.Shelter07ScenePath;
        public const string WastelandProfilePath = "Assets/Settings/WastelandProfile.asset";
        public const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";

        [MenuItem("TinySweet/Rebuild Realistic World (v0.6)")]
        [MenuItem("Tools/TinySweet/Rebuild Startup Scene")]
        public static void BuildAndSaveStartupScene()
        {
            try
            {
                BuildWorldInternal();
                Debug.Log($"TinySweet SceneBuilder PASS: built {StartupScenePath} (index 0) and {Shelter07ScenePath} (index 1)");
            }
            catch (Exception ex)
            {
                Debug.LogError($"TinySweet SceneBuilder FAIL: {ex}");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
                else
                {
                    throw;
                }
            }
        }

        private static void BuildWorldInternal()
        {
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Scenes/Settlements");
            EnsureFolder("Assets/Settings");

            // 1. Procedural weathered PBR textures & URP Lit materials
            WastelandTextureGenerator.MaterialSet mats = WastelandTextureGenerator.GenerateAll();

            // 2. Humanoid Animator Controller & clips
            AnimatorController survivorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorBuilder.ControllerPath)
                ?? AnimatorBuilder.BuildSurvivorController();

            // 3. Wasteland post-processing VolumeProfile + active SSAO on PC_Renderer
            VolumeProfile wastelandProfile = CreateOrUpdateWastelandProfile();
            ConfigurePcRendererSsao();

            // 4. Build detailed Settlement 00 sub-scene (Settlement_00_Shelter07.unity)
            BuildShelter07SubScene(mats);

            // 5. Build Master scene (WorldMap_Master.unity)
            BuildMasterScene(mats, wastelandProfile, survivorController);

            // 6. Register WorldMap_Master (0) and Settlement_00_Shelter07 (1) in EditorBuildSettings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(StartupScenePath, true),
                new EditorBuildSettingsScene(Shelter07ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static T GetOrAddVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing) && existing != null)
            {
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(existing)))
                {
                    AssetDatabase.AddObjectToAsset(existing, profile);
                }
                return existing;
            }

            T component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static VolumeProfile CreateOrUpdateWastelandProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(WastelandProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, WastelandProfilePath);
            }
            else
            {
                // Prune any null component entries left from prior runs
                profile.components.RemoveAll(c => c == null);
            }

            // Tonemapping: ACES Filmic
            Tonemapping tonemapping = GetOrAddVolumeComponent<Tonemapping>(profile);
            tonemapping.active = true;
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;
            EditorUtility.SetDirty(tonemapping);

            // ColorAdjustments: muted overcast post-apocalyptic cinematic grade
            ColorAdjustments colorAdj = GetOrAddVolumeComponent<ColorAdjustments>(profile);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.80f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 16.0f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -6f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = new Color(0.95f, 0.96f, 0.98f, 1f);
            EditorUtility.SetDirty(colorAdj);

            // Vignette: subtle grounding edge darkening
            Vignette vignette = GetOrAddVolumeComponent<Vignette>(profile);
            vignette.active = true;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.04f, 0.04f, 0.05f, 1f);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.32f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;
            EditorUtility.SetDirty(vignette);

            // Bloom: subtle thresholded glow for practical tungsten lamps only
            Bloom bloom = GetOrAddVolumeComponent<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.15f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.18f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.55f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;
            EditorUtility.SetDirty(bloom);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void ConfigurePcRendererSsao()
        {
            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendererPath);
            if (rendererData == null)
            {
                throw new InvalidOperationException($"URP RendererData not found at {PcRendererPath}");
            }

            ScriptableRendererFeature ssao = null;
            foreach (var feature in rendererData.rendererFeatures)
            {
                if (feature != null && feature.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    ssao = feature;
                    break;
                }
            }

            if (ssao == null)
            {
                Type ssaoType = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (ssaoType == null)
                {
                    throw new InvalidOperationException("Could not locate URP ScreenSpaceAmbientOcclusion type.");
                }

                ssao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(ssaoType);
                ssao.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(ssao, rendererData);
                rendererData.rendererFeatures.Add(ssao);
            }

            ssao.SetActive(true);
            var so = new SerializedObject(ssao);
            var activeProp = so.FindProperty("m_Active");
            if (activeProp != null) activeProp.boolValue = true;
            var settingsProp = so.FindProperty("m_Settings");
            if (settingsProp != null)
            {
                var intensity = settingsProp.FindPropertyRelative("Intensity");
                if (intensity != null) intensity.floatValue = 0.65f;
                var radius = settingsProp.FindPropertyRelative("Radius");
                if (radius != null) radius.floatValue = 0.45f;
                var directStrength = settingsProp.FindPropertyRelative("DirectLightingStrength");
                if (directStrength != null) directStrength.floatValue = 0.25f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(rendererData);
        }

        private static void BuildMasterScene(
            WastelandTextureGenerator.MaterialSet mats,
            VolumeProfile wastelandProfile,
            AnimatorController survivorController)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Overcast post-apocalyptic lighting & fog
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.34f, 0.38f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.21f, 0.21f, 0.20f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.11f, 0.10f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.34f, 0.36f, 0.37f, 1f);
            RenderSettings.fogDensity = 0.0085f;

            // Overcast directional skylight
            var sunGo = new GameObject("Directional Light");
            sunGo.transform.position = new Vector3(0f, 18f, 0f);
            sunGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.76f, 0.81f, 0.86f, 1f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            RenderSettings.sun = sun;

            // Global Post-Processing Volume (WastelandProfile)
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = wastelandProfile;

            // World Environment root
            var envRoot = new GameObject("WorldEnvironment");

            // Vast weathered wasteland ground (top at Y = -0.02 so Shelter 07 slab at Y = 0.0 never z-fights)
            var ground = CreateBox(
                "WastelandGround",
                envRoot.transform,
                new Vector3(0f, -0.52f, 0f),
                new Vector3(1900f, 1f, 1900f),
                mats.WastelandGround,
                withCollider: true);
            ground.isStatic = true;

            // Weathered concrete road apron leading North out of Shelter 07 blast gate into the wasteland
            CreateBox(
                "NorthApproachApron",
                envRoot.transform,
                new Vector3(0f, -0.015f, 44f),
                new Vector3(9.5f, 0.03f, 52f),
                mats.ConcreteFloor,
                withCollider: false);

            // Distant perimeter wasteland rubble ridges outside Shelter 07 (never obstructing origin)
            var rubbleRoot = new GameObject("WastelandOutskirts");
            rubbleRoot.transform.SetParent(envRoot.transform, false);
            CreateBox("OutskirtBerm_NW", rubbleRoot.transform, new Vector3(-28f, 1.2f, 32f), new Vector3(16f, 2.6f, 7f), mats.ConcreteWall, true, new Vector3(0f, 14f, 0f));
            CreateBox("OutskirtBerm_NE", rubbleRoot.transform, new Vector3(29f, 1.0f, 36f), new Vector3(14f, 2.2f, 6f), mats.ConcreteWall, true, new Vector3(0f, -18f, 0f));
            CreateBox("OutskirtRuins_W", rubbleRoot.transform, new Vector3(-42f, 2.0f, -10f), new Vector3(5f, 4.2f, 18f), mats.ConcreteWall, true, new Vector3(0f, 6f, 0f));
            CreateBox("OutskirtRuins_E", rubbleRoot.transform, new Vector3(44f, 1.8f, 12f), new Vector3(6f, 3.8f, 14f), mats.RustedSteel, true, new Vector3(0f, -9f, 0f));

            // 12 Settlement Beacons / Waypoint Signposts using WorldMapCatalog coordinates
            var markersRoot = new GameObject("SettlementMarkers");
            markersRoot.transform.SetParent(envRoot.transform, false);
            var markerList = new List<SettlementMarker>(12);

            var settlements = WorldMapCatalog.Settlements;
            for (int i = 0; i < settlements.Count; i++)
            {
                SettlementLocation loc = settlements[i];
                // Place Shelter 07 survey beacon neatly by the north gate checkpoint so spawn (0,0.05,0) stays clear
                Vector3 markerPos = i == 0 ? new Vector3(5.6f, 0f, 13.8f) : loc.WorldPosition;
                bool isLocal = i == 0;

                var markerGo = new GameObject($"Settlement_{i:00}_{loc.Name}");
                markerGo.transform.SetParent(markersRoot.transform, false);
                markerGo.transform.position = markerPos;

                // Concrete footing pad
                var basePad = CreateBox(
                    "ConcreteFooting",
                    markerGo.transform,
                    new Vector3(0f, isLocal ? 0.14f : 0.45f, 0f),
                    isLocal ? new Vector3(0.95f, 0.28f, 0.95f) : new Vector3(3.4f, 0.9f, 3.4f),
                    mats.ConcreteWall,
                    withCollider: true);

                // Rusted steel radio/signpost mast
                float mastHeight = isLocal ? 3.2f : 16.0f;
                float mastWidth = isLocal ? 0.14f : 0.45f;
                CreateBox(
                    "SignalMast",
                    markerGo.transform,
                    new Vector3(0f, mastHeight * 0.5f + (isLocal ? 0.28f : 0.9f), 0f),
                    new Vector3(mastWidth, mastHeight, mastWidth),
                    mats.RustedSteel,
                    withCollider: false);

                // Crossbar arm
                CreateBox(
                    "SignCrossbar",
                    markerGo.transform,
                    new Vector3(0f, mastHeight * 0.78f, 0f),
                    new Vector3(isLocal ? 1.1f : 3.2f, isLocal ? 0.10f : 0.22f, isLocal ? 0.10f : 0.22f),
                    mats.RustedSteel,
                    withCollider: false);

                // Subdued industrial signal lantern
                var lampGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                lampGo.name = "SignalLamp";
                lampGo.transform.SetParent(markerGo.transform, false);
                lampGo.transform.localPosition = new Vector3(0f, mastHeight + (isLocal ? 0.45f : 1.35f), 0f);
                lampGo.transform.localScale = isLocal ? new Vector3(0.28f, 0.22f, 0.28f) : new Vector3(0.95f, 0.75f, 0.95f);
                UnityEngine.Object.DestroyImmediate(lampGo.GetComponent<Collider>());
                var lampRenderer = lampGo.GetComponent<Renderer>();
                lampRenderer.sharedMaterial = mats.BeaconLamp;

                var marker = markerGo.AddComponent<SettlementMarker>();
                marker.Configure(i, loc.BeaconTint, lampRenderer, lampGo.transform, basePad.GetComponent<Renderer>());
                markerList.Add(marker);
            }

            // Player with CharacterController, Animator (Survivor_Humanoid), CharacterModelMount, and muted FallbackRig
            var playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(0f, 0.05f, 0f);
            playerGo.transform.rotation = Quaternion.identity;

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.08f;

            var animator = playerGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = survivorController;
            animator.applyRootMotion = false;

            var modelMount = new GameObject("CharacterModelMount");
            modelMount.transform.SetParent(playerGo.transform, false);

            var fallbackRig = BuildSurvivorFallbackRig(playerGo.transform, mats);

            // Main Camera with URP AdditionalCameraData (post-processing enabled) + ThirdPersonCamera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var mainCam = camGo.AddComponent<Camera>();
            mainCam.nearClipPlane = 0.15f;
            mainCam.farClipPlane = 1200f;
            mainCam.fieldOfView = 55f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.32f, 0.35f, 0.37f, 1f);
            camGo.AddComponent<AudioListener>();

            var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;
            urpCamData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var tpc = camGo.AddComponent<ThirdPersonCamera>();
            tpc.Configure(playerGo.transform);

            var controller = playerGo.AddComponent<ThirdPersonController>();
            controller.Configure(camGo.transform, modelMount.transform, fallbackRig.transform, animator, survivorController);

            // Bootstrap: SettlementStreamer + SocietyRuntime + SettlementOverviewHud
            var bootstrapGo = new GameObject("TinySweetBootstrap");
            var streamer = bootstrapGo.AddComponent<SettlementStreamer>();
            streamer.Configure(playerGo.transform, preloadOrigin: true);

            var runtime = bootstrapGo.AddComponent<SocietyRuntime>();
            runtime.Configure(playerGo.transform, markerList.ToArray(), 7301, streamer);

            var hud = bootstrapGo.AddComponent<SettlementOverviewHud>();
            hud.Configure(runtime, controller);

            EditorSceneManager.MarkSceneDirty(scene);
            PreserveInstalledModels(scene, StartupScenePath);
            if (!EditorSceneManager.SaveScene(scene, StartupScenePath))
            {
                throw new InvalidOperationException($"Failed to save master scene {StartupScenePath}");
            }
        }

        private static GameObject BuildSurvivorFallbackRig(Transform parent, WastelandTextureGenerator.MaterialSet mats)
        {
            var rig = new GameObject("FallbackRig");
            rig.transform.SetParent(parent, false);

            // Legs / dark boots
            CreateBox("Boot_L", rig.transform, new Vector3(-0.12f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 0.22f), mats.SurvivorBoots, false);
            CreateBox("Boot_R", rig.transform, new Vector3(0.12f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 0.22f), mats.SurvivorBoots, false);
            CreateBox("Trousers_L", rig.transform, new Vector3(-0.12f, 0.62f, 0f), new Vector3(0.16f, 0.42f, 0.18f), mats.SurvivorGear, false);
            CreateBox("Trousers_R", rig.transform, new Vector3(0.12f, 0.62f, 0f), new Vector3(0.16f, 0.42f, 0.18f), mats.SurvivorGear, false);

            // Charcoal weathered field jacket torso + shoulders
            CreateBox("TorsoJacket", rig.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.44f, 0.58f, 0.26f), mats.SurvivorJacket, false);
            CreateBox("Arm_L", rig.transform, new Vector3(-0.29f, 1.08f, 0f), new Vector3(0.12f, 0.52f, 0.14f), mats.SurvivorJacket, false);
            CreateBox("Arm_R", rig.transform, new Vector3(0.29f, 1.08f, 0f), new Vector3(0.12f, 0.52f, 0.14f), mats.SurvivorJacket, false);

            // Olive tactical field backpack + bedroll
            CreateBox("FieldBackpack", rig.transform, new Vector3(0f, 1.14f, -0.22f), new Vector3(0.36f, 0.46f, 0.20f), mats.WornTarp, false);
            CreateCylinder("Bedroll", rig.transform, new Vector3(0f, 1.42f, -0.22f), new Vector3(0.14f, 0.20f, 0.14f), mats.AgedWood, false, new Vector3(0f, 0f, 90f));

            // Head & dark knitted hood/cap
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(rig.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.56f, 0.01f);
            head.transform.localScale = new Vector3(0.25f, 0.28f, 0.26f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = mats.SurvivorSkin;

            var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "Beanie";
            cap.transform.SetParent(rig.transform, false);
            cap.transform.localPosition = new Vector3(0f, 1.62f, -0.01f);
            cap.transform.localScale = new Vector3(0.27f, 0.19f, 0.28f);
            UnityEngine.Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.GetComponent<Renderer>().sharedMaterial = mats.SurvivorBoots;

            return rig;
        }

        [MenuItem("TinySweet/Rebuild Shelter 07 with PBR and neighbors")]
        public static void RebuildShelter()
        {
            BuildShelter07SubScene(WastelandTextureGenerator.GenerateAll());
        }

        private static void BuildShelter07SubScene(WastelandTextureGenerator.MaterialSet mats)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("Shelter07_Root");

            // =========================================================================
            // 1. MAIN SHELTER HALL (第七避难所大厅) - 36m x 36m concrete structure
            // =========================================================================
            var hall = new GameObject("Zone_MainShelterHall");
            hall.transform.SetParent(root.transform, false);

            // Reinforced concrete main slab (top surface strictly at Y = 0.0f)
            CreateBox("MainConcreteSlab", hall.transform, new Vector3(0f, -0.20f, 0f), new Vector3(36f, 0.40f, 36f), mats.ConcreteFloor, true);
            // Central concourse aged utility tiles (slightly raised 4mm, no collider to avoid snagging)
            CreateBox("CentralConcourseTiles", hall.transform, new Vector3(0f, 0.004f, 1.0f), new Vector3(13.5f, 0.008f, 22f), mats.ShelterTile, false);
            // Recessed steel drainage grates flanking concourse
            CreateBox("DrainGrate_W", hall.transform, new Vector3(-7.0f, 0.006f, 1.0f), new Vector3(0.42f, 0.01f, 20f), mats.RustedSteel, false);
            CreateBox("DrainGrate_E", hall.transform, new Vector3(7.0f, 0.006f, 1.0f), new Vector3(0.42f, 0.01f, 20f), mats.RustedSteel, false);

            // Perimeter reinforced concrete walls (6.2m high)
            CreateBox("Wall_West", hall.transform, new Vector3(-18.0f, 3.1f, 0f), new Vector3(0.8f, 6.2f, 36.8f), mats.ConcreteWall, true);
            CreateBox("Wall_East", hall.transform, new Vector3(18.0f, 3.1f, 0f), new Vector3(0.8f, 6.2f, 36.8f), mats.ConcreteWall, true);
            CreateBox("Wall_South", hall.transform, new Vector3(0f, 3.1f, -18.0f), new Vector3(36.8f, 6.2f, 0.8f), mats.ConcreteWall, true);
            // North wall split around the 7.6m Blast Gate opening (X in [-3.8, +3.8])
            CreateBox("Wall_North_W", hall.transform, new Vector3(-10.9f, 3.1f, 18.0f), new Vector3(14.2f, 6.2f, 0.9f), mats.ConcreteWall, true);
            CreateBox("Wall_North_E", hall.transform, new Vector3(10.9f, 3.1f, 18.0f), new Vector3(14.2f, 6.2f, 0.9f), mats.ConcreteWall, true);
            CreateBox("Wall_North_Lintel", hall.transform, new Vector3(0f, 5.45f, 18.0f), new Vector3(8.4f, 1.5f, 1.1f), mats.ConcreteWall, true);

            // Structural reinforced concrete columns + plinths
            float[] colZ = { -12f, -4f, 4f, 12f };
            float[] colX = { -17.1f, -9.2f, 9.2f, 17.1f };
            foreach (float x in colX)
            {
                foreach (float z in colZ)
                {
                    // Skip columns that would crowd the market aisle or dorm doorway
                    if (Mathf.Abs(x) < 10f && z < -6f) continue;
                    if (x == 9.2f && (z == 4f || z == 12f)) continue;
                    CreateBox($"Column_{x:0}_{z:0}", hall.transform, new Vector3(x, 3.1f, z), new Vector3(0.75f, 6.2f, 0.75f), mats.ConcreteWall, true);
                    CreateBox($"ColumnPlinth_{x:0}_{z:0}", hall.transform, new Vector3(x, 0.22f, z), new Vector3(1.05f, 0.44f, 1.05f), mats.ConcreteFloor, false);
                }
            }

            // Overhead rusted steel I-beam trusses & corrugated roof panels (with central overcast skylight gap)
            for (int i = -2; i <= 2; i++)
            {
                float z = i * 6.5f;
                CreateBox($"TrussLower_{i}", hall.transform, new Vector3(0f, 5.45f, z), new Vector3(35.4f, 0.22f, 0.28f), mats.RustedSteel, false);
                CreateBox($"TrussUpper_{i}", hall.transform, new Vector3(0f, 5.95f, z), new Vector3(35.4f, 0.22f, 0.34f), mats.RustedSteel, false);
                // Practical hanging tungsten lamp pair per bay
                CreateTungstenLamp(hall.transform, $"HallLamp_W_{i}", new Vector3(-4.5f, 5.2f, z), mats, intensity: 13f, range: 15f);
                CreateTungstenLamp(hall.transform, $"HallLamp_E_{i}", new Vector3(4.5f, 5.2f, z), mats, intensity: 13f, range: 15f);
            }
            // Side corrugated ceiling decks leaving a 7m central skylight strip for overcast daylight fill
            CreateBox("RoofPanel_West", hall.transform, new Vector3(-11.0f, 6.25f, 0f), new Vector3(14.8f, 0.18f, 36.4f), mats.BlastGate, false);
            CreateBox("RoofPanel_East", hall.transform, new Vector3(11.0f, 6.25f, 0f), new Vector3(14.8f, 0.18f, 36.4f), mats.BlastGate, false);
            CreateBox("SkylightBeam_N", hall.transform, new Vector3(0f, 6.22f, 14.5f), new Vector3(7.4f, 0.18f, 7.2f), mats.BlastGate, false);
            CreateBox("SkylightBeam_S", hall.transform, new Vector3(0f, 6.22f, -14.5f), new Vector3(7.4f, 0.18f, 7.2f), mats.BlastGate, false);

            // Named ModelSlot: settlement_sign_07
            var signSlot = CreateModelSlot(hall.transform, "Slot_SettlementSign07", "settlement_sign_07", new Vector3(-5.2f, 0f, 9.6f), ModelSlotCategory.Shelter07);
            CreateBox("SignPost_L", signSlot.PlaceholderRoot, new Vector3(-0.95f, 1.35f, 0f), new Vector3(0.10f, 2.7f, 0.10f), mats.RustedSteel, true);
            CreateBox("SignPost_R", signSlot.PlaceholderRoot, new Vector3(0.95f, 1.35f, 0f), new Vector3(0.10f, 2.7f, 0.10f), mats.RustedSteel, true);
            CreateBox("SignPlate", signSlot.PlaceholderRoot, new Vector3(0f, 2.15f, 0f), new Vector3(2.2f, 0.95f, 0.08f), mats.BlastGate, true);
            CreateBox("SignHazardHeader", signSlot.PlaceholderRoot, new Vector3(0f, 2.55f, 0.05f), new Vector3(2.15f, 0.14f, 0.02f), mats.HazardCurb, false);

            // =========================================================================
            // 2. NORTH BLAST GATE ZONE (07 号重型闸门区)
            // =========================================================================
            var gateZone = new GameObject("Zone_NorthBlastGate");
            gateZone.transform.SetParent(root.transform, false);

            // Heavy recessed concrete bulkhead jambs
            CreateBox("BulkheadJamb_W", gateZone.transform, new Vector3(-4.15f, 2.4f, 17.6f), new Vector3(1.1f, 4.8f, 2.1f), mats.ConcreteWall, true);
            CreateBox("BulkheadJamb_E", gateZone.transform, new Vector3(4.15f, 2.4f, 17.6f), new Vector3(1.1f, 4.8f, 2.1f), mats.ConcreteWall, true);
            // Faded hazard curb threshold strips
            CreateBox("GateThresholdHazard_In", gateZone.transform, new Vector3(0f, 0.012f, 15.8f), new Vector3(7.6f, 0.024f, 0.55f), mats.HazardCurb, false);
            CreateBox("GateThresholdHazard_Out", gateZone.transform, new Vector3(0f, 0.012f, 19.3f), new Vector3(7.6f, 0.024f, 0.55f), mats.HazardCurb, false);

            // Steel bollards flanking blast lane
            float[] bollardZ = { 13.6f, 15.2f };
            foreach (float bz in bollardZ)
            {
                CreateCylinder($"Bollard_W_{bz:0}", gateZone.transform, new Vector3(-4.2f, 0.50f, bz), new Vector3(0.22f, 0.50f, 0.22f), mats.RustedSteel, true);
                CreateCylinder($"Bollard_E_{bz:0}", gateZone.transform, new Vector3(4.2f, 0.50f, bz), new Vector3(0.22f, 0.50f, 0.22f), mats.RustedSteel, true);
            }

            // Side security booth frame (west of gate lane)
            var booth = new GameObject("SecurityBooth");
            booth.transform.SetParent(gateZone.transform, false);
            CreateBox("BoothCounter", booth.transform, new Vector3(-7.6f, 0.55f, 14.8f), new Vector3(3.4f, 1.1f, 2.6f), mats.ConcreteWall, true);
            CreateBox("BoothBackWall", booth.transform, new Vector3(-9.2f, 1.55f, 14.8f), new Vector3(0.25f, 3.1f, 2.6f), mats.ConcreteWall, true);
            CreateBox("BoothRoof", booth.transform, new Vector3(-7.6f, 3.15f, 14.8f), new Vector3(3.8f, 0.22f, 3.0f), mats.BlastGate, false);
            CreateTungstenLamp(booth.transform, "BoothLamp", new Vector3(-7.4f, 2.9f, 14.8f), mats, intensity: 9f, range: 9f);

            // Overhead amber gate warning fixture
            CreateBox("GateWarningBox", gateZone.transform, new Vector3(0f, 4.55f, 17.1f), new Vector3(1.1f, 0.28f, 0.32f), mats.RustedSteel, false);
            CreateBox("GateWarningLens", gateZone.transform, new Vector3(0f, 4.55f, 16.92f), new Vector3(0.85f, 0.14f, 0.06f), mats.LampEmissive, false);
            var warnLightGo = new GameObject("GateWarningLight");
            warnLightGo.transform.SetParent(gateZone.transform, false);
            warnLightGo.transform.localPosition = new Vector3(0f, 4.35f, 16.6f);
            var warnLight = warnLightGo.AddComponent<Light>();
            warnLight.type = LightType.Point;
            warnLight.color = new Color(1.0f, 0.62f, 0.24f, 1f);
            warnLight.intensity = 10f;
            warnLight.range = 12f;

            // Named ModelSlot: gate_07 (07 号重型闸门 - half-retracted armored blast doors leaving navigable entry)
            var gateSlot = CreateModelSlot(gateZone.transform, "Slot_Gate07", "gate_07", new Vector3(0f, 0f, 18.0f), ModelSlotCategory.Shelter07);
            // Left armored blast leaf (partially open)
            CreateBox("BlastLeaf_L", gateSlot.PlaceholderRoot, new Vector3(-2.65f, 2.3f, 0f), new Vector3(2.3f, 4.6f, 0.52f), mats.BlastGate, true);
            CreateBox("BlastLeaf_L_Rib1", gateSlot.PlaceholderRoot, new Vector3(-2.65f, 1.2f, -0.30f), new Vector3(2.2f, 0.22f, 0.12f), mats.RustedSteel, false);
            CreateBox("BlastLeaf_L_Rib2", gateSlot.PlaceholderRoot, new Vector3(-2.65f, 3.2f, -0.30f), new Vector3(2.2f, 0.22f, 0.12f), mats.RustedSteel, false);
            CreateBox("BlastLeaf_L_Hazard", gateSlot.PlaceholderRoot, new Vector3(-2.65f, 0.35f, -0.28f), new Vector3(2.25f, 0.30f, 0.04f), mats.HazardCurb, false);
            // Right armored blast leaf (partially open, leaving 3.0m clear walkthrough passage)
            CreateBox("BlastLeaf_R", gateSlot.PlaceholderRoot, new Vector3(2.65f, 2.3f, 0f), new Vector3(2.3f, 4.6f, 0.52f), mats.BlastGate, true);
            CreateBox("BlastLeaf_R_Rib1", gateSlot.PlaceholderRoot, new Vector3(2.65f, 1.2f, -0.30f), new Vector3(2.2f, 0.22f, 0.12f), mats.RustedSteel, false);
            CreateBox("BlastLeaf_R_Rib2", gateSlot.PlaceholderRoot, new Vector3(2.65f, 3.2f, -0.30f), new Vector3(2.2f, 0.22f, 0.12f), mats.RustedSteel, false);
            CreateBox("BlastLeaf_R_Hazard", gateSlot.PlaceholderRoot, new Vector3(2.65f, 0.35f, -0.28f), new Vector3(2.25f, 0.30f, 0.04f), mats.HazardCurb, false);
            // Overhead hydraulic rail header
            CreateBox("GateHydraulicRail", gateSlot.PlaceholderRoot, new Vector3(0f, 4.55f, 0f), new Vector3(7.6f, 0.35f, 0.65f), mats.RustedSteel, false);

            // Named ModelSlot: concrete_barrier
            var barrierSlot = CreateModelSlot(gateZone.transform, "Slot_ConcreteBarrier", "concrete_barrier", new Vector3(-3.3f, 0f, 11.4f), ModelSlotCategory.Shelter07);
            CreateBox("JerseyBase", barrierSlot.PlaceholderRoot, new Vector3(0f, 0.25f, 0f), new Vector3(2.4f, 0.50f, 0.68f), mats.ConcreteWall, true);
            CreateBox("JerseyTop", barrierSlot.PlaceholderRoot, new Vector3(0f, 0.72f, 0f), new Vector3(2.35f, 0.48f, 0.34f), mats.ConcreteWall, true);
            CreateBox("JerseyHazardStrip", barrierSlot.PlaceholderRoot, new Vector3(0f, 0.85f, -0.18f), new Vector3(2.2f, 0.16f, 0.03f), mats.HazardCurb, false);

            // =========================================================================
            // 3. EAST MARKET STALLS ZONE (东侧市集摊位区)
            // =========================================================================
            var marketZone = new GameObject("Zone_EastMarketStalls");
            marketZone.transform.SetParent(root.transform, false);

            // Secondary weathered stall (north bay)
            BuildStallStructure(marketZone.transform, "MarketBay_North", new Vector3(13.2f, 0f, 10.5f), mats);

            // Named ModelSlot: kitchen_stall (市集炊事摊位)
            var kitchenSlot = CreateModelSlot(marketZone.transform, "Slot_KitchenStall", "kitchen_stall", new Vector3(12.4f, 0f, 4.2f), ModelSlotCategory.Shelter07);
            BuildStallStructure(kitchenSlot.PlaceholderRoot, "KitchenFrame", Vector3.zero, mats);
            CreateBox("KitchenStove", kitchenSlot.PlaceholderRoot, new Vector3(0.6f, 0.45f, -0.9f), new Vector3(1.1f, 0.90f, 0.95f), mats.BlastGate, true);
            CreateCylinder("KitchenChimney", kitchenSlot.PlaceholderRoot, new Vector3(0.95f, 2.2f, -0.9f), new Vector3(0.22f, 1.4f, 0.22f), mats.RustedSteel, false);
            CreateBox("KitchenPrepBoard", kitchenSlot.PlaceholderRoot, new Vector3(-0.75f, 0.95f, 0.2f), new Vector3(1.6f, 0.10f, 0.85f), mats.AgedWood, true);
            CreateTungstenLamp(marketZone.transform, "MarketKitchenLamp", new Vector3(11.4f, 2.75f, 4.2f), mats, intensity: 11f, range: 11f);

            // Named ModelSlot: supply_crate (补给箱堆)
            var crateSlot = CreateModelSlot(marketZone.transform, "Slot_SupplyCrate", "supply_crate", new Vector3(11.2f, 0f, -2.4f), ModelSlotCategory.Shelter07);
            CreateBox("Crate_A", crateSlot.PlaceholderRoot, new Vector3(-0.55f, 0.45f, 0.25f), new Vector3(1.1f, 0.90f, 0.95f), mats.AgedWood, true);
            CreateBox("Crate_B", crateSlot.PlaceholderRoot, new Vector3(0.62f, 0.40f, -0.20f), new Vector3(1.0f, 0.80f, 1.15f), mats.AgedWood, true, new Vector3(0f, 12f, 0f));
            CreateBox("Crate_C_Top", crateSlot.PlaceholderRoot, new Vector3(-0.30f, 1.25f, 0.15f), new Vector3(0.85f, 0.70f, 0.80f), mats.BlastGate, true, new Vector3(0f, -8f, 0f));
            CreateCylinder("SupplyDrum", crateSlot.PlaceholderRoot, new Vector3(0.95f, 0.50f, 0.85f), new Vector3(0.62f, 0.50f, 0.62f), mats.RustedSteel, true);

            // Secondary stall (south-east bay)
            BuildStallStructure(marketZone.transform, "MarketBay_South", new Vector3(13.2f, 0f, -8.5f), mats);
            CreateTungstenLamp(marketZone.transform, "MarketSouthLamp", new Vector3(11.6f, 2.75f, -8.5f), mats, intensity: 9f, range: 10f);

            // =========================================================================
            // 4. SOUTH DORM 07-B ZONE (南侧 07-B 宿舍区)
            // =========================================================================
            var dormZone = new GameObject("Zone_SouthDorm07B");
            dormZone.transform.SetParent(root.transform, false);

            // Partition corridor front wall with 2.8m wide doorway at X in [-3.4, -0.6]
            CreateBox("DormFrontWall_W", dormZone.transform, new Vector3(-10.5f, 1.8f, -8.8f), new Vector3(14.2f, 3.6f, 0.35f), mats.ConcreteWall, true);
            CreateBox("DormFrontWall_E", dormZone.transform, new Vector3(1.9f, 1.8f, -8.8f), new Vector3(5.0f, 3.6f, 0.35f), mats.ConcreteWall, true);
            var dormDoor = CreateBox("DormDoorLintel", dormZone.transform, new Vector3(-2.0f, 3.2f, -8.8f), new Vector3(3.2f, 0.8f, 0.40f), mats.ConcreteWall, false);
            CreateBox("DormSideWall_E", dormZone.transform, new Vector3(4.3f, 1.8f, -13.2f), new Vector3(0.35f, 3.6f, 8.8f), mats.ConcreteWall, true);
            // Alcove divider wall inside dorm
            CreateBox("DormAlcoveDivider", dormZone.transform, new Vector3(-5.8f, 1.6f, -14.4f), new Vector3(0.28f, 3.2f, 6.2f), mats.ConcreteWall, true);
            // Dim warm corridor bulbs
            CreateTungstenLamp(dormZone.transform, "DormCorridorLamp_1", new Vector3(-2.0f, 3.25f, -10.8f), mats, intensity: 8f, range: 9f);
            CreateTungstenLamp(dormZone.transform, "DormCorridorLamp_2", new Vector3(-9.5f, 3.25f, -10.8f), mats, intensity: 7f, range: 9f);

            // Named ModelSlot: dorm_bunk_locker (宿舍上下铺与储物柜)
            var dormSlot = CreateModelSlot(dormZone.transform, "Slot_DormBunkLocker", "dorm_bunk_locker", new Vector3(-10.2f, 0f, -14.2f), ModelSlotCategory.Shelter07);
            // Bunk steel posts
            CreateBox("BunkPost_FL", dormSlot.PlaceholderRoot, new Vector3(-1.05f, 1.05f, 0.48f), new Vector3(0.08f, 2.1f, 0.08f), mats.RustedSteel, true);
            CreateBox("BunkPost_FR", dormSlot.PlaceholderRoot, new Vector3(1.05f, 1.05f, 0.48f), new Vector3(0.08f, 2.1f, 0.08f), mats.RustedSteel, true);
            CreateBox("BunkPost_BL", dormSlot.PlaceholderRoot, new Vector3(-1.05f, 1.05f, -0.48f), new Vector3(0.08f, 2.1f, 0.08f), mats.RustedSteel, true);
            CreateBox("BunkPost_BR", dormSlot.PlaceholderRoot, new Vector3(1.05f, 1.05f, -0.48f), new Vector3(0.08f, 2.1f, 0.08f), mats.RustedSteel, true);
            // Lower & upper bunk bedframes + worn mattresses
            CreateBox("BunkLowerFrame", dormSlot.PlaceholderRoot, new Vector3(0f, 0.45f, 0f), new Vector3(2.15f, 0.12f, 1.0f), mats.AgedWood, true);
            CreateBox("BunkLowerMattress", dormSlot.PlaceholderRoot, new Vector3(0f, 0.58f, 0f), new Vector3(2.02f, 0.14f, 0.90f), mats.WornTarp, false);
            CreateBox("BunkUpperFrame", dormSlot.PlaceholderRoot, new Vector3(0f, 1.48f, 0f), new Vector3(2.15f, 0.12f, 1.0f), mats.AgedWood, true);
            CreateBox("BunkUpperMattress", dormSlot.PlaceholderRoot, new Vector3(0f, 1.61f, 0f), new Vector3(2.02f, 0.14f, 0.90f), mats.WornTarp, false);
            // Twin steel lockers next to bunk
            CreateBox("GearLocker_1", dormSlot.PlaceholderRoot, new Vector3(1.75f, 0.98f, -0.10f), new Vector3(0.58f, 1.96f, 0.56f), mats.BlastGate, true);
            CreateBox("GearLocker_2", dormSlot.PlaceholderRoot, new Vector3(2.38f, 0.98f, -0.10f), new Vector3(0.58f, 1.96f, 0.56f), mats.BlastGate, true);

            // =========================================================================
            // 5. UTILITY / POWER ALCOVE (机电/供能区)
            // =========================================================================
            var utilityZone = new GameObject("Zone_UtilityAlcove");
            utilityZone.transform.SetParent(root.transform, false);

            // Raised concrete equipment pad + hazard curb edge
            CreateBox("GeneratorConcretePad", utilityZone.transform, new Vector3(-14.0f, 0.09f, -0.5f), new Vector3(5.6f, 0.18f, 7.6f), mats.ConcreteFloor, true);
            CreateBox("PadHazardLip_E", utilityZone.transform, new Vector3(-11.15f, 0.09f, -0.5f), new Vector3(0.18f, 0.185f, 7.6f), mats.HazardCurb, false);
            // Blast baffle wall separating utility bay from hall
            CreateBox("UtilityBaffleWall", utilityZone.transform, new Vector3(-11.2f, 1.5f, 4.2f), new Vector3(5.2f, 3.0f, 0.35f), mats.ConcreteWall, true);
            // Overhead steel cable tray & vertical exhaust pipe
            CreateBox("OverheadCableTray", utilityZone.transform, new Vector3(-12.2f, 4.4f, -0.5f), new Vector3(6.4f, 0.14f, 0.65f), mats.RustedSteel, false);
            CreateCylinder("UtilityExhaustStack", utilityZone.transform, new Vector3(-16.2f, 3.2f, -1.8f), new Vector3(0.32f, 3.0f, 0.32f), mats.RustedSteel, true);
            CreateTungstenLamp(utilityZone.transform, "UtilityWorkLamp", new Vector3(-13.6f, 4.1f, -0.5f), mats, intensity: 10f, range: 10f);

            // Named ModelSlot: diesel_generator (柴油发电机组)
            var genSlot = CreateModelSlot(utilityZone.transform, "Slot_DieselGenerator", "diesel_generator", new Vector3(-14.0f, 0.18f, -0.5f), ModelSlotCategory.Shelter07);
            CreateBox("GenSkid", genSlot.PlaceholderRoot, new Vector3(0f, 0.12f, 0f), new Vector3(2.4f, 0.24f, 4.0f), mats.RustedSteel, true);
            CreateBox("GenEngineBlock", genSlot.PlaceholderRoot, new Vector3(0f, 0.92f, 0.15f), new Vector3(1.65f, 1.38f, 2.85f), mats.BlastGate, true);
            CreateBox("GenRadiator", genSlot.PlaceholderRoot, new Vector3(0f, 0.95f, 1.72f), new Vector3(1.45f, 1.25f, 0.32f), mats.RustedSteel, true);
            CreateBox("GenControlCabinet", genSlot.PlaceholderRoot, new Vector3(0.88f, 1.05f, -1.15f), new Vector3(0.35f, 1.05f, 0.72f), mats.ConcreteWall, true);
            CreateCylinder("GenMuffler", genSlot.PlaceholderRoot, new Vector3(-0.35f, 1.85f, -0.35f), new Vector3(0.32f, 0.85f, 0.32f), mats.RustedSteel, false, new Vector3(90f, 0f, 0f));
            CreateCylinder("FuelDrum", genSlot.PlaceholderRoot, new Vector3(-1.45f, 0.50f, -1.45f), new Vector3(0.62f, 0.50f, 0.62f), mats.RustedSteel, true);

            BuildNeighborhood(root.transform, mats);
            ModelSlotTool.BrightenShelter07IndoorLights();
            root.AddComponent<ShelterInterior>().Configure(kitchenSlot.transform, dormDoor.transform, dormSlot.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            PreserveInstalledModels(scene, Shelter07ScenePath);
            if (!EditorSceneManager.SaveScene(scene, Shelter07ScenePath))
            {
                throw new InvalidOperationException($"Failed to save Shelter 07 sub-scene {Shelter07ScenePath}");
            }
        }

        // Generated geometry can be rebuilt on a machine with local, untracked model
        // overrides. Keep prefab links, placement, material overrides and the Humanoid.
        private static void PreserveInstalledModels(Scene target, string path)
        {
            if (!System.IO.File.Exists(path)) return;
            var previous = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = previous.GetRootGameObjects();
                var slots = target.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ModelSlot>())
                    .ToDictionary(slot => slot.SlotId);
                foreach (var old in roots.SelectMany(r => r.GetComponentsInChildren<ModelSlot>()))
                {
                    if (!old.IsReplaced || !slots.TryGetValue(old.SlotId, out var slot)) continue;
                    while (old.CustomModelRoot.childCount > 0)
                        old.CustomModelRoot.GetChild(0).SetParent(slot.CustomModelRoot, false);
                    slot.SetPlaceholderVisualsActive(ModelSlotTool.MountSmallGatePanel(slot));
                    slot.SourceAssetPath = old.SourceAssetPath;
                    ModelSlotTool.EnsureUrpMaterials(slot.CustomModelRoot.gameObject, slot.SlotId);
                    Debug.Log("TinySweet retained slot " + slot.SlotId + " " + slot.SourceAssetPath);
                }
                var mount = roots.SelectMany(r => r.GetComponentsInChildren<ThirdPersonController>())
                    .FirstOrDefault()?.CharacterModelMount;
                if (mount == null || mount.childCount == 0) return;
                var player = target.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ThirdPersonController>()).Single();
                var model = mount.GetChild(0);
                var position = model.localPosition;
                var rotation = model.localRotation;
                var scale = model.localScale;
                player.AttachCharacterModel(model.gameObject);
                model.SetLocalPositionAndRotation(position, rotation);
                model.localScale = scale;
                ModelSlotTool.EnsureUrpMaterials(model.gameObject, "survivor_player");
            }
            finally
            {
                EditorSceneManager.CloseScene(previous, true);
            }
        }

        private static void BuildStallStructure(Transform parent, string name, Vector3 localPos, WastelandTextureGenerator.MaterialSet mats)
        {
            var bay = new GameObject(name);
            bay.transform.SetParent(parent, false);
            bay.transform.localPosition = localPos;

            // Rusted steel pipe frame
            CreateCylinder("Post_FL", bay.transform, new Vector3(-1.55f, 1.35f, -1.4f), new Vector3(0.08f, 1.35f, 0.08f), mats.RustedSteel, true);
            CreateCylinder("Post_FR", bay.transform, new Vector3(-1.55f, 1.35f, 1.4f), new Vector3(0.08f, 1.35f, 0.08f), mats.RustedSteel, true);
            CreateCylinder("Post_BL", bay.transform, new Vector3(1.55f, 1.50f, -1.4f), new Vector3(0.08f, 1.50f, 0.08f), mats.RustedSteel, true);
            CreateCylinder("Post_BR", bay.transform, new Vector3(1.55f, 1.50f, 1.4f), new Vector3(0.08f, 1.50f, 0.08f), mats.RustedSteel, true);

            // Pitched worn olive/khaki canvas tarp awning
            var tarp = name == "KitchenFrame" ? mats.WornTarp : mats.NavyTarp;
            CreateBox("CanvasValance", bay.transform, new Vector3(-1.75f, 2.50f, 0), new Vector3(.05f, .38f, 3.15f), tarp, false);
            CreateBox("TarpAwning", bay.transform, new Vector3(0f, 2.86f, 0f), new Vector3(3.55f, 0.06f, 3.15f), tarp, false, new Vector3(0f, 0f, 6f));

            // Counter table
            CreateBox("CounterTop", bay.transform, new Vector3(-1.15f, 0.88f, 0f), new Vector3(0.75f, 0.10f, 2.75f), mats.AgedWood, true);
            CreateBox("CounterFront", bay.transform, new Vector3(-1.45f, 0.44f, 0f), new Vector3(0.12f, 0.84f, 2.70f), mats.BlastGate, true);
        }

        private static void CreateTungstenLamp(
            Transform parent,
            string name,
            Vector3 localPos,
            WastelandTextureGenerator.MaterialSet mats,
            float intensity,
            float range)
        {
            var lampRoot = new GameObject(name);
            lampRoot.transform.SetParent(parent, false);
            lampRoot.transform.localPosition = localPos;

            float drop = Mathf.Max(.15f, 5.4f - localPos.y);
            CreateCylinder("Conduit", lampRoot.transform, new Vector3(0, .14f + drop/2, 0), new Vector3(.032f, drop/2, .032f), mats.BlastGate, false);
            CreateCylinder("FixtureShade", lampRoot.transform, new Vector3(0, .11f, 0), new Vector3(.58f, .056f, .58f), mats.RustedSteel, false);
            CreateCylinder("LampRim", lampRoot.transform, new Vector3(0, .055f, 0), new Vector3(.64f, .018f, .64f), mats.BlastGate, false);
            CreateBox("BulbEmissive", lampRoot.transform, new Vector3(0f, 0.0f, 0f), new Vector3(0.28f, 0.08f, 0.28f), mats.LampEmissive, false);

            var lightGo = new GameObject("PointLight");
            lightGo.transform.SetParent(lampRoot.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = name.StartsWith("HallLamp") ? new Color(1, .91f, .77f) :
                name.StartsWith("Dorm") ? new Color(1, .67f, .32f) : new Color(1, .81f, .56f);
            pt.intensity = intensity;
            pt.range = range;
            pt.shadows = LightShadows.None;
        }

        private static ModelSlot CreateModelSlot(
            Transform parent,
            string objectName,
            string slotId,
            Vector3 localPos,
            ModelSlotCategory category)
        {
            var slotGo = new GameObject(objectName);
            slotGo.transform.SetParent(parent, false);
            slotGo.transform.localPosition = localPos;

            var placeholder = new GameObject("PlaceholderRoot");
            placeholder.transform.SetParent(slotGo.transform, false);

            var custom = new GameObject("CustomModelRoot");
            custom.transform.SetParent(slotGo.transform, false);

            var slot = slotGo.AddComponent<ModelSlot>();
            slot.Configure(slotId, category, placeholder.transform, custom.transform, fitBounds: true, keepColliders: true);
            return slot;
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 scale,
            Material material,
            bool withCollider,
            Vector3 eulerAngles = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(eulerAngles);
            go.transform.localScale = scale;
            if (!withCollider)
            {
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static GameObject CreateCylinder(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 scale,
            Material material,
            bool withCollider,
            Vector3 eulerAngles = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(eulerAngles);
            go.transform.localScale = scale;
            if (!withCollider)
            {
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
