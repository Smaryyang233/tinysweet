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

            SetPlaceholderVisualsActiveWithUndo(slot, false, undoName);
            Undo.RecordObject(slot, undoName);
            slot.SourceAssetPath = assetPath;

            EditorUtility.SetDirty(slot);
            EditorSceneManager.MarkSceneDirty(slot.gameObject.scene);
            Debug.Log($"ModelSlotTool: Replaced slot '{slot.SlotId}' with '{assetPath}'.");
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
