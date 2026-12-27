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
    /// and attach external Humanoid survivor models onto ThirdPersonController.
    /// </summary>
    public static class ModelSlotTool
    {
        public const string Shelter07ModelsFolder = "Assets/Models/Shelter07";
        public const string CharactersModelsFolder = "Assets/Models/Characters";
        private static readonly string[] SupportedExtensions = { ".glb", ".gltf", ".fbx", ".prefab" };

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

            foreach (ModelSlot slot in slots)
            {
                if (slot == null || slot.Category != ModelSlotCategory.Shelter07 || string.IsNullOrWhiteSpace(slot.SlotId))
                {
                    continue;
                }

                if (assetsByName.TryGetValue(slot.SlotId, out string assetPath))
                {
                    if (ReplaceSlotWithAsset(slot, assetPath))
                    {
                        replacedCount++;
                    }
                }
                else
                {
                    unmatchedCount++;
                }
            }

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

            string fullAssets = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            string fullPicked = Path.GetFullPath(picked).Replace('\\', '/');
            if (!fullPicked.StartsWith(fullAssets, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("ModelSlotTool", "Asset must reside inside the Unity project's Assets/ folder.", "OK");
                return;
            }

            string assetPath = "Assets" + fullPicked.Substring(fullAssets.Length);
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

            Undo.RecordObject(slot, "Reset ModelSlot");
            slot.ClearReplacement();
            EditorUtility.SetDirty(slot);
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
            Debug.Log($"ModelSlotTool: Reset slot '{slot.SlotId}' to placeholder.");
        }

        [MenuItem("TinySweet/Models/Reset All Slots")]
        public static void ResetAllSlotsMenu()
        {
            ModelSlot[] slots = UnityEngine.Object.FindObjectsByType<ModelSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int count = 0;
            foreach (ModelSlot slot in slots)
            {
                if (slot == null) continue;
                slot.ClearReplacement();
                EditorUtility.SetDirty(slot);
                EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
                count++;
            }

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

            if (modelAsset == null)
            {
                EditorUtility.DisplayDialog(
                    "ModelSlotTool",
                    "Select a Humanoid .fbx, .glb, or .prefab character asset in Project View first (e.g., under Assets/Models/Characters/).",
                    "OK");
                return;
            }

            ThirdPersonController controller = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
            if (controller == null)
            {
                EditorUtility.DisplayDialog("ModelSlotTool", "No ThirdPersonController found in the open scene(s). Open WorldMap_Master.unity first.", "OK");
                return;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(modelAsset);
            }

            Undo.RegisterCreatedObjectUndo(instance, "Attach Character Model");
            controller.AttachCharacterModel(instance);
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
            Debug.Log($"ModelSlotTool: Attached '{modelAsset.name}' to Player/CharacterModelMount.");
        }

        public static bool ReplaceSlotWithAsset(ModelSlot slot, string assetPath)
        {
            if (slot == null || string.IsNullOrWhiteSpace(assetPath))
            {
                return false;
            }

            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (modelPrefab == null)
            {
                Debug.LogWarning($"ModelSlotTool: Could not load GameObject prefab from '{assetPath}' (ensure glTFast/FBX import succeeded).");
                return false;
            }

            if (slot.CustomModelRoot == null)
            {
                var customRoot = new GameObject("CustomModelRoot");
                customRoot.transform.SetParent(slot.transform, false);
                slot.Configure(slot.SlotId, slot.Category, slot.PlaceholderRoot, customRoot.transform, slot.FitToPlaceholderBounds, slot.KeepPlaceholderColliders);
            }

            slot.ClearReplacement();

            GameObject instance = PrefabUtility.InstantiatePrefab(modelPrefab, slot.CustomModelRoot) as GameObject;
            if (instance == null)
            {
                instance = UnityEngine.Object.Instantiate(modelPrefab, slot.CustomModelRoot);
            }

            slot.AlignAndFitInstance(instance);
            slot.SetPlaceholderVisualsActive(false);
            slot.SourceAssetPath = assetPath;

            EditorUtility.SetDirty(slot);
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
            Debug.Log($"ModelSlotTool: Replaced slot '{slot.SlotId}' with '{assetPath}'.");
            return true;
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

                    string rel = "Assets" + Path.GetFullPath(file).Substring(Path.GetFullPath(Application.dataPath).Length).Replace('\\', '/');
                    lookup[stem] = rel;
                }
            }

            return lookup;
        }
    }
}
