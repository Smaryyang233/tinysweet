using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinySweet.UnityGame.Editor
{
    /// <summary>
    /// One-click Editor pipeline to swap ModelSlot placeholders with .glb/.gltf/.fbx assets
    /// and attach external Humanoid survivor models onto ThirdPersonController with full Undo support.
    /// </summary>
    public static class ModelSlotTool
    {
        public const string Shelter07ModelsFolder = "Assets/Models/Shelter07";
        public const string CharactersModelsFolder = "Assets/Models/Characters";
        private static readonly string[] SupportedExtensions = { ".glb", ".gltf", ".fbx", ".prefab" };

        public static bool IsUnderAssetsFolder(string fullPath, string assetsDataPath)
        {
            return TryConvertFullPathToAssetPath(fullPath, assetsDataPath, out _);
        }

        public static bool TryConvertFullPathToAssetPath(string fullPath, string assetsDataPath, out string assetPath)
        {
            assetPath = string.Empty;
            if (string.IsNullOrWhiteSpace(fullPath) || string.IsNullOrWhiteSpace(assetsDataPath))
            {
                return false;
            }

            string normalizedAssets = Path.GetFullPath(assetsDataPath).Replace('\\', '/').TrimEnd('/');
            string normalizedPicked = Path.GetFullPath(fullPath).Replace('\\', '/');
            string assetsPrefix = normalizedAssets + "/";

            if (!normalizedPicked.StartsWith(assetsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string relative = normalizedPicked.Substring(assetsPrefix.Length);
            if (string.IsNullOrWhiteSpace(relative))
            {
                return false;
            }

            assetPath = "Assets/" + relative;
            return true;
        }

        public static bool IsPersistentModelAsset(UnityEngine.Object obj)
        {
            return obj is GameObject && AssetDatabase.Contains(obj);
        }

        [MenuItem("TinySweet/Models/Apply All Realistic Models (Master + Shelter07)")]
        public static void ApplyAllRealisticModelsAndSave()
        {
            // 1. Replace all Shelter07 slots in Settlement_00_Shelter07.unity and fix URP materials + brighten indoor lights
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, SceneBuilder.Shelter07ScenePath)))
            {
                var shelterScene = EditorSceneManager.OpenScene(SceneBuilder.Shelter07ScenePath, OpenSceneMode.Single);
                ScanAndReplaceShelter07Slots();
                FixAllMagentaMaterialsInScene();
                BrightenShelter07IndoorLights();
                EditorSceneManager.SaveScene(shelterScene);
            }

            // 2. Open WorldMap_Master.unity, attach survivor_player.glb to Player, fix URP materials & brighten exposure
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, SceneBuilder.StartupScenePath)))
            {
                var masterScene = EditorSceneManager.OpenScene(SceneBuilder.StartupScenePath, OpenSceneMode.Single);
                var playerModels = BuildModelLookup(CharactersModelsFolder);
                if (playerModels.TryGetValue("survivor_player", out string playerPath))
                {
                    GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
                    ThirdPersonController controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
                    if (controller != null && controller.BoundAnimator != null && controller.BoundAnimator.isHuman)
                    {
                        // Keep an existing Mixamo avatar, controller and clip settings.
                        EnsureUrpMaterials(controller.BoundAnimator.gameObject, "survivor_player");
                    }
                    else if (modelAsset != null && controller != null)
                    {
                        Selection.activeObject = modelAsset;
                        ApplySelectedCharacterModelToPlayer();
                        if (controller.CharacterModelMount != null)
                        {
                            NormalizeCharacterHeight(controller.CharacterModelMount.gameObject, 1.78f);
                            EnsureUrpMaterials(controller.CharacterModelMount.gameObject, "survivor_player");
                        }
                    }
                }
                FixAllMagentaMaterialsInScene();
                BrightenWastelandLighting();
                EditorSceneManager.SaveScene(masterScene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("ModelSlotTool: Applied all Shelter07 + Player realistic .glb models with URP Lit materials and saved scenes.");
        }

        private static void NormalizeCharacterHeight(GameObject mountRoot, float targetHeight)
        {
            if (mountRoot == null || mountRoot.transform.childCount == 0) return;
            Transform model = mountRoot.transform.GetChild(0);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            if (b.size.y > 0.01f)
            {
                float s = targetHeight / b.size.y;
                model.localScale = Vector3.one * s;
                // Recompute bounds after scaling and seat feet at y = 0
                Bounds b2 = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b2.Encapsulate(rends[i].bounds);
                float lift = mountRoot.transform.position.y - b2.min.y;
                model.position += new Vector3(0f, lift, 0f);
            }
        }

        [MenuItem("TinySweet/Lighting/Brighten Indoor Shelter Lights")]
        public static void BrightenIndoorShelterLightsMenu()
        {
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, SceneBuilder.Shelter07ScenePath)))
            {
                var s = EditorSceneManager.OpenScene(SceneBuilder.Shelter07ScenePath, OpenSceneMode.Single);
                BrightenShelter07IndoorLights();
                EditorSceneManager.SaveScene(s);
            }
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, SceneBuilder.StartupScenePath)))
            {
                var m = EditorSceneManager.OpenScene(SceneBuilder.StartupScenePath, OpenSceneMode.Single);
                BrightenWastelandLighting();
                EditorSceneManager.SaveScene(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ModelSlotTool: Boosted Shelter 07 indoor overhead lighting & wasteland exposure.");
        }

        internal static void BrightenShelter07IndoorLights()
        {
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Point)
                {
                    l.intensity = Mathf.Max(l.intensity, 18.0f);
                    l.range = Mathf.Max(l.range, 26.0f);
                    EditorUtility.SetDirty(l);
                }
                else if (l.type == LightType.Spot)
                {
                    l.intensity = Mathf.Max(l.intensity, 22.0f);
                    l.range = Mathf.Max(l.range, 28.0f);
                    EditorUtility.SetDirty(l);
                }
            }

            // Ensure bright industrial ceiling fill lights exist across Shelter 07 zones
            GameObject rig = GameObject.Find("Shelter07_BrightFillLights");
            if (rig == null)
            {
                rig = new GameObject("Shelter07_BrightFillLights");
            }
            else
            {
                for (int i = rig.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(rig.transform.GetChild(i).gameObject);
                }
            }

            (string name, Vector3 pos, Color color, float intensity, float range)[] lamps =
            {
                ("Fill_MainHall_Center", new Vector3(0f, 6.2f, 0f), new Color(1.0f, 0.96f, 0.88f), 26f, 32f),
                ("Fill_NorthGate", new Vector3(0f, 5.8f, 11.5f), new Color(0.95f, 0.97f, 1.0f), 22f, 26f),
                ("Fill_EastMarket", new Vector3(9.5f, 5.4f, 1.0f), new Color(1.0f, 0.92f, 0.78f), 24f, 26f),
                ("Fill_SouthDorm", new Vector3(0f, 5.2f, -9.5f), new Color(1.0f, 0.77f, 0.53f), 22f, 26f),
                ("Fill_WestUtility", new Vector3(-9.0f, 5.4f, 1.0f), new Color(0.71f, 0.86f, 1.0f), 20f, 26f),
            };

            foreach (var (n, p, c, inten, rng) in lamps)
            {
                var go = new GameObject(n);
                go.transform.SetParent(rig.transform, false);
                go.transform.localPosition = p;
                var lt = go.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = c;
                lt.intensity = inten;
                lt.range = rng;
                lt.shadows = LightShadows.None;
            }
        }

        private static void BrightenWastelandLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.78f, 0.84f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.60f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.38f, 1f);
            RenderSettings.fogDensity = 0.0025f;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional && l.intensity < 2.2f) l.intensity = 2.35f;
                else if (l.type == LightType.Point && l.intensity < 14.0f) { l.intensity = 16.0f; l.range = Mathf.Max(l.range, 24.0f); }
            }
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/WastelandProfile.asset");
            if (profile != null && profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var adj))
            {
                adj.postExposure.overrideState = true;
                adj.postExposure.value = 0.80f;
                adj.saturation.value = -6.0f;
                EditorUtility.SetDirty(adj);
                EditorUtility.SetDirty(profile);
            }
        }

        private static void FixAllMagentaMaterialsInScene()
        {
            foreach (ModelSlot slot in UnityEngine.Object.FindObjectsByType<ModelSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (slot != null && slot.CustomModelRoot != null && slot.CustomModelRoot.childCount > 0)
                {
                    EnsureUrpMaterials(slot.CustomModelRoot.gameObject, slot.SlotId);
                }
            }
        }

        internal static void EnsureUrpMaterials(GameObject root, string slotId)
        {
            if (root == null || AssetDatabase.Contains(root)) return;
            var upgrades = new Dictionary<Material, Material>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null)
                    {
                        materials[i] = AssetDatabase.LoadAssetAtPath<Material>(
                            "Assets/Materials/Wasteland/Mat_Canvas.mat");
                    }
                    else
                    {
                        if (!PaintMaterial.NeedsUpgrade(source)) continue;
                        if (!upgrades.TryGetValue(source, out var lit))
                            upgrades[source] = lit = PaintMaterial.Upgrade(source);
                        materials[i] = lit;
                    }
                    changed = true;
                }
                if (!changed) continue;
                Undo.RecordObject(renderer, "Upgrade " + slotId + " materials");
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                EditorUtility.SetDirty(renderer);
            }
        }

        [MenuItem("TinySweet/Models/Scan & Replace Shelter07 Slots")]
        public static void ScanAndReplaceShelter07Slots()
        {
            ModelSlot[] slots = UnityEngine.Object.FindObjectsByType<ModelSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (slots.Length == 0)
            {
                Debug.LogWarning("ModelSlotTool: No ModelSlot components found in currently open scene(s). Open Settlement_00_Shelter07.unity first.");
                return;
            }

            var assetsByName = BuildModelLookup(Shelter07ModelsFolder);
            int replacedCount = 0;
            int unmatchedCount = 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Scan & Replace Shelter07 Slots");

            foreach (ModelSlot slot in slots)
            {
                if (slot == null || slot.Category != ModelSlotCategory.Shelter07 || string.IsNullOrWhiteSpace(slot.SlotId))
                {
                    continue;
                }

                if (assetsByName.TryGetValue(slot.SlotId, out string assetPath))
                {
                    if (ReplaceSlotWithAssetInternal(slot, assetPath, "Scan & Replace Shelter07 Slots"))
                    {
                        replacedCount++;
                    }
                }
                else
                {
                    unmatchedCount++;
                }
            }

            Undo.CollapseUndoOperations(group);
            Debug.Log($"ModelSlotTool: Scan complete. Replaced {replacedCount} slot(s); {unmatchedCount} slot(s) currently using placeholder geometry.");
        }

        [MenuItem("TinySweet/Models/Replace Selected Slot With Asset...")]
        public static void ReplaceSelectedSlotWithAssetMenu()
        {
            GameObject selected = Selection.activeGameObject;
            ModelSlot slot = selected != null ? selected.GetComponentInParent<ModelSlot>() : null;
            if (slot == null)
            {
                EditorUtility.DisplayDialog("ModelSlotTool", "Select a GameObject containing (or inside) a ModelSlot first.", "OK");
                return;
            }

            string picked = EditorUtility.OpenFilePanel("Select .glb / .gltf / .fbx / .prefab inside Assets/", Application.dataPath, "");
            if (string.IsNullOrWhiteSpace(picked))
            {
                return;
            }

            if (!TryConvertFullPathToAssetPath(picked, Application.dataPath, out string assetPath))
            {
                EditorUtility.DisplayDialog("ModelSlotTool", "Asset must reside inside the Unity project's Assets/ folder.", "OK");
                return;
            }

            if (!ReplaceSlotWithAsset(slot, assetPath))
            {
                EditorUtility.DisplayDialog("ModelSlotTool", $"Failed to load a valid model/prefab from {assetPath}.", "OK");
            }
        }

        [MenuItem("TinySweet/Models/Reset Selected Slot To Placeholder")]
        public static void ResetSelectedSlotMenu()
        {
            GameObject selected = Selection.activeGameObject;
            ModelSlot slot = selected != null ? selected.GetComponentInParent<ModelSlot>() : null;
            if (slot == null)
            {
                Debug.LogWarning("ModelSlotTool: No ModelSlot selected.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string undoName = "Reset Selected ModelSlot";
            Undo.SetCurrentGroupName(undoName);

            ClearSlotWithUndo(slot, undoName);
            EditorUtility.SetDirty(slot);
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);

            Undo.CollapseUndoOperations(group);
            Debug.Log($"ModelSlotTool: Reset slot '{slot.SlotId}' to placeholder.");
        }

        [MenuItem("TinySweet/Models/Reset All Slots")]
        public static void ResetAllSlotsMenu()
        {
            ModelSlot[] slots = UnityEngine.Object.FindObjectsByType<ModelSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string undoName = "Reset All ModelSlots";
            Undo.SetCurrentGroupName(undoName);

            foreach (ModelSlot slot in slots)
            {
                if (slot == null) continue;
                ClearSlotWithUndo(slot, undoName);
                EditorUtility.SetDirty(slot);
                EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
                count++;
            }

            Undo.CollapseUndoOperations(group);
            Debug.Log($"ModelSlotTool: Reset {count} slot(s) to placeholder geometry.");
        }

        [MenuItem("TinySweet/Models/Apply Selected Character Model To Player")]
        public static void ApplySelectedCharacterModelToPlayer()
        {
            GameObject modelAsset = Selection.activeObject as GameObject;
            if (modelAsset == null)
            {
                string path = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (!string.IsNullOrEmpty(path))
                {
                    modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }

            if (!IsPersistentModelAsset(modelAsset))
            {
                Debug.LogWarning("ModelSlotTool: Selected object is not a persistent project asset under Assets/.");
                EditorUtility.DisplayDialog(
                    "ModelSlotTool",
                    "Select a persistent Humanoid .fbx, .glb, or .prefab character asset in Project View first (e.g., under Assets/Models/Characters/). Scene objects are not accepted.",
                    "OK");
                return;
            }

            ThirdPersonController controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if (controller == null)
            {
                EditorUtility.DisplayDialog("ModelSlotTool", "No ThirdPersonController found in the open scene(s). Open WorldMap_Master.unity first.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string undoName = "Attach Character Model";
            Undo.SetCurrentGroupName(undoName);

            if (controller.CharacterModelMount != null)
            {
                for (int i = controller.CharacterModelMount.childCount - 1; i >= 0; i--)
                {
                    Undo.DestroyObjectImmediate(controller.CharacterModelMount.GetChild(i).gameObject);
                }
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(modelAsset);
            }

            Undo.RegisterCreatedObjectUndo(instance, undoName);
            Undo.RecordObject(controller, undoName);
            Undo.RecordObject(controller.transform, undoName);

            Animator rootAnimator = controller.GetComponent<Animator>();
            if (rootAnimator != null)
            {
                Undo.RecordObject(rootAnimator, undoName);
            }

            if (controller.FallbackVisualRoot != null)
            {
                Undo.RecordObject(controller.FallbackVisualRoot.gameObject, undoName);
            }

            EnsureUrpMaterials(instance, "survivor_player");
            controller.AttachCharacterModel(instance);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);

            Undo.CollapseUndoOperations(group);
            Debug.Log($"ModelSlotTool: Attached '{modelAsset.name}' to Player/CharacterModelMount.");
        }

        public static bool ReplaceSlotWithAsset(ModelSlot slot, string assetPath)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            string undoName = slot != null ? $"Replace ModelSlot {slot.SlotId}" : "Replace ModelSlot";
            Undo.SetCurrentGroupName(undoName);

            bool ok = ReplaceSlotWithAssetInternal(slot, assetPath, undoName);
            Undo.CollapseUndoOperations(group);
            return ok;
        }

        private static bool ReplaceSlotWithAssetInternal(ModelSlot slot, string assetPath, string undoName)
        {
            if (slot == null || string.IsNullOrWhiteSpace(assetPath))
            {
                return false;
            }

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (!IsPersistentModelAsset(modelPrefab))
            {
                Debug.LogWarning($"ModelSlotTool: Could not load GameObject prefab from '{assetPath}' (ensure glTFast/FBX import succeeded).");
                return false;
            }

            if (slot.CustomModelRoot == null)
            {
                var customRoot = new GameObject("CustomModelRoot");
                Undo.RegisterCreatedObjectUndo(customRoot, undoName);
                Undo.SetTransformParent(customRoot.transform, slot.transform, undoName);
                customRoot.transform.localPosition = Vector3.zero;
                customRoot.transform.localRotation = Quaternion.identity;
                customRoot.transform.localScale = Vector3.one;

                Undo.RecordObject(slot, undoName);
                slot.Configure(slot.SlotId, slot.Category, slot.PlaceholderRoot, customRoot.transform, slot.FitToPlaceholderBounds, slot.KeepPlaceholderColliders);
            }

            ClearSlotWithUndo(slot, undoName);

            GameObject instance = PrefabUtility.InstantiatePrefab(modelPrefab, slot.CustomModelRoot) as GameObject;
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(modelPrefab, slot.CustomModelRoot);
            }

            Undo.RegisterCreatedObjectUndo(instance, undoName);
            Undo.RecordObject(instance.transform, undoName);
            slot.AlignAndFitInstance(instance);
            EnsureUrpMaterials(instance, slot.SlotId);

            SetPlaceholderVisualsActiveWithUndo(slot, MountSmallGatePanel(slot), undoName);
            Undo.RecordObject(slot, undoName);
            slot.SourceAssetPath = assetPath;

            EditorUtility.SetDirty(slot);
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
            Debug.Log($"ModelSlotTool: Replaced slot '{slot.SlotId}' with '{assetPath}'.");
            return true;
        }

        // A closed, single-panel GLB can fit the depth of the rail but be far too
        // small to span the portal. Seat it on the left leaf, out of the walkable gap.
        internal static bool MountSmallGatePanel(ModelSlot slot)
        {
            if (slot.SlotId != "gate_07" || !slot.IsReplaced || !slot.FitToPlaceholderBounds ||
                slot.CustomModelRoot.childCount != 1 || slot.PlaceholderRoot == null) return false;
            var leaf = slot.PlaceholderRoot.Find("BlastLeaf_L");
            if (leaf == null) return false;
            var model = slot.CustomModelRoot.GetChild(0);
            var parts = model.GetComponentsInChildren<Renderer>(true);
            if (parts.Length == 0) return false;
            Bounds bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            var seat = leaf.position - slot.transform.forward * .46f;
            if (Vector3.Distance(bounds.center, seat) < .01f) return true;
            if (bounds.size.x > 2.25f || bounds.size.y > 2.05f ||
                Vector3.Distance(bounds.center - Vector3.up * bounds.extents.y, slot.transform.position) > .1f) return false;
            model.position += seat - bounds.center;
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);
            Debug.Log("TinySweet retained small gate panel on left leaf, central aisle clear");
            return true;
        }

        private static void ClearSlotWithUndo(ModelSlot slot, string undoName)
        {
            if (slot == null)
            {
                return;
            }

            slot.ReleaseRuntimeGltf();
            Undo.RecordObject(slot, undoName);

            if (slot.CustomModelRoot != null)
            {
                for (int i = slot.CustomModelRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject child = slot.CustomModelRoot.GetChild(i).gameObject;
                    Undo.DestroyObjectImmediate(child);
                }
            }

            slot.SourceAssetPath = string.Empty;
            SetPlaceholderVisualsActiveWithUndo(slot, true, undoName);
        }

        private static void SetPlaceholderVisualsActiveWithUndo(ModelSlot slot, bool visible, string undoName)
        {
            if (slot == null || slot.PlaceholderRoot == null)
            {
                return;
            }

            Renderer[] renderers = slot.PlaceholderRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    Undo.RecordObject(renderers[i], undoName);
                    renderers[i].enabled = visible;
                }
            }

            if (!slot.KeepPlaceholderColliders)
            {
                Collider[] colliders = slot.PlaceholderRoot.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null)
                    {
                        Undo.RecordObject(colliders[i], undoName);
                        colliders[i].enabled = visible;
                    }
                }
            }
        }

        private static Dictionary<string, string> BuildModelLookup(string folderPath)
        {
            var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                return lookup;
            }

            string fullFolder = Path.GetFullPath(folderPath);
            if (!Directory.Exists(fullFolder))
            {
                return lookup;
            }

            // Priority order: .glb > .gltf > .fbx > .prefab
            foreach (string ext in SupportedExtensions)
            {
                string[] files = Directory.GetFiles(fullFolder, "*" + ext, SearchOption.AllDirectories);
                foreach (string file in files)
                {
                    string stem = Path.GetFileNameWithoutExtension(file);
                    if (lookup.ContainsKey(stem))
                    {
                        continue;
                    }

                    if (TryConvertFullPathToAssetPath(file, Application.dataPath, out string rel))
                    {
                        lookup[stem] = rel;
                    }
                }
            }

            return lookup;
        }
    }
}
