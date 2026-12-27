using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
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
    public static partial class CoreSmoke
    {
        private enum PlayPhase
        {
            WaitInitialStream,
            WaitGltfLoad,
            VerifyGltfPersistence,
            WaitStreamerUnload,
            WaitStreamerReload,
            Gameplay
        }

        private const string RunningKey = "TinySweet.CoreSmoke.Running";
        private const string LogErrorKey = "TinySweet.CoreSmoke.Errors";

        private static PlayPhase _phase;
        private static int _phaseFrames;
        private static double _phaseStart;
        private static int _persistFrames;
        private static ModelSlot _gltfTestSlot;
        private static Task<bool> _gltfLoadTask;
        private static string _gltfTempDir;
        private static MeshFilter _loadedGltfMeshFilter;
        private static ThirdPersonController _controller;
        private static SocietyRuntime _runtime;
        private static SettlementStreamer _streamer;
        private static Vector3 _walkStartPos;
        private static Vector3 _walkedPos;
        private static Vector3 _ranPos;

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
            "diesel_generator",
            "concrete_barrier",
            "settlement_sign_07"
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

                // 2. Verify B2 ModelSlotTool path prefix and persistent asset guards
                VerifyModelSlotToolGuards();
                VerifyPaint();
                VerifyPaintImport();

                // 3. Verify active URP pipeline asset & SSAO on PC_Renderer
                VerifyUrpAndSsao("EditMode");

                // 4. Verify EditorBuildSettings scene order (index 0 = WorldMap_Master, index 1 = Settlement_00_Shelter07)
                VerifyBuildSettings();

                // 5. Open WorldMap_Master.unity and verify visual profile, fog, camera, controller, animator, and zero errors
                Scene masterScene = EditorSceneManager.OpenScene(WorldMapCatalog.MasterScenePath, OpenSceneMode.Single);
                VerifyMasterSceneIntegrity(masterScene);

                // 6. Inspect Settlement_00_Shelter07.unity additively in EditMode, then close it so PlayMode tests fresh streaming
                Scene shelterScene = EditorSceneManager.OpenScene(WorldMapCatalog.Shelter07ScenePath, OpenSceneMode.Additive);
                VerifyShelter07Integrity(shelterScene, "EditMode");
                EditorSceneManager.CloseScene(shelterScene, true);

                // 7. Verify Edit Mode Core world creation, 12 settlements, population=1000, Id 1..6, advance & save/load in project Temp/
                VerifyCoreWorld(World.Create(7301), "EditMode");

                // 8. Enter Play Mode to verify additive streaming, B1 GLB retention, B3 AttachCharacterModel, unload/reload, and Core round-trip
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
                _phase = PlayPhase.WaitInitialStream;
                _phaseFrames = 0;
                _persistFrames = 0;
                _gltfTestSlot = null;
                _gltfLoadTask = null;
                _gltfTempDir = null;
                _loadedGltfMeshFilter = null;
                EditorApplication.update += StepPlayModeVerification;
            }
        }

        private static void StepPlayModeVerification()
        {
            try
            {
                if (_phaseFrames++ == 0) _phaseStart = EditorApplication.timeSinceStartup;

                switch (_phase)
                {
                    case PlayPhase.WaitInitialStream:
                        RunInitialStreamPhase();
                        break;
                    case PlayPhase.WaitGltfLoad:
                        RunWaitGltfLoadPhase();
                        break;
                    case PlayPhase.VerifyGltfPersistence:
                        RunVerifyGltfPersistencePhase();
                        break;
                    case PlayPhase.WaitStreamerUnload:
                        RunWaitStreamerUnloadPhase();
                        break;
                    case PlayPhase.WaitStreamerReload:
                        RunWaitStreamerReloadPhase();
                        break;
                    case PlayPhase.Gameplay:
                        if (_lastFrame == Time.frameCount) return;
                        _lastFrame = Time.frameCount;
                        if (!_gameplay.MoveNext()) Finish();
                        break;
                }
            }
            catch (Exception error)
            {
                CleanupGltfTempDir();
                Fail(error);
            }
        }

        private static void RunInitialStreamPhase()
        {
            _streamer = SettlementStreamer.Current != null
                ? SettlementStreamer.Current
                : UnityEngine.Object.FindFirstObjectByType<SettlementStreamer>();

            if (_phaseFrames < 4 || (_streamer != null && (!_streamer.IsSettlementLoaded(0) || _streamer.IsBusy)))
            {
                if (EditorApplication.timeSinceStartup - _phaseStart > 30)
                {
                    throw new TimeoutException("Timed out waiting for SettlementStreamer to additively load Settlement_00_Shelter07.");
                }
                return;
            }

            Check(Application.isPlaying && EditorApplication.isPlaying, "Expected Play Mode");
            VerifyUrpAndSsao("PlayMode");
            VerifyWastelandAtmosphere("PlayMode");

            Check(_streamer != null, "Missing SettlementStreamer in Play Mode");
            Check(_streamer.IsSettlementLoaded(0), "Expected Settlement 00 (第七避难所) to be additively loaded");
            Scene shelterScene = _streamer.GetLoadedScene(0);
            Check(shelterScene.IsValid() && shelterScene.isLoaded, "Loaded Shelter 07 scene handle invalid");
            Check(SceneManager.sceneCount >= 2, $"Expected >= 2 loaded scenes (Master + Shelter07), got {SceneManager.sceneCount}");

            VerifyShelter07Integrity(shelterScene, "PlayMode");

            _runtime = SocietyRuntime.Current;
            Check(_runtime != null && _runtime.World != null, "SocietyRuntime.Current not initialized in Play Mode");
            Check(_runtime.Summaries != null && _runtime.Summaries.Length == 12, "Expected 12 settlement summaries");
            Check(_runtime.Markers != null && _runtime.Markers.Length == 12, "Expected 12 settlement markers");

            _controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            var cam = UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>();
            var hud = UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>();
            Check(_controller != null && _controller.GetComponent<CharacterController>() != null, "Missing ThirdPersonController/CharacterController");
            Check(_controller.CharacterModelMount != null, "Missing ThirdPersonController.CharacterModelMount");
            Check(_controller.BoundAnimator != null && _controller.BoundAnimator.runtimeAnimatorController != null,
                "Missing Animator or RuntimeAnimatorController on Player");
            Check(cam != null && cam.Target == _controller.transform, "ThirdPersonCamera not targeting Player");
            Check(hud != null, "Missing SettlementOverviewHud");

            // Verify Humanoid Animator + walk / run / crouch state transitions in Play Mode
            var cc = _controller.GetComponent<CharacterController>();
            var anim = _controller.BoundAnimator;
            _walkStartPos = _controller.transform.position;

            for (int step = 0; step < 8; step++)
            {
                _controller.ApplyMovement(Vector2.up, sprint: false, crouch: false, deltaTime: 0.1f);
            }
            _walkedPos = _controller.transform.position;
            Check(_walkedPos.z > _walkStartPos.z + 1.2f, $"Player walk did not advance cleanly (startZ={_walkStartPos.z:0.00}, walkedZ={_walkedPos.z:0.00})");
            Check(!_controller.IsSprinting && !_controller.IsCrouching, "Expected walking state (not sprinting/crouching)");
            Check(anim.GetFloat("Speed") > 1.5f && !anim.GetBool("IsCrouching") && !anim.GetBool("IsSprinting"),
                $"Unexpected walk Animator params (Speed={anim.GetFloat("Speed"):0.00})");

            for (int step = 0; step < 8; step++)
            {
                _controller.ApplyMovement(Vector2.up, sprint: true, crouch: false, deltaTime: 0.1f);
            }
            _ranPos = _controller.transform.position;
            Check(_ranPos.z > _walkedPos.z + 3.0f, $"Player sprint did not advance (walkedZ={_walkedPos.z:0.00}, ranZ={_ranPos.z:0.00})");
            Check(_controller.IsSprinting && !_controller.IsCrouching, "Expected sprinting state");
            Check(anim.GetFloat("Speed") > 4.0f && anim.GetBool("IsSprinting"),
                $"Unexpected sprint Animator params (Speed={anim.GetFloat("Speed"):0.00}, IsSprinting={anim.GetBool("IsSprinting")})");

            for (int step = 0; step < 6; step++)
            {
                _controller.ApplyMovement(Vector2.up, sprint: true, crouch: true, deltaTime: 0.1f);
            }
            Check(_controller.IsCrouching && !_controller.IsSprinting, "Expected crouching state with sprint suppressed");
            Check(Mathf.Abs(cc.height - _controller.CrouchHeight) < 0.05f,
                $"Expected CharacterController height={_controller.CrouchHeight:0.00} while crouched, got {cc.height:0.00}");
            Check(anim.GetBool("IsCrouching") && !anim.GetBool("IsSprinting") && anim.GetFloat("Speed") > 0.8f && anim.GetFloat("Speed") < 2.0f,
                $"Unexpected crouch Animator params (Speed={anim.GetFloat("Speed"):0.00}, IsCrouching={anim.GetBool("IsCrouching")})");

            _controller.ApplyMovement(Vector2.zero, sprint: false, crouch: false, deltaTime: 0.1f);
            Check(!_controller.IsCrouching && Mathf.Abs(cc.height - _controller.StandingHeight) < 0.05f,
                $"Expected standing height restored ({_controller.StandingHeight:0.00}), got {cc.height:0.00}");

            // B3 anti-regression check: AttachCharacterModel disables root Animator and resets transform.localScale
            if (_controller.BoundAnimator.isHuman)
            {
                Check(!_controller.GetComponent<Animator>().enabled && _controller.BoundAnimator.avatar.isValid,
                    "Mixamo avatar/root conflict");
                var rig = _controller.BoundAnimator.runtimeAnimatorController as AnimatorController;
                Check(rig && rig.layers[0].stateMachine.states.Count(s => s.state.iKOnFeet) >= 2,
                    "Locomotion Foot IK unavailable");
                var cycles = rig.animationClips.Distinct().Where(clip =>
                    !AssetDatabase.GetAssetPath(clip).ToLowerInvariant().Contains("jump")).ToArray();
                Check(cycles.Length >= 4 && cycles.All(clip => AnimationUtility.GetAnimationClipSettings(clip).loopTime &&
                    AnimationUtility.GetAnimationClipSettings(clip).loopBlend), "Loop Pose unavailable");
                Debug.Log($"TinySweet PASS Mixamo mounted human avatar valid FootIK=2 LoopPose={cycles.Length} before B3");
                _controller.DetachCharacterModel();
            }
            VerifyAttachCharacterModelBehavior(_controller);

            _runtime.UpdateProximity();
            Check(_runtime.NearbySettlementIndex == 0, $"Expected nearby settlement 0 in Shelter 07, got {_runtime.NearbySettlementIndex}");
            Check(_runtime.GetActiveSummary().Name == "第七避难所", "Expected active settlement 第七避难所");

            // Start B1 anti-regression check: write minimal valid embedded .glb into project Temp/TinySweetSmoke and load via ModelSlot
            _gltfTestSlot = UnityEngine.Object.FindObjectsByType<ModelSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s != null && s.SlotId == "supply_crate");
            Check(_gltfTestSlot != null, "Could not locate supply_crate ModelSlot for B1 runtime GLB test");

            _gltfTempDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "TinySweetSmoke-" + Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(_gltfTempDir);
            string glbPath = Path.Combine(_gltfTempDir, "smoke-tri.glb");
            File.WriteAllBytes(glbPath, BuildMinimalValidTriangleGlb());

            string glbUri = new Uri(glbPath).AbsoluteUri;
            _gltfLoadTask = _gltfTestSlot.LoadRuntimeGltfAsync(glbUri);
            _phase = PlayPhase.WaitGltfLoad;
            _phaseFrames = 0;
        }

        private static void RunWaitGltfLoadPhase()
        {
            if (_gltfLoadTask == null || !_gltfLoadTask.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup - _phaseStart > 30)
                {
                    throw new TimeoutException("Timed out waiting for ModelSlot.LoadRuntimeGltfAsync in Play Mode.");
                }
                return;
            }

            Check(!_gltfLoadTask.IsFaulted && !_gltfLoadTask.IsCanceled && _gltfLoadTask.Result,
                $"ModelSlot.LoadRuntimeGltfAsync failed (status={_gltfLoadTask.Status}, fault={_gltfLoadTask.Exception?.Message})");
            Check(_gltfTestSlot.IsReplaced && _gltfTestSlot.HasOwnedRuntimeGltf,
                "Expected ModelSlot.IsReplaced and HasOwnedRuntimeGltf == true after LoadRuntimeGltfAsync");

            _loadedGltfMeshFilter = _gltfTestSlot.CustomModelRoot.GetComponentInChildren<MeshFilter>(true);
            Check(_loadedGltfMeshFilter != null && _loadedGltfMeshFilter.sharedMesh != null && _loadedGltfMeshFilter.sharedMesh.vertexCount == 3,
                "Loaded GLB missing live MeshFilter/sharedMesh immediately after LoadRuntimeGltfAsync (B1 regression)");

            _persistFrames = 0;
            _phase = PlayPhase.VerifyGltfPersistence;
            _phaseFrames = 0;
        }

        private static void RunVerifyGltfPersistencePhase()
        {
            _persistFrames++;
            if (_persistFrames < 3)
            {
                return;
            }

            // Prove GltfImport was NOT prematurely disposed and mesh survives across subsequent PlayMode frames
            Check(_loadedGltfMeshFilter != null && _loadedGltfMeshFilter.sharedMesh != null && _loadedGltfMeshFilter.sharedMesh.vertexCount == 3,
                "Loaded GLB sharedMesh was destroyed on subsequent PlayMode frames (B1 regression)");
            int vertices = _loadedGltfMeshFilter.sharedMesh.vertexCount;

            _gltfTestSlot.ClearReplacement();
            Check(!_gltfTestSlot.HasOwnedRuntimeGltf, "Expected ClearReplacement() to dispose and clear _runtimeGltf");

            CleanupGltfTempDir();
            Check(!Directory.Exists(_gltfTempDir), $"Failed to clean up GLB temp dir {_gltfTempDir}");

            Debug.Log($"TinySweet PASS B1_RuntimeGltfRetention vertexCount={vertices} persistedFrames={_persistFrames} clearedOwnedGltf=True tempCleaned=True");

            // Move player to Settlement 1 (白桦港, >185m from origin) to test proximity & additive unload
            var marker1 = _runtime.Markers.First(m => m.SettlementIndex == 1);
            var cc = _controller.GetComponent<CharacterController>();
            cc.enabled = false;
            _controller.transform.position = marker1.transform.position + new Vector3(0f, 0.05f, -3.0f);
            cc.enabled = true;
            _runtime.UpdateProximity();
            Check(_runtime.NearbySettlementIndex == 1, $"Expected nearby settlement 1, got {_runtime.NearbySettlementIndex}");
            Check(_runtime.GetActiveSummary().Name == "白桦港", "Expected active settlement 白桦港");

            _streamer.EvaluateStreaming();
            _phase = PlayPhase.WaitStreamerUnload;
            _phaseFrames = 0;
        }

        private static void RunWaitStreamerUnloadPhase()
        {
            if (_streamer.IsBusy || _streamer.IsSettlementLoaded(0) || SceneManager.sceneCount != 1)
            {
                if (EditorApplication.timeSinceStartup - _phaseStart > 30)
                {
                    throw new TimeoutException(
                        $"Timed out waiting for SettlementStreamer unload (busy={_streamer.IsBusy}, loaded0={_streamer.IsSettlementLoaded(0)}, sceneCount={SceneManager.sceneCount}).");
                }
                return;
            }

            Check(!_streamer.IsSettlementLoaded(0) && SceneManager.sceneCount == 1,
                "Expected Settlement 00 unloaded and SceneManager.sceneCount == 1");

            Check(ShelterInterior.Current == null, "Stale shelter bindings after unload");
            // Teleport player back to origin (0, 0.05, 0) and verify additive reload completes cleanly
            var cc = _controller.GetComponent<CharacterController>();
            cc.enabled = false;
            _controller.transform.position = new Vector3(0f, 0.05f, 0f);
            cc.enabled = true;
            _runtime.UpdateProximity();
            _streamer.EvaluateStreaming();

            _phase = PlayPhase.WaitStreamerReload;
            _phaseFrames = 0;
        }

        private static void RunWaitStreamerReloadPhase()
        {
            if (_streamer.IsBusy || !_streamer.IsSettlementLoaded(0) || SceneManager.sceneCount < 2)
            {
                if (EditorApplication.timeSinceStartup - _phaseStart > 30)
                {
                    throw new TimeoutException(
                        $"Timed out waiting for SettlementStreamer reload (busy={_streamer.IsBusy}, loaded0={_streamer.IsSettlementLoaded(0)}, sceneCount={SceneManager.sceneCount}).");
                }
                return;
            }

            Check(_streamer.IsSettlementLoaded(0) && SceneManager.sceneCount >= 2,
                "Expected Settlement 00 reloaded cleanly");
            Debug.Log($"TinySweet PASS StreamerUnloadReloadCycle unloadedScenes=1 reloadedScenes={SceneManager.sceneCount} isLoaded0={_streamer.IsSettlementLoaded(0)}");

            // Verify SettlementOverviewHud OnDestroy cleanup safety using a transient HUD host
            var transientHudGo = new GameObject("TransientHudCleanupTest");
            var transientHud = transientHudGo.AddComponent<SettlementOverviewHud>();
            transientHud.Configure(_runtime, _controller);
            transientHud.HandleKey(UnityEngine.InputSystem.Key.Tab);
            Check(!_controller.enabled, "Transient panel failed to pause movement");
            UnityEngine.Object.DestroyImmediate(transientHudGo);
            Check(transientHud == null && _controller.enabled, "Transient HUD did not release movement");
            Debug.Log("TinySweet PASS HudDestroy panelClosed=True movementRestored=True");

            Debug.Log($"TinySweet PASS PlayModeScene streamedScenes={SceneManager.sceneCount} " +
                      $"loadedSettlements={_streamer.GetLoadedSummaryText()} " +
                      $"walk={_walkStartPos.z:0.00}->{_walkedPos.z:0.00}->run={_ranPos.z:0.00} " +
                      $"crouchHeight={_controller.CrouchHeight:0.00} standHeight={_controller.StandingHeight:0.00} " +
                      $"marker0=第七避难所 marker1=白桦港 activeInputHandler={GetActiveInputHandler()}");

            // Verify Core world + advance + save/load round-trip in Play Mode using project Temp/
            VerifyCoreWorld(_runtime.World, "PlayMode");

            _runtime.InitializeWorld(7301);
            _gameplay = VerifyGameplay();
            _phase = PlayPhase.Gameplay;
        }

        private static void Finish()
        {
            EditorApplication.update -= StepPlayModeVerification;
            string loggedErrors = SessionState.GetString(LogErrorKey, string.Empty);
            Check(string.IsNullOrWhiteSpace(loggedErrors), $"Unexpected runtime error logs:{loggedErrors}");

            SessionState.EraseBool(RunningKey);
            SessionState.EraseString(LogErrorKey);
            Debug.Log("TinySweet PASS ALL_CHECKS_COMPLETE");
            EditorApplication.Exit(0);
        }

        private static void VerifyModelSlotToolGuards()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string siblingBypassPath = Path.Combine(projectRoot, "AssetsBackup", "x.glb");
            string validAssetPath = Path.Combine(Application.dataPath, "Models", "Shelter07", "gate_07.glb");

            Check(!ModelSlotTool.IsUnderAssetsFolder(siblingBypassPath, Application.dataPath),
                $"B2 regression: sibling directory '{siblingBypassPath}' bypassed Assets/ prefix check");
            Check(!ModelSlotTool.IsUnderAssetsFolder(Application.dataPath, Application.dataPath),
                "B2 regression: bare Assets root should not be accepted as a file asset");
            Check(ModelSlotTool.TryConvertFullPathToAssetPath(validAssetPath, Application.dataPath, out string relPath) &&
                  relPath == "Assets/Models/Shelter07/gate_07.glb",
                $"B2 regression: valid Assets path failed conversion (got '{relPath}')");

            var tempSceneObj = new GameObject("TempSceneObjectGuardProbe");
            try
            {
                Check(!ModelSlotTool.IsPersistentModelAsset(tempSceneObj),
                    "B2 regression: scene GameObject should be rejected by IsPersistentModelAsset");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempSceneObj);
            }

            Debug.Log("TinySweet PASS B2_ModelSlotToolGuards assetsBackupRejected=True validAssetAccepted=True sceneObjRejected=True");
        }

        private static void VerifyAttachCharacterModelBehavior(ThirdPersonController controller)
        {
            Animator rootAnim = controller.GetComponent<Animator>();
            Check(rootAnim != null && rootAnim.enabled, "Expected enabled root Animator on Player before AttachCharacterModel");

            controller.transform.localScale = new Vector3(1f, 1.02f, 1f);
            var mockChar = new GameObject("SmokeAttachedCharacter");
            var childAnim = mockChar.AddComponent<Animator>();

            bool attached = controller.AttachCharacterModel(mockChar);
            Check(attached, "AttachCharacterModel returned false");
            Check(!rootAnim.enabled, "B3 regression: root Animator remained enabled after AttachCharacterModel");
            Check(controller.transform.localScale == Vector3.one,
                $"B3 regression: Player localScale was not reset to Vector3.one (got {controller.transform.localScale})");
            Check(controller.BoundAnimator == childAnim, "Expected BoundAnimator to point to attached child Animator");
            Check(childAnim.runtimeAnimatorController == controller.DefaultAnimatorController,
                "Expected attached child Animator to receive DefaultAnimatorController");
            Check(controller.FallbackVisualRoot == null || !controller.FallbackVisualRoot.gameObject.activeSelf,
                "Expected FallbackVisualRoot to be hidden after AttachCharacterModel");

            controller.DetachCharacterModel();
            Check(rootAnim.enabled && controller.BoundAnimator == rootAnim,
                "Expected DetachCharacterModel to re-enable and rebind root Animator");
            Check(controller.FallbackVisualRoot == null || controller.FallbackVisualRoot.gameObject.activeSelf,
                "Expected DetachCharacterModel to restore FallbackVisualRoot");

            Debug.Log("TinySweet PASS B3_AttachCharacterModel rootAnimatorDisabled=True scaleReset=True childAnimatorBound=True detachRestored=True");
        }

        /// <summary>
        /// Builds a spec-compliant minimal glTF 2.0 binary (.glb) containing a single 3-vertex triangle mesh.
        /// </summary>
        private static byte[] BuildMinimalValidTriangleGlb()
        {
            // 3 float3 vertices (36 bytes) + 3 ushort indices (6 bytes) + 2 padding bytes = 44 bytes (4-byte aligned)
            byte[] bin = new byte[44];
            float[] positions =
            {
                0f, 0f, 0f,
                1f, 0f, 0f,
                0f, 1f, 0f
            };
            Buffer.BlockCopy(positions, 0, bin, 0, 36);
            ushort[] indices = { 0, 1, 2 };
            Buffer.BlockCopy(indices, 0, bin, 36, 6);

            const string json =
                "{\"asset\":{\"version\":\"2.0\"}," +
                "\"scene\":0," +
                "\"scenes\":[{\"nodes\":[0]}]," +
                "\"nodes\":[{\"mesh\":0,\"name\":\"SmokeTri\"}]," +
                "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"indices\":1}]}]," +
                "\"buffers\":[{\"byteLength\":44}]," +
                "\"bufferViews\":[" +
                    "{\"buffer\":0,\"byteOffset\":0,\"byteLength\":36,\"target\":34962}," +
                    "{\"buffer\":0,\"byteOffset\":36,\"byteLength\":6,\"target\":34963}" +
                "]," +
                "\"accessors\":[" +
                    "{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\",\"min\":[0,0,0],\"max\":[1,1,0]}," +
                    "{\"bufferView\":1,\"componentType\":5123,\"count\":3,\"type\":\"SCALAR\",\"min\":[0],\"max\":[2]}" +
                "]}";

            return WriteGlb(json, bin);
        }

        private static byte[] WriteGlb(string json, byte[] bin)
        {
            byte[] rawJson = Encoding.UTF8.GetBytes(json);
            int paddedJsonLen = (rawJson.Length + 3) & ~3;
            byte[] jsonChunk = new byte[paddedJsonLen];
            Buffer.BlockCopy(rawJson, 0, jsonChunk, 0, rawJson.Length);
            for (int i = rawJson.Length; i < paddedJsonLen; i++)
            {
                jsonChunk[i] = 0x20; // space padding per glTF 2.0 spec
            }

            int totalLength = 12 + 8 + jsonChunk.Length + 8 + bin.Length;
            using var ms = new MemoryStream(totalLength);
            using var bw = new BinaryWriter(ms);

            // GLB header
            bw.Write(0x46546C67u); // "glTF"
            bw.Write(2u);          // version 2
            bw.Write((uint)totalLength);

            // JSON chunk
            bw.Write((uint)jsonChunk.Length);
            bw.Write(0x4E4F534Au); // "JSON"
            bw.Write(jsonChunk);

            // BIN chunk
            bw.Write((uint)bin.Length);
            bw.Write(0x004E4942u); // "BIN\0"
            bw.Write(bin);

            return ms.ToArray();
        }

        private static void CleanupGltfTempDir()
        {
            if (!string.IsNullOrWhiteSpace(_gltfTempDir) && Directory.Exists(_gltfTempDir))
            {
                Directory.Delete(_gltfTempDir, true);
            }
        }

        private static void VerifyCorePluginsAndGltfFast()
        {
            Assembly core = typeof(World).Assembly;
            string target = core.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
            string normalizedLoc = (core.Location ?? string.Empty).Replace('\\', '/');
            Check(target == ".NETStandard,Version=v2.1", $"Expected .NETStandard,Version=v2.1, got {target}");
            Check(normalizedLoc.IndexOf("Assets/Plugins/TinySweetCore/Core.dll", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Expected Core.dll under Assets/Plugins/TinySweetCore/, got '{core.Location}'");

            string pluginsRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Plugins"));
            string[] rootDlls = Directory.Exists(pluginsRoot) ? Directory.GetFiles(pluginsRoot, "*.dll") : Array.Empty<string>();
            Check(rootDlls.Length == 0, $"Found stale DLL(s) in Assets/Plugins root: {string.Join(", ", rootDlls.Select(Path.GetFileName))}");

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

            var interior = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<ShelterInterior>()).Single();
            VerifyNeighborhood(interior, stage);
            Check(interior.IsBound && interior.Market.x > 8 && interior.Entrance.z < -8 && interior.Bedside.z < -10,
                "Missing or misplaced Shelter07 interactions");
            var gate = slots.Single(s => s.SlotId == "gate_07");
            if (gate.IsReplaced && gate.CustomModelRoot.GetComponentsInChildren<Renderer>().Length == 1 && gate.FitToPlaceholderBounds)
            {
                foreach (var part in gate.CustomModelRoot.GetComponentsInChildren<Renderer>())
                {
                    var bounds = part.bounds;
                    if (bounds.size.x <= 2.25f && bounds.size.y <= 2.05f)
                        Check(Mathf.Abs(bounds.center.x - gate.transform.position.x) - bounds.extents.x >= 1.45f,
                            "Small gate panel obstructs passage");
                }
            }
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
            string smokeTempDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "TinySweetSmoke-" + Guid.NewGuid().ToString("N")));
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
            EditorApplication.update -= StepPlayModeVerification;
            SessionState.EraseBool(RunningKey);
            SessionState.EraseString(LogErrorKey);
            Debug.LogError($"TinySweet FAIL {error}");
            EditorApplication.Exit(1);
        }
    }
}
