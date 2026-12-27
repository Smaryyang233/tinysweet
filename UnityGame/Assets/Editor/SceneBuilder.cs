using System;
using System.Collections.Generic;
using TinySweet.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinySweet.UnityGame.Editor
{
    public static class SceneBuilder
    {
        public const string StartupScenePath = "Assets/Scenes/SampleScene.unity";
        private const string MaterialsFolder = "Assets/Materials";

        private static readonly Color[] SettlementColors =
        {
            new Color(0.92f, 0.36f, 0.28f, 1f), // 0 第七避难所
            new Color(0.24f, 0.62f, 0.88f, 1f), // 1 白桦港
            new Color(0.76f, 0.48f, 0.22f, 1f), // 2 锈铁镇
            new Color(0.32f, 0.72f, 0.36f, 1f), // 3 河谷农场
            new Color(0.58f, 0.82f, 0.94f, 1f), // 4 冻土站
            new Color(0.86f, 0.68f, 0.30f, 1f), // 5 风车坡
            new Color(0.84f, 0.42f, 0.24f, 1f), // 6 红砂驿
            new Color(0.20f, 0.72f, 0.76f, 1f), // 7 海盐岬
            new Color(0.90f, 0.76f, 0.38f, 1f), // 8 星漠绿洲
            new Color(0.78f, 0.50f, 0.28f, 1f), // 9 青铜市
            new Color(0.36f, 0.58f, 0.44f, 1f), // 10 松岭堡
            new Color(0.84f, 0.58f, 0.20f, 1f)  // 11 金合欢营
        };

        [MenuItem("Tools/TinySweet/Rebuild Startup Scene")]
        public static void BuildAndSaveStartupScene()
        {
            try
            {
                BuildSceneInternal();
                Debug.Log($"TinySweet SceneBuilder PASS: saved {StartupScenePath}");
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

        private static void BuildSceneInternal()
        {
            EnsureFolder(MaterialsFolder);

            Material groundMat = CreateOrUpdateMaterial($"{MaterialsFolder}/Ground_URP.mat", new Color(0.24f, 0.28f, 0.26f, 1f), 0.15f);
            Material plazaMat = CreateOrUpdateMaterial($"{MaterialsFolder}/Plaza_URP.mat", new Color(0.34f, 0.36f, 0.38f, 1f), 0.2f);
            Material playerBodyMat = CreateOrUpdateMaterial($"{MaterialsFolder}/PlayerBody_URP.mat", new Color(0.22f, 0.52f, 0.76f, 1f), 0.25f);
            Material playerHeadMat = CreateOrUpdateMaterial($"{MaterialsFolder}/PlayerHead_URP.mat", new Color(0.92f, 0.80f, 0.68f, 1f), 0.15f);
            Material playerAccentMat = CreateOrUpdateMaterial($"{MaterialsFolder}/PlayerAccent_URP.mat", new Color(0.16f, 0.20f, 0.26f, 1f), 0.45f);
            Material pedestalMat = CreateOrUpdateMaterial($"{MaterialsFolder}/Pedestal_URP.mat", new Color(0.42f, 0.44f, 0.48f, 1f), 0.2f);
            Material beaconMat = CreateOrUpdateMaterial($"{MaterialsFolder}/Beacon_URP.mat", new Color(0.85f, 0.85f, 0.85f, 1f), 0.35f);
            Material ringMat = CreateOrUpdateMaterial($"{MaterialsFolder}/Ring_URP.mat", new Color(0.50f, 0.52f, 0.56f, 1f), 0.25f);

            Scene scene = EditorSceneManager.OpenScene(StartupScenePath, OpenSceneMode.Single);

            // Clean previously generated objects so rebuild is idempotent.
            DestroyRootIfExists(scene, "WorldEnvironment");
            DestroyRootIfExists(scene, "Player");
            DestroyRootIfExists(scene, "TinySweetBootstrap");

            // 1. World environment: Ground + Plaza + 12 Settlement Markers
            var envRoot = new GameObject("WorldEnvironment");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(envRoot.transform, false);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(90f, 1f, 90f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            var plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plaza.name = "CentralPlaza";
            plaza.transform.SetParent(envRoot.transform, false);
            plaza.transform.position = new Vector3(0f, 0.01f, 0f);
            plaza.transform.localScale = new Vector3(10f, 0.02f, 10f);
            UnityEngine.Object.DestroyImmediate(plaza.GetComponent<Collider>());
            plaza.GetComponent<Renderer>().sharedMaterial = plazaMat;

            var markersRoot = new GameObject("SettlementMarkers");
            markersRoot.transform.SetParent(envRoot.transform, false);

            var markerList = new List<SettlementMarker>(12);
            var settlementNames = World.SettlementNames;

            for (int i = 0; i < settlementNames.Count; i++)
            {
                Vector3 pos;
                if (i == 0)
                {
                    // Place Settlement 0 (第七避难所) directly in front of player spawn.
                    pos = new Vector3(0f, 0f, 9.0f);
                }
                else
                {
                    float angleDeg = i * 30.0f;
                    float rad = angleDeg * Mathf.Deg2Rad;
                    float radius = 22.0f;
                    pos = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);
                }

                var markerGo = new GameObject($"Settlement_{i:00}_{settlementNames[i]}");
                markerGo.transform.SetParent(markersRoot.transform, false);
                markerGo.transform.position = pos;

                var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "Ring";
                ring.transform.SetParent(markerGo.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                ring.transform.localScale = new Vector3(3.2f, 0.03f, 3.2f);
                UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
                var ringRenderer = ring.GetComponent<Renderer>();
                ringRenderer.sharedMaterial = ringMat;

                var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pedestal.name = "Pedestal";
                pedestal.transform.SetParent(markerGo.transform, false);
                pedestal.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                pedestal.transform.localScale = new Vector3(1.6f, 0.18f, 1.6f);
                pedestal.GetComponent<Renderer>().sharedMaterial = pedestalMat;

                var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.name = "Beacon";
                beacon.transform.SetParent(markerGo.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 1.95f, 0f);
                beacon.transform.localScale = new Vector3(0.55f, 1.6f, 0.55f);
                var beaconRenderer = beacon.GetComponent<Renderer>();
                beaconRenderer.sharedMaterial = beaconMat;

                var marker = markerGo.AddComponent<SettlementMarker>();
                marker.Configure(i, SettlementColors[i % SettlementColors.Length], beaconRenderer, beacon.transform, ringRenderer);
                markerList.Add(marker);
            }

            // 2. Player with CharacterController + visible placeholder third-person rig
            var playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(0f, 0.05f, 0f);
            playerGo.transform.rotation = Quaternion.identity;

            var cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.08f;

            var visuals = new GameObject("Visuals");
            visuals.transform.SetParent(playerGo.transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(visuals.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            body.transform.localScale = new Vector3(0.68f, 0.62f, 0.68f);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = playerBodyMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(visuals.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.54f, 0f);
            head.transform.localScale = new Vector3(0.46f, 0.46f, 0.46f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = playerHeadMat;

            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(visuals.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.56f, 0.19f);
            visor.transform.localScale = new Vector3(0.32f, 0.12f, 0.14f);
            UnityEngine.Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.GetComponent<Renderer>().sharedMaterial = playerAccentMat;

            var pack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pack.name = "Backpack";
            pack.transform.SetParent(visuals.transform, false);
            pack.transform.localPosition = new Vector3(0f, 0.96f, -0.34f);
            pack.transform.localScale = new Vector3(0.44f, 0.50f, 0.24f);
            UnityEngine.Object.DestroyImmediate(pack.GetComponent<Collider>());
            pack.GetComponent<Renderer>().sharedMaterial = playerAccentMat;

            // 3. Wire Main Camera with ThirdPersonCamera
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            var tpc = mainCam.GetComponent<ThirdPersonCamera>();
            if (tpc == null)
            {
                tpc = mainCam.gameObject.AddComponent<ThirdPersonCamera>();
            }
            tpc.Configure(playerGo.transform);

            var controller = playerGo.AddComponent<ThirdPersonController>();
            controller.Configure(mainCam.transform);

            // 4. Bootstrap object with SocietyRuntime + SettlementOverviewHud
            var bootstrapGo = new GameObject("TinySweetBootstrap");
            var runtime = bootstrapGo.AddComponent<SocietyRuntime>();
            runtime.Configure(playerGo.transform, markerList.ToArray(), 7301);

            var hud = bootstrapGo.AddComponent<SettlementOverviewHud>();
            hud.Configure(runtime);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, StartupScenePath))
            {
                throw new InvalidOperationException($"Failed to save scene {StartupScenePath}");
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(StartupScenePath, true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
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

        private static Material CreateOrUpdateMaterial(string assetPath, Color baseColor, float smoothness)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new InvalidOperationException("Shader 'Universal Render Pipeline/Lit' not found. Is URP installed?");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void DestroyRootIfExists(Scene scene, string rootName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (string.Equals(root.name, rootName, StringComparison.Ordinal))
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
    }
}
