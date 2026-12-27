using System;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace TinySweet.UnityGame
{
    public enum ModelSlotCategory
    {
        Shelter07 = 0,
        Characters = 1,
        Prop = 2
    }

    /// <summary>
    /// Named replaceable model slot for one-click Editor .glb/.gltf/.fbx swapping
    /// and optional runtime glTFast streaming without breaking scene colliders or transforms.
    /// </summary>
    public sealed class ModelSlot : MonoBehaviour
    {
        [SerializeField] private string slotId = string.Empty;
        [SerializeField] private ModelSlotCategory category = ModelSlotCategory.Shelter07;
        [SerializeField] private Transform placeholderRoot;
        [SerializeField] private Transform customModelRoot;
        [SerializeField] private bool fitToPlaceholderBounds = true;
        [SerializeField] private bool keepPlaceholderColliders = true;
        [SerializeField] private string sourceAssetPath = string.Empty;
        [SerializeField] private bool autoLoadRuntimeGltf;

        private GltfImport _runtimeGltf;
        private int _runtimeLoadGeneration;

        public string SlotId => slotId;
        public ModelSlotCategory Category => category;
        public Transform PlaceholderRoot => placeholderRoot;
        public Transform CustomModelRoot => customModelRoot;
        public bool FitToPlaceholderBounds => fitToPlaceholderBounds;
        public bool KeepPlaceholderColliders => keepPlaceholderColliders;
        public string SourceAssetPath
        {
            get => sourceAssetPath;
            set => sourceAssetPath = value ?? string.Empty;
        }
        public bool AutoLoadRuntimeGltf => autoLoadRuntimeGltf;
        public bool IsReplaced => customModelRoot != null && customModelRoot.childCount > 0;
        public bool HasOwnedRuntimeGltf => _runtimeGltf != null;

        public void Configure(
            string id,
            ModelSlotCategory slotCategory,
            Transform placeholder,
            Transform customRoot,
            bool fitBounds = true,
            bool keepColliders = true)
        {
            slotId = id ?? string.Empty;
            category = slotCategory;
            placeholderRoot = placeholder;
            customModelRoot = customRoot;
            fitToPlaceholderBounds = fitBounds;
            keepPlaceholderColliders = keepColliders;
        }

        private async void Start()
        {
            if (autoLoadRuntimeGltf && !IsReplaced && !string.IsNullOrWhiteSpace(sourceAssetPath))
            {
                await LoadRuntimeGltfAsync(sourceAssetPath);
            }
        }

        private void OnDestroy()
        {
            ReleaseRuntimeGltf();
        }

        public void ReleaseRuntimeGltf()
        {
            _runtimeLoadGeneration++;
            if (_runtimeGltf != null)
            {
                _runtimeGltf.Dispose();
                _runtimeGltf = null;
            }
        }

        public Bounds GetPlaceholderWorldBounds()
        {
            Transform root = placeholderRoot != null ? placeholderRoot : transform;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds combined = new Bounds(transform.position, Vector3.one);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combined = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(renderers[i].bounds);
                }
            }

            if (hasBounds)
            {
                return combined;
            }

            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] == null)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combined = colliders[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(colliders[i].bounds);
                }
            }

            return combined;
        }

        public void SetPlaceholderVisualsActive(bool visible)
        {
            if (placeholderRoot == null)
            {
                return;
            }

            Renderer[] renderers = placeholderRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].enabled = visible;
                }
            }

            if (!keepPlaceholderColliders)
            {
                Collider[] colliders = placeholderRoot.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                {
                    if (colliders[i] != null)
                    {
                        colliders[i].enabled = visible;
                    }
                }
            }
        }

        public void AlignAndFitInstance(GameObject instance)
        {
            if (instance == null || customModelRoot == null)
            {
                return;
            }

            instance.transform.SetParent(customModelRoot, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            if (!fitToPlaceholderBounds)
            {
                return;
            }

            Bounds targetBounds = GetPlaceholderWorldBounds();
            Renderer[] instanceRenderers = instance.GetComponentsInChildren<Renderer>(true);
            if (instanceRenderers.Length == 0)
            {
                return;
            }

            Bounds srcBounds = instanceRenderers[0].bounds;
            for (int i = 1; i < instanceRenderers.Length; i++)
            {
                srcBounds.Encapsulate(instanceRenderers[i].bounds);
            }

            Vector3 srcSize = srcBounds.size;
            Vector3 dstSize = targetBounds.size;
            float scale = 1f;
            float maxSrc = Mathf.Max(srcSize.x, Mathf.Max(srcSize.y, srcSize.z));
            if (maxSrc > 0.0001f)
            {
                float sx = srcSize.x > 0.0001f ? dstSize.x / srcSize.x : float.PositiveInfinity;
                float sy = srcSize.y > 0.0001f ? dstSize.y / srcSize.y : float.PositiveInfinity;
                float sz = srcSize.z > 0.0001f ? dstSize.z / srcSize.z : float.PositiveInfinity;
                float minScale = Mathf.Min(sx, Mathf.Min(sy, sz));
                if (!float.IsInfinity(minScale) && minScale > 0.0001f)
                {
                    scale = minScale;
                }
            }

            instance.transform.localScale = Vector3.one * scale;

            // Recompute bounds after scaling and align bottom-center to placeholder bottom-center.
            srcBounds = instanceRenderers[0].bounds;
            for (int i = 1; i < instanceRenderers.Length; i++)
            {
                srcBounds.Encapsulate(instanceRenderers[i].bounds);
            }

            Vector3 srcBottomCenter = new Vector3(srcBounds.center.x, srcBounds.min.y, srcBounds.center.z);
            Vector3 dstBottomCenter = new Vector3(targetBounds.center.x, targetBounds.min.y, targetBounds.center.z);
            instance.transform.position += (dstBottomCenter - srcBottomCenter);
        }

        public void ClearReplacement()
        {
            ClearReplacementInternal(bumpGeneration: true);
        }

        private void ClearReplacementInternal(bool bumpGeneration)
        {
            if (bumpGeneration)
            {
                _runtimeLoadGeneration++;
            }

            if (_runtimeGltf != null)
            {
                _runtimeGltf.Dispose();
                _runtimeGltf = null;
            }

            if (customModelRoot != null)
            {
                for (int i = customModelRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject child = customModelRoot.GetChild(i).gameObject;
                    if (Application.isPlaying)
                    {
                        Destroy(child);
                    }
                    else
                    {
                        DestroyImmediate(child);
                    }
                }
            }

            sourceAssetPath = string.Empty;
            SetPlaceholderVisualsActive(true);
        }

        /// <summary>
        /// Optional runtime glTFast loader for streaming external .glb/.gltf files directly into this slot.
        /// Retains GltfImport ownership on _runtimeGltf until ClearReplacement() or OnDestroy() so meshes,
        /// materials, and textures stay alive while the replacement is active.
        /// </summary>
        public async Task<bool> LoadRuntimeGltfAsync(string uriOrFilePath)
        {
            if (string.IsNullOrWhiteSpace(uriOrFilePath))
            {
                return false;
            }

            if (customModelRoot == null)
            {
                var customGo = new GameObject("CustomModelRoot");
                customGo.transform.SetParent(transform, false);
                customModelRoot = customGo.transform;
            }

            int generation = ++_runtimeLoadGeneration;
            GltfImport gltf = null;
            GameObject holder = null;

            try
            {
                IDeferAgent deferAgent = Application.isPlaying ? null : new UninterruptedDeferAgent();
                gltf = new GltfImport(deferAgent: deferAgent);
                bool loaded = await gltf.Load(uriOrFilePath);

                if (this == null || generation != _runtimeLoadGeneration)
                {
                    gltf.Dispose();
                    return false;
                }

                if (!loaded)
                {
                    gltf.Dispose();
                    Debug.LogWarning($"ModelSlot[{slotId}]: glTFast failed to load '{uriOrFilePath}'.");
                    return false;
                }

                holder = new GameObject($"{slotId}_RuntimeGltf");
                bool instantiated = await gltf.InstantiateMainSceneAsync(holder.transform);

                if (this == null || generation != _runtimeLoadGeneration)
                {
                    DestroySafe(holder);
                    gltf.Dispose();
                    return false;
                }

                if (!instantiated)
                {
                    DestroySafe(holder);
                    gltf.Dispose();
                    return false;
                }

                ClearReplacementInternal(bumpGeneration: false);
                _runtimeGltf = gltf;
                gltf = null;

                holder.transform.SetParent(customModelRoot, false);
                AlignAndFitInstance(holder);
                SetPlaceholderVisualsActive(false);
                sourceAssetPath = uriOrFilePath;
                return true;
            }
            catch (Exception ex)
            {
                DestroySafe(holder);
                gltf?.Dispose();
                Debug.LogWarning($"ModelSlot[{slotId}]: runtime glTFast exception for '{uriOrFilePath}': {ex.Message}");
                return false;
            }
        }

        private static void DestroySafe(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }
    }
}
