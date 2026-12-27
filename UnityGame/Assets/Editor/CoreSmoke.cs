using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using GLTFast;
using TinySweet.Sim;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TinySweet.UnityGame.Editor
{
    [InitializeOnLoad]
    public static class CoreSmoke
    {
        private const string RunningKey = "TinySweet.CoreSmoke.Running";
        private const string LogErrorKey = "TinySweet.CoreSmoke.Errors";
        private static int _playFrames;

        private static readonly string[] ExpectedNeighbors =
        {
            "林岚", "许禾", "周衡", "程露", "沈青", "陈叔"
        };

        private static readonly string[] RequiredShelter07Slots =
        {
            "gate_07",
            "kitchen_stall",
            "supply_crate",
            "dorm_bunk_locker",
            "diesel_generator"
        };

        private static readonly (string Name, AnimatorControllerParameterType Type)[] RequiredAnimatorParams =
        {
            ("Speed", AnimatorControllerParameterType.Float),
            ("IsCrouching", AnimatorControllerParameterType.Bool),
            ("IsGrounded", AnimatorControllerParameterType.Bool),
            ("IsSprinting", AnimatorControllerParameterType.Bool)
        };

        static CoreSmoke()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            Application.logMessageReceived += OnLogMessage;
        }

        private static void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                return;
            }

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                if (condition != null && condition.StartsWith("TinySweet FAIL", StringComparison.Ordinal))
                {
                    return;
                }

                string existing = SessionState.GetString(LogErrorKey, string.Empty);
                SessionState.SetString(LogErrorKey, $"{existing}\n[{type}] {condition}");
            }
        }

        public static void Run()
        {
            try
            {
                SessionState.SetBool(RunningKey, true);
                SessionState.SetString(LogErrorKey, string.Empty);

                Check(!Application.isPlaying, "Expected Edit Mode on Run entry");

                // 1. Verify Core.dll location under Assets/Plugins/TinySweetCore/, SHA-256, and zero stale root plugin DLLs
                VerifyCorePluginsAndGltfFast();

                // 2. Verify active URP pipeline asset & SSAO on PC_Renderer
                VerifyUrpAndSsao("EditMode");

                // 3. Verify EditorBuildSettings scene order (index 0 = WorldMap_Master, index 1 = Settlement_00_Shelter07)
                VerifyBuildSettings();

                // 4. Open WorldMap_Master.unity and verify visual profile, fog, camera, controller, animator, and zero errors
                Scene masterScene = EditorSceneManager.OpenScene(WorldMapCatalog.MasterScenePath, OpenSceneMode.Single);
                VerifyMasterSceneIntegrity(masterScene);

                // 5. Inspect Settlement_00_Shelter07.unity additively in EditMode, then close it so PlayMode tests fresh streaming
                Scene shelterScene = EditorSceneManager.OpenScene(WorldMapCatalog.Shelter07ScenePath, OpenSceneMode.Additive);
                VerifyShelter07Integrity(shelterScene, "EditMode");
                EditorSceneManager.CloseScene(shelterScene, true);

                // 6. Verify Edit Mode Core world creation, 12 settlements, population=1000, Id 1..6, advance & save/load in project Temp/
                VerifyCoreWorld(World.Create(7301), "EditMode");

                // 7. Enter Play Mode to verify additive streaming, locomotion/crouch/animator, visuals, HUD cleanup, and Core round-trip
                EditorApplication.EnterPlaymode();
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                return;
            }

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _playFrames = 0;
                EditorApplication.update += WaitAndVerifyPlayMode;
            }
        }

        private static void WaitAndVerifyPlayMode()
        {
            _playFrames++;

            var streamer = SettlementStreamer.Current != null
                ? SettlementStreamer.Current
                : UnityEngine.Object.FindFirstObjectByType<SettlementStreamer>();

            // Wait a few frames for additive streaming of Settlement_00_Shelter07 to complete
            if (_playFrames < 4 || (streamer != null && (!streamer.IsSettlementLoaded(0) || streamer.IsBusy)))
            {
                if (_playFrames > 180)
                {
                    EditorApplication.update -= WaitAndVerifyPlayMode;
                    Fail(new TimeoutException("Timed out waiting for SettlementStreamer to additively load Settlement_00_Shelter07."));
                }
                return;
            }

            EditorApplication.update -= WaitAndVerifyPlayMode;

            try
            {
                Check(Application.isPlaying && EditorApplication.isPlaying, "Expected Play Mode");
                VerifyUrpAndSsao("PlayMode");
                VerifyWastelandAtmosphere("PlayMode");

                Check(streamer != null, "Missing SettlementStreamer in Play Mode");
                Check(streamer.IsSettlementLoaded(0), "Expected Settlement 00 (第七避难所) to be additively loaded");
                Scene shelterScene = streamer.GetLoadedScene(0);
                Check(shelterScene.IsValid() && shelterScene.isLoaded, "Loaded Shelter 07 scene handle invalid");
                Check(SceneManager.sceneCount >= 2, $"Expected >= 2 loaded scenes (Master + Shelter07), got {SceneManager.sceneCount}");

                // Verify streamed Shelter 07 slots and integrity in Play Mode
                VerifyShelter07Integrity(shelterScene, "PlayMode");

                var runtime = SocietyRuntime.Current;
                Check(runtime != null && runtime.World != null, "SocietyRuntime.Current not initialized in Play Mode");
                Check(runtime.Summaries != null && runtime.Summaries.Length == 12, "Expected 12 settlement summaries");
                Check(runtime.Markers != null && runtime.Markers.Length == 12, "Expected 12 settlement markers");

                var controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
                var cam = UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>();
                var hud = UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>();
                Check(controller != null && controller.GetComponent<CharacterController>() != null, "Missing ThirdPersonController/CharacterController");
                Check(controller.CharacterModelMount != null, "Missing ThirdPersonController.CharacterModelMount");
                Check(controller.BoundAnimator != null && controller.BoundAnimator.runtimeAnimatorController != null,
                    "Missing Animator or RuntimeAnimatorController on Player");
                Check(cam != null && cam.Target == controller.transform, "ThirdPersonCamera not targeting Player");
                Check(hud != null, "Missing SettlementOverviewHud");

                // Verify Humanoid Animator + walk / run / crouch state transitions in Play Mode
                var cc = controller.GetComponent<CharacterController>();
                var anim = controller.BoundAnimator;
                Vector3 startPos = controller.transform.position;

                // Walk forward along Shelter 07 central hall
                for (int step = 0; step < 8; step++)
                {
                    controller.ApplyMovement(Vector2.up, sprint: false, crouch: false, deltaTime: 0.1f);
                }
                Vector3 walkedPos = controller.transform.position;
                Check(walkedPos.z > startPos.z + 1.2f, $"Player walk did not advance cleanly (startZ={startPos.z:0.00}, walkedZ={walkedPos.z:0.00})");
                Check(!controller.IsSprinting && !controller.IsCrouching, "Expected walking state (not sprinting/crouching)");
                Check(anim.GetFloat("Speed") > 1.5f && !anim.GetBool("IsCrouching") && !anim.GetBool("IsSprinting"),
                    $"Unexpected walk Animator params (Speed={anim.GetFloat("Speed"):0.00})");

                // Sprint forward
                for (int step = 0; step < 8; step++)
                {
                    controller.ApplyMovement(Vector2.up, sprint: true, crouch: false, deltaTime: 0.1f);
                }
                Vector3 ranPos = controller.transform.position;
                Check(ranPos.z > walkedPos.z + 3.0f, $"Player sprint did not advance (walkedZ={walkedPos.z:0.00}, ranZ={ranPos.z:0.00})");
                Check(controller.IsSprinting && !controller.IsCrouching, "Expected sprinting state");
                Check(anim.GetFloat("Speed") > 4.0f && anim.GetBool("IsSprinting"),
                    $"Unexpected sprint Animator params (Speed={anim.GetFloat("Speed"):0.00}, IsSprinting={anim.GetBool("IsSprinting")})");

                // Crouch walk
                for (int step = 0; step < 6; step++)
                {
                    controller.ApplyMovement(Vector2.up, sprint: true, crouch: true, deltaTime: 0.1f);
                }
                Check(controller.IsCrouching && !controller.IsSprinting, "Expected crouching state with sprint suppressed");
                Check(Mathf.Abs(cc.height - controller.CrouchHeight) < 0.05f,
                    $"Expected CharacterController height={controller.CrouchHeight:0.00} while crouched, got {cc.height:0.00}");
                Check(anim.GetBool("IsCrouching") && !anim.GetBool("IsSprinting") && anim.GetFloat("Speed") > 0.8f && anim.GetFloat("Speed") < 2.0f,
                    $"Unexpected crouch Animator params (Speed={anim.GetFloat("Speed"):0.00}, IsCrouching={anim.GetBool("IsCrouching")})");

                // Stand back up
                controller.ApplyMovement(Vector2.zero, sprint: false, crouch: false, deltaTime: 0.1f);
                Check(!controller.IsCrouching && Mathf.Abs(cc.height - controller.StandingHeight) < 0.05f,
                    $"Expected standing height restored ({controller.StandingHeight:0.00}), got {cc.height:0.00}");

                // Verify proximity near Shelter 07 and near Settlement 1 (白桦港)
                runtime.UpdateProximity();
                Check(runtime.NearbySettlementIndex == 0, $"Expected nearby settlement 0 in Shelter 07, got {runtime.NearbySettlementIndex}");
                Check(runtime.GetActiveSummary().Name == "第七避难所", "Expected active settlement 第七避难所");

                var marker1 = runtime.Markers.First(m => m.SettlementIndex == 1);
                cc.enabled = false;
                controller.transform.position = marker1.transform.position + new Vector3(0f, 0.05f, -3.0f);
                cc.enabled = true;
                runtime.UpdateProximity();
                streamer.EvaluateStreaming(true);
                Check(runtime.NearbySettlementIndex == 1, $"Expected nearby settlement 1, got {runtime.NearbySettlementIndex}");
                Check(runtime.GetActiveSummary().Name == "白桦港", "Expected active settlement 白桦港");

                // Verify SettlementOverviewHud OnDestroy cleanup safety using a transient HUD host
                var transientHudGo = new GameObject("TransientHudCleanupTest");
                var transientHud = transientHudGo.AddComponent<SettlementOverviewHud>();
                transientHud.Configure(runtime, controller);
                UnityEngine.Object.DestroyImmediate(transientHudGo);
                Check(transientHud == null, "Transient SettlementOverviewHud did not destroy cleanly");

                Debug.Log($"TinySweet PASS PlayModeScene streamedScenes={SceneManager.sceneCount} " +
                          $"loadedSettlements={streamer.GetLoadedSummaryText()} " +
                          $"walk={startPos.z:0.00}->{walkedPos.z:0.00}->run={ranPos.z:0.00} " +
                          $"crouchHeight={controller.CrouchHeight:0.00} standHeight={controller.StandingHeight:0.00} " +
                          $"marker0=第七避难所 marker1={runtime.GetActiveSummary().Name} activeInputHandler={GetActiveInputHandler()}");

                // Verify Core world + advance + save/load round-trip in Play Mode using project Temp/
                VerifyCoreWorld(runtime.World, "PlayMode");

                string loggedErrors = SessionState.GetString(LogErrorKey, string.Empty);
                Check(string.IsNullOrWhiteSpace(loggedErrors), $"Unexpected runtime error logs:{loggedErrors}");

                SessionState.EraseBool(RunningKey);
                SessionState.EraseString(LogErrorKey);
                Debug.Log("TinySweet PASS ALL_CHECKS_COMPLETE");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }

        private static void VerifyCorePluginsAndGltfFast()
        {
            // Core.dll target framework & location
            Assembly core = typeof(World).Assembly;
            string target = core.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
            string normalizedLoc = (core.Location ?? string.Empty).Replace('\\', '/');
            Check(target == ".NETStandard,Version=v2.1", $"Expected .NETStandard,Version=v2.1, got {target}");
            Check(normalizedLoc.IndexOf("Assets/Plugins/TinySweetCore/Core.dll", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Expected Core.dll under Assets/Plugins/TinySweetCore/, got '{core.Location}'");

            // Confirm Assets/Plugins/ root has zero stale leftover DLLs
            string pluginsRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Plugins"));
            string[] rootDlls = Directory.Exists(pluginsRoot) ? Directory.GetFiles(pluginsRoot, "*.dll") : Array.Empty<string>();
            Check(rootDlls.Length == 0, $"Found stale DLL(s) in Assets/Plugins root: {string.Join(", ", rootDlls.Select(Path.GetFileName))}");

            // Confirm Assets/Plugins/TinySweetCore/ has exact 5 DLLs & SHA-256 matches Core/bin/Release/netstandard2.1/Core.dll when present
            string corePluginsDir = Path.Combine(pluginsRoot, "TinySweetCore");
            string[] coreDlls = Directory.GetFiles(corePluginsDir, "*.dll");
            Check(coreDlls.Length == 5, $"Expected 5 DLLs in Assets/Plugins/TinySweetCore/, found {coreDlls.Length}");

            string pluginCoreDll = Path.Combine(corePluginsDir, "Core.dll");
            string pluginHash = ComputeSha256(pluginCoreDll);
            string adjacentBuildCore = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Core", "bin", "Release", "netstandard2.1", "Core.dll"));
            string hashStatus = "adjacent-not-present";
            if (File.Exists(adjacentBuildCore))
            {
                string buildHash = ComputeSha256(adjacentBuildCore);
                Check(string.Equals(pluginHash, buildHash, StringComparison.OrdinalIgnoreCase),
                    $"Core.dll SHA-256 mismatch: plugin={pluginHash} vs build={buildHash}");
                hashStatus = "MATCH";
            }

            // Verify glTFast package assembly compiles and is loadable
            Assembly gltfAssembly = typeof(GltfImport).Assembly;
            Check(gltfAssembly != null, "glTFast assembly (GltfImport) failed to load");
            using (var probe = new GltfImport(deferAgent: new UninterruptedDeferAgent()))
            {
                Check(probe != null, "Failed to instantiate GLTFast.GltfImport");
            }

            Debug.Log($"TinySweet PASS PluginsAndGltfFast coreTarget={target} coreDir=Assets/Plugins/TinySweetCore " +
                      $"rootLeftoverDlls=0 coreDllCount={coreDlls.Length} coreSha256={pluginHash} buildHash={hashStatus} " +
                      $"glTFast={gltfAssembly.GetName().Name}");
        }

        private static void VerifyBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes;
            Check(scenes != null && scenes.Length >= 2, $"Expected at least 2 scenes in EditorBuildSettings, got {scenes?.Length ?? 0}");
            Check(scenes[0].enabled && scenes[0].path == WorldMapCatalog.MasterScenePath,
                $"Expected BuildSettings[0] = {WorldMapCatalog.MasterScenePath} (enabled), got {scenes[0].path} (enabled={scenes[0].enabled})");
            Check(scenes[1].enabled && scenes[1].path == WorldMapCatalog.Shelter07ScenePath,
                $"Expected BuildSettings[1] = {WorldMapCatalog.Shelter07ScenePath} (enabled), got {scenes[1].path} (enabled={scenes[1].enabled})");

            Debug.Log($"TinySweet PASS BuildSettings [0]={scenes[0].path} [1]={scenes[1].path}");
        }

        private static void VerifyUrpAndSsao(string stage)
        {
            RenderPipelineAsset current = GraphicsSettings.currentRenderPipeline;
            RenderPipelineAsset qualityRp = QualitySettings.renderPipeline;

            Check(current is UniversalRenderPipelineAsset, $"[{stage}] GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset ({current?.GetType().Name ?? "null"})");
            Check(qualityRp is UniversalRenderPipelineAsset, $"[{stage}] QualitySettings.renderPipeline is not UniversalRenderPipelineAsset ({qualityRp?.GetType().Name ?? "null"})");

            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(SceneBuilder.PcRendererPath);
            Check(rendererData != null, $"[{stage}] Could not load {SceneBuilder.PcRendererPath}");

            ScriptableRendererFeature ssao = rendererData.rendererFeatures
                .FirstOrDefault(f => f != null && f.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"));
            Check(ssao != null && ssao.isActive, $"[{stage}] ScreenSpaceAmbientOcclusion missing or inactive on {SceneBuilder.PcRendererPath}");

            Debug.Log($"TinySweet PASS URP_{stage} current={current.name} quality={qualityRp.name} " +
                      $"qualityLevel={QualitySettings.names[QualitySettings.GetQualityLevel()]} ssaoActive={ssao.isActive}");
        }

        private static void VerifyWastelandAtmosphere(string stage)
        {
            Check(RenderSettings.fog, $"[{stage}] Expected RenderSettings.fog == true");

            Volume globalVol = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)
                .FirstOrDefault(v => v != null && v.isGlobal && v.sharedProfile != null);
            Check(globalVol != null, $"[{stage}] Missing Global Volume with sharedProfile");
            Check(globalVol.sharedProfile.name == "WastelandProfile",
                $"[{stage}] Expected Global Volume profile 'WastelandProfile', got '{globalVol.sharedProfile.name}'");

            VolumeProfile profile = globalVol.sharedProfile;
            Check(profile.TryGet(out Tonemapping tone) && tone.active && tone.mode.overrideState && tone.mode.value == TonemappingMode.ACES,
                $"[{stage}] WastelandProfile missing active ACES Tonemapping");
            Check(profile.TryGet(out ColorAdjustments colorAdj) && colorAdj.active && colorAdj.saturation.value < 0f,
                $"[{stage}] WastelandProfile missing active desaturated ColorAdjustments");
            Check(profile.TryGet(out Vignette vignette) && vignette.active && vignette.intensity.value > 0.1f,
                $"[{stage}] WastelandProfile missing active Vignette");
            Check(profile.TryGet(out Bloom bloom) && bloom.active,
                $"[{stage}] WastelandProfile missing active Bloom");

            Camera mainCam = Camera.main;
            Check(mainCam != null, $"[{stage}] Missing Main Camera");
            var urpCam = mainCam.GetComponent<UniversalAdditionalCameraData>();
            Check(urpCam != null && urpCam.renderPostProcessing, $"[{stage}] Main Camera URP post-processing not enabled");

            Debug.Log($"TinySweet PASS Atmosphere_{stage} profile={profile.name} tonemapping={tone.mode.value} " +
                      $"saturation={colorAdj.saturation.value:0.0} vignette={vignette.intensity.value:0.00} " +
                      $"bloom={bloom.intensity.value:0.00} fog={RenderSettings.fog} fogDensity={RenderSettings.fogDensity:0.0000}");
        }

        private static void VerifyMasterSceneIntegrity(Scene scene)
        {
            Check(scene.IsValid() && scene.isLoaded, "WorldMap_Master scene failed to load");
            InspectSceneObjects(scene, out int totalObjects, out int missingScripts, out int errorShaders, out var markers, out _);

            Check(missingScripts == 0, $"Found {missingScripts} missing script(s) in {scene.path}");
            Check(errorShaders == 0, $"Found {errorShaders} missing/error shader(s) in {scene.path}");
            Check(markers.Count == 12, $"Expected 12 SettlementMarker objects, found {markers.Count}");
            Check(UnityEngine.Object.FindFirstObjectByType<SettlementStreamer>() != null, "Missing SettlementStreamer in WorldMap_Master");
            Check(UnityEngine.Object.FindFirstObjectByType<SocietyRuntime>() != null, "Missing SocietyRuntime in WorldMap_Master");
            Check(UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>() != null, "Missing SettlementOverviewHud in WorldMap_Master");
            Check(UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>() != null, "Missing ThirdPersonCamera in WorldMap_Master");

            var controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            Check(controller != null && controller.CharacterModelMount != null, "Missing ThirdPersonController or CharacterModelMount");

            AnimatorController animController = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorBuilder.ControllerPath);
            Check(animController != null, $"Missing AnimatorController at {AnimatorBuilder.ControllerPath}");
            Check(controller.DefaultAnimatorController == animController, "ThirdPersonController.DefaultAnimatorController not wired to Survivor_Humanoid.controller");

            foreach (var req in RequiredAnimatorParams)
            {
                bool found = animController.parameters.Any(p => p.name == req.Name && p.type == req.Type);
                Check(found, $"Survivor_Humanoid.controller missing parameter '{req.Name}' ({req.Type})");
            }

            VerifyWastelandAtmosphere("EditMode");

            Debug.Log($"TinySweet PASS MasterSceneIntegrity scene={scene.path} objects={totalObjects} " +
                      $"missingScripts={missingScripts} errorShaders={errorShaders} markers={markers.Count} " +
                      $"animatorParams={animController.parameters.Length}");
        }

        private static void VerifyShelter07Integrity(Scene scene, string stage)
        {
            Check(scene.IsValid() && scene.isLoaded, $"[{stage}] Settlement_00_Shelter07 scene failed to load");
            InspectSceneObjects(scene, out int totalObjects, out int missingScripts, out int errorShaders, out _, out var slots);

            Check(missingScripts == 0, $"[{stage}] Found {missingScripts} missing script(s) in {scene.path}");
            Check(errorShaders == 0, $"[{stage}] Found {errorShaders} missing/error shader(s) in {scene.path}");

            var slotIds = new HashSet<string>(slots.Select(s => s.SlotId), StringComparer.Ordinal);
            foreach (string requiredId in RequiredShelter07Slots)
            {
                Check(slotIds.Contains(requiredId), $"[{stage}] Missing required ModelSlot '{requiredId}' in {scene.path}");
            }

            Debug.Log($"TinySweet PASS Shelter07Integrity_{stage} scene={scene.path} objects={totalObjects} " +
                      $"missingScripts={missingScripts} errorShaders={errorShaders} modelSlots={slots.Count} " +
                      $"ids=[{string.Join(",", slotIds.OrderBy(x => x, StringComparer.Ordinal))}]");
        }

        private static void InspectSceneObjects(
            Scene scene,
            out int totalObjects,
            out int missingScripts,
            out int errorShaders,
            out List<SettlementMarker> markers,
            out List<ModelSlot> slots)
        {
            totalObjects = 0;
            missingScripts = 0;
            errorShaders = 0;
            markers = new List<SettlementMarker>();
            slots = new List<ModelSlot>();

            int objCount = 0;
            int missingCount = 0;
            int shaderCount = 0;
            var foundMarkers = markers;
            var foundSlots = slots;

            void Inspect(GameObject go)
            {
                objCount++;
                missingCount += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                var renderer = go.GetComponent<Renderer>();
                if (renderer != null)
                {
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                        {
                            shaderCount++;
                        }
                    }
                }

                var marker = go.GetComponent<SettlementMarker>();
                if (marker != null) foundMarkers.Add(marker);

                var slot = go.GetComponent<ModelSlot>();
                if (slot != null) foundSlots.Add(slot);

                foreach (Transform child in go.transform)
                {
                    Inspect(child.gameObject);
                }
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Inspect(root);
            }

            totalObjects = objCount;
            missingScripts = missingCount;
            errorShaders = shaderCount;
        }

        private static void VerifyCoreWorld(World world, string mode)
        {
            Check(world != null && world.Minutes == World.Start && world.People.Length == World.Population,
                $"[{mode}] Unexpected initial world state");

            for (int id = 1; id <= 6; id++)
            {
                var p = world.People[id - 1];
                var profile = world.Profile(id);
                Check(p.Home == 0, $"[{mode}] Resident #{id} expected Home=0, got {p.Home}");
                Check(profile.Name == ExpectedNeighbors[id - 1],
                    $"[{mode}] Resident #{id} expected Name={ExpectedNeighbors[id - 1]}, got {profile.Name}");
            }

            int totalResidents = 0;
            for (int t = 0; t < World.SettlementNames.Count; t++)
            {
                var members = world.People.Where(p => p.Home == t).ToArray();
                totalResidents += members.Length;
                Check(members.Length > 0, $"[{mode}] Settlement {t} has zero residents");
                var sample = world.Profile(members[0].Id);
                Debug.Log($"TinySweet Settlement[{mode}] {t:00} {World.SettlementNames[t]} count={members.Length} " +
                          $"sample=#{sample.Id} {sample.Name} ({sample.District} / {sample.Occupation})");
            }

            Check(totalResidents == World.Population, $"[{mode}] Total residents across 12 settlements = {totalResidents}, expected 1000");

            world.Advance(60);
            Check(world.Minutes == 480 && world.Shifts > 0, $"[{mode}] Advance(60) did not update Minutes/Shifts");

            // Always write smoke temp saves inside the Unity project's Temp/TinySweetSmoke directory and clean up in finally
            string smokeTempDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Temp", "TinySweetSmoke"));
            Directory.CreateDirectory(smokeTempDir);
            string savePath = Path.Combine(smokeTempDir, $"tinysweet-smoke-{mode}.json");

            string digest;
            World loaded;
            bool backup;
            try
            {
                Saves.Save(world, savePath);
                loaded = Saves.Load(savePath, out backup);
                Check(!backup && loaded.Minutes == 480 && loaded.Seed == world.Seed && loaded.People.Length == 1000,
                    $"[{mode}] Primary save reload failed");

                digest = Saves.Digest(loaded);
                Check(digest == Saves.Digest(world), $"[{mode}] Save/load digest mismatch");

                loaded.Advance(10);
                Check(loaded.Minutes == 490 && world.Minutes == 480, $"[{mode}] Loaded world not independent");
            }
            finally
            {
                if (Directory.Exists(smokeTempDir))
                {
                    Directory.Delete(smokeTempDir, true);
                }
            }

            Check(!Directory.Exists(smokeTempDir), $"[{mode}] Failed to clean up {smokeTempDir}");

            Debug.Log($"TinySweet PASS Core_{mode} playing={Application.isPlaying} residents={totalResidents} " +
                      $"neighbors1to6=OK minutes=420->480->{loaded.Minutes} shifts={world.Shifts} backup={backup} " +
                      $"tempCleaned=True digest={digest}");
        }

        private static string ComputeSha256(string filePath)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hash = sha.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", string.Empty);
        }

        private static int GetActiveInputHandler()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (settings == null)
            {
                return -1;
            }

            var so = new SerializedObject(settings);
            var prop = so.FindProperty("activeInputHandler");
            return prop != null ? prop.intValue : -1;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void Fail(Exception error)
        {
            EditorApplication.update -= WaitAndVerifyPlayMode;
            SessionState.EraseBool(RunningKey);
            SessionState.EraseString(LogErrorKey);
            Debug.LogError($"TinySweet FAIL {error}");
            EditorApplication.Exit(1);
        }
    }
}
