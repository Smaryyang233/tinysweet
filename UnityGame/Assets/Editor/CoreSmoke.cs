using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using TinySweet.Sim;
using UnityEditor;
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

                // 1. Verify Core.dll target framework
                Assembly core = typeof(World).Assembly;
                string target = core.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
                Debug.Log($"TinySweet Core target={target} location={core.Location}");
                Check(target == ".NETStandard,Version=v2.1", $"Expected .NETStandard,Version=v2.1, got {target}");

                // 2. Verify active URP pipeline asset
                VerifyUrp("EditMode");

                // 3. Open startup scene and verify zero missing scripts & all expected scene objects
                Scene scene = EditorSceneManager.OpenScene(SceneBuilder.StartupScenePath, OpenSceneMode.Single);
                VerifyStartupSceneIntegrity(scene);

                // 4. Verify Edit Mode Core world creation, 12 settlements, population=1000, Id 1..6, advance & save/load
                VerifyCoreWorld(World.Create(7301), "EditMode");

                // 5. Enter Play Mode to verify runtime startup scene, third-person movement, proximity HUD, advance & save/load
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
            if (_playFrames < 3)
            {
                return;
            }

            EditorApplication.update -= WaitAndVerifyPlayMode;

            try
            {
                Check(Application.isPlaying && EditorApplication.isPlaying, "Expected Play Mode");
                VerifyUrp("PlayMode");

                var runtime = SocietyRuntime.Current;
                Check(runtime != null && runtime.World != null, "SocietyRuntime.Current not initialized in Play Mode");
                Check(runtime.Summaries != null && runtime.Summaries.Length == 12, "Expected 12 settlement summaries");
                Check(runtime.Markers != null && runtime.Markers.Length == 12, "Expected 12 settlement markers");

                var controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
                var cam = UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>();
                var hud = UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>();
                Check(controller != null && controller.GetComponent<CharacterController>() != null, "Missing ThirdPersonController/CharacterController");
                Check(cam != null && cam.Target == controller.transform, "ThirdPersonCamera not targeting Player");
                Check(hud != null, "Missing SettlementOverviewHud");

                // Verify simulated third-person walk toward Settlement 0 (0, 0, 9) updates proximity highlight
                Vector3 startPos = controller.transform.position;
                for (int step = 0; step < 12; step++)
                {
                    controller.ApplyMovement(Vector2.up, true, 0.1f);
                }
                Vector3 walkedPos = controller.transform.position;
                Check(walkedPos.z > startPos.z + 4.0f, $"Player did not advance forward (startZ={startPos.z:0.00}, walkedZ={walkedPos.z:0.00})");
                runtime.UpdateProximity();
                Check(runtime.NearbySettlementIndex == 0, $"Expected nearby settlement 0 after walking forward, got {runtime.NearbySettlementIndex}");
                Check(runtime.GetActiveSummary().Name == "第七避难所", "Expected active settlement 第七避难所");

                // Verify moving near Settlement 1 (白桦港) switches active/nearby settlement
                var marker1 = runtime.Markers.First(m => m.SettlementIndex == 1);
                var cc = controller.GetComponent<CharacterController>();
                cc.enabled = false;
                controller.transform.position = marker1.transform.position + new Vector3(0f, 0.05f, -1.5f);
                cc.enabled = true;
                runtime.UpdateProximity();
                Check(runtime.NearbySettlementIndex == 1, $"Expected nearby settlement 1, got {runtime.NearbySettlementIndex}");
                Check(runtime.GetActiveSummary().Name == "白桦港", "Expected active settlement 白桦港");

                Debug.Log($"TinySweet PASS PlayModeScene playerStart={startPos} playerWalked={walkedPos} " +
                          $"marker0=第七避难所 marker1={runtime.GetActiveSummary().Name} activeInputHandler={GetActiveInputHandler()}");

                // Verify Core world + advance + save/load round-trip in Play Mode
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

        private static void VerifyUrp(string stage)
        {
            RenderPipelineAsset current = GraphicsSettings.currentRenderPipeline;
            RenderPipelineAsset defaultRp = GraphicsSettings.defaultRenderPipeline;
            RenderPipelineAsset qualityRp = QualitySettings.renderPipeline;

            Check(current is UniversalRenderPipelineAsset, $"[{stage}] GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset ({current?.GetType().Name ?? "null"})");
            Check(qualityRp is UniversalRenderPipelineAsset, $"[{stage}] QualitySettings.renderPipeline is not UniversalRenderPipelineAsset ({qualityRp?.GetType().Name ?? "null"})");

            Debug.Log($"TinySweet PASS URP_{stage} current={current.name} ({current.GetType().Name}) " +
                      $"default={defaultRp?.name ?? "null"} quality={qualityRp.name} qualityLevel={QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }

        private static void VerifyStartupSceneIntegrity(Scene scene)
        {
            Check(scene.IsValid() && scene.isLoaded, "Startup scene failed to load");
            int totalObjects = 0;
            int missingScripts = 0;
            int errorShaders = 0;
            var markers = new List<SettlementMarker>();

            void Inspect(GameObject go)
            {
                totalObjects++;
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);

                var renderer = go.GetComponent<Renderer>();
                if (renderer != null)
                {
                    foreach (var mat in renderer.sharedMaterials)
                    {
                        if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                        {
                            errorShaders++;
                        }
                    }
                }

                var marker = go.GetComponent<SettlementMarker>();
                if (marker != null)
                {
                    markers.Add(marker);
                }

                foreach (Transform child in go.transform)
                {
                    Inspect(child.gameObject);
                }
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Inspect(root);
            }

            Check(missingScripts == 0, $"Found {missingScripts} missing script component(s) in {scene.path}");
            Check(errorShaders == 0, $"Found {errorShaders} missing/error shader material(s) in {scene.path}");
            Check(markers.Count == 12, $"Expected 12 SettlementMarker objects, found {markers.Count}");
            Check(UnityEngine.Object.FindFirstObjectByType<SocietyRuntime>() != null, "Missing SocietyRuntime in startup scene");
            Check(UnityEngine.Object.FindFirstObjectByType<SettlementOverviewHud>() != null, "Missing SettlementOverviewHud in startup scene");
            Check(UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>() != null, "Missing ThirdPersonController in startup scene");
            Check(UnityEngine.Object.FindFirstObjectByType<ThirdPersonCamera>() != null, "Missing ThirdPersonCamera in startup scene");

            Debug.Log($"TinySweet PASS SceneIntegrity scene={scene.path} objects={totalObjects} missingScripts={missingScripts} errorShaders={errorShaders} markers={markers.Count}");
        }

        private static void VerifyCoreWorld(World world, string mode)
        {
            Check(world != null && world.Minutes == World.Start && world.People.Length == World.Population,
                $"[{mode}] Unexpected initial world state");

            // Verify Id 1..6 fixed neighbors in settlement 0
            for (int id = 1; id <= 6; id++)
            {
                var p = world.People[id - 1];
                var profile = world.Profile(id);
                Check(p.Home == 0, $"[{mode}] Resident #{id} expected Home=0, got {p.Home}");
                Check(profile.Name == ExpectedNeighbors[id - 1],
                    $"[{mode}] Resident #{id} expected Name={ExpectedNeighbors[id - 1]}, got {profile.Name}");
            }

            // Summarize and log all 12 settlements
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

            // Advance simulation & verify save/load round-trip
            world.Advance(60);
            Check(world.Minutes == 480 && world.Shifts > 0, $"[{mode}] Advance(60) did not update Minutes/Shifts");

            string tempDir = Environment.GetEnvironmentVariable("TEMP");
            if (string.IsNullOrWhiteSpace(tempDir))
            {
                tempDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp"));
            }
            string savePath = Path.GetFullPath(Path.Combine(tempDir, $"tinysweet-smoke-{mode}.json"));
            Saves.Save(world, savePath);
            World loaded = Saves.Load(savePath, out bool backup);
            Check(!backup && loaded.Minutes == 480 && loaded.Seed == world.Seed && loaded.People.Length == 1000,
                $"[{mode}] Primary save reload failed");

            string digest = Saves.Digest(loaded);
            Check(digest == Saves.Digest(world), $"[{mode}] Save/load digest mismatch");

            loaded.Advance(10);
            Check(loaded.Minutes == 490 && world.Minutes == 480, $"[{mode}] Loaded world not independent");

            Debug.Log($"TinySweet PASS Core_{mode} playing={Application.isPlaying} residents={totalResidents} " +
                      $"neighbors1to6=OK minutes=420->480->{loaded.Minutes} shifts={world.Shifts} backup={backup} digest={digest}");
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
