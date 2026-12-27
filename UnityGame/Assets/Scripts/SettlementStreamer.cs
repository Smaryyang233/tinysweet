using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TinySweet.UnityGame
{
    /// <summary>
    /// Distance-based additive multi-scene streamer with hysteresis across the 12 settlements.
    /// Safely ignores future settlements whose sub-scene assets are not yet built or registered.
    /// </summary>
    public sealed class SettlementStreamer : MonoBehaviour
    {
        private enum StreamState
        {
            Unloaded,
            Loading,
            Loaded,
            Unloading
        }

        public static SettlementStreamer Current { get; private set; }

        [SerializeField] private Transform playerTransform;
        [SerializeField] private bool preloadOriginSettlement = true;
        [SerializeField] private float checkIntervalSeconds = 0.2f;
        [SerializeField] private bool skipAlreadyLoadedEditorScenes = true;

        private readonly Dictionary<int, StreamState> _states = new Dictionary<int, StreamState>();
        private readonly HashSet<int> _loadedIndices = new HashSet<int>();
        private float _checkTimer;

        public event Action<int, Scene> SettlementLoaded;
        public event Action<int> SettlementUnloaded;

        public Transform PlayerTransform => playerTransform;
        public IReadOnlyCollection<int> LoadedSettlementIndices => _loadedIndices;

        public bool IsBusy
        {
            get
            {
                foreach (var state in _states.Values)
                {
                    if (state == StreamState.Loading || state == StreamState.Unloading)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public void Configure(Transform player, bool preloadOrigin = true)
        {
            playerTransform = player;
            preloadOriginSettlement = preloadOrigin;
        }

        private void Awake()
        {
            Current = this;
            InitializeStates();
        }

        private void Start()
        {
            if (playerTransform == null)
            {
                var controller = FindFirstObjectByType<ThirdPersonController>();
                if (controller != null)
                {
                    playerTransform = controller.transform;
                }
            }

            SyncAlreadyOpenScenes();

            if (preloadOriginSettlement)
            {
                EnsureSettlementLoaded(0);
            }

            EvaluateStreaming();
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        private void Update()
        {
            _checkTimer += Time.deltaTime;
            if (_checkTimer >= checkIntervalSeconds)
            {
                _checkTimer = 0f;
                EvaluateStreaming();
            }
        }

        public bool IsSettlementLoaded(int index)
        {
            return _states.TryGetValue(index, out StreamState state) && state == StreamState.Loaded;
        }

        public Scene GetLoadedScene(int index)
        {
            if (index < 0 || index >= WorldMapCatalog.Settlements.Count)
            {
                return default;
            }

            string path = WorldMapCatalog.Settlements[index].SceneAssetPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                return default;
            }

            return SceneManager.GetSceneByPath(path);
        }

        public bool CanStreamScene(SettlementLocation loc)
        {
            if (!loc.HasSceneAsset)
            {
                return false;
            }

            return SceneUtility.GetBuildIndexByScenePath(loc.SceneAssetPath) >= 0;
        }

        public void EnsureSettlementLoaded(int index)
        {
            if (index < 0 || index >= WorldMapCatalog.Settlements.Count)
            {
                return;
            }

            InitializeStates();
            SettlementLocation loc = WorldMapCatalog.Settlements[index];
            if (!CanStreamScene(loc))
            {
                return;
            }

            Scene existing = SceneManager.GetSceneByPath(loc.SceneAssetPath);
            if (existing.IsValid() && existing.isLoaded)
            {
                _states[index] = StreamState.Loaded;
                _loadedIndices.Add(index);
                return;
            }

            if (_states[index] == StreamState.Unloaded)
            {
                BeginLoad(loc);
            }
        }

        public void EvaluateStreaming()
        {
            InitializeStates();
            if (playerTransform == null)
            {
                return;
            }

            Vector3 playerPos = playerTransform.position;
            var settlements = WorldMapCatalog.Settlements;
            for (int i = 0; i < settlements.Count; i++)
            {
                SettlementLocation loc = settlements[i];
                if (!CanStreamScene(loc))
                {
                    continue;
                }

                Vector3 delta = loc.WorldPosition - playerPos;
                delta.y = 0f;
                float dist = delta.magnitude;

                StreamState state = _states[i];
                if (state == StreamState.Unloaded && dist <= loc.LoadRadius)
                {
                    BeginLoad(loc);
                }
                else if (state == StreamState.Loaded && dist >= loc.UnloadRadius)
                {
                    BeginUnload(loc);
                }
            }
        }

        public string GetLoadedSummaryText()
        {
            if (_loadedIndices.Count == 0)
            {
                return "仅荒原主图 (无子场景)";
            }

            var names = new List<string>(_loadedIndices.Count);
            foreach (int idx in _loadedIndices)
            {
                if (idx >= 0 && idx < WorldMapCatalog.Settlements.Count)
                {
                    names.Add($"[{idx:00}]{WorldMapCatalog.Settlements[idx].Name}");
                }
            }
            names.Sort(StringComparer.Ordinal);
            return string.Join(", ", names);
        }

        private void InitializeStates()
        {
            if (_states.Count == WorldMapCatalog.Settlements.Count)
            {
                return;
            }

            for (int i = 0; i < WorldMapCatalog.Settlements.Count; i++)
            {
                if (!_states.ContainsKey(i))
                {
                    _states[i] = StreamState.Unloaded;
                }
            }
        }

        private void SyncAlreadyOpenScenes()
        {
            if (!skipAlreadyLoadedEditorScenes)
            {
                return;
            }

            var settlements = WorldMapCatalog.Settlements;
            for (int i = 0; i < settlements.Count; i++)
            {
                SettlementLocation loc = settlements[i];
                if (!loc.HasSceneAsset)
                {
                    continue;
                }

                Scene existing = SceneManager.GetSceneByPath(loc.SceneAssetPath);
                if (existing.IsValid() && existing.isLoaded)
                {
                    _states[i] = StreamState.Loaded;
                    _loadedIndices.Add(i);
                }
            }
        }

        private void BeginLoad(SettlementLocation loc)
        {
            Scene existing = SceneManager.GetSceneByPath(loc.SceneAssetPath);
            if (existing.IsValid() && existing.isLoaded)
            {
                _states[loc.Index] = StreamState.Loaded;
                _loadedIndices.Add(loc.Index);
                SettlementLoaded?.Invoke(loc.Index, existing);
                return;
            }

            _states[loc.Index] = StreamState.Loading;
            AsyncOperation op = SceneManager.LoadSceneAsync(loc.SceneAssetPath, LoadSceneMode.Additive);
            if (op == null)
            {
                _states[loc.Index] = StreamState.Unloaded;
                Debug.LogWarning($"SettlementStreamer: LoadSceneAsync returned null for {loc.SceneAssetPath}");
                return;
            }

            int settlementIndex = loc.Index;
            string scenePath = loc.SceneAssetPath;
            op.completed += _ =>
            {
                if (this == null)
                {
                    return;
                }

                Scene loaded = SceneManager.GetSceneByPath(scenePath);
                if (loaded.IsValid() && loaded.isLoaded)
                {
                    _states[settlementIndex] = StreamState.Loaded;
                    _loadedIndices.Add(settlementIndex);
                    SettlementLoaded?.Invoke(settlementIndex, loaded);
                }
                else
                {
                    _states[settlementIndex] = StreamState.Unloaded;
                    _loadedIndices.Remove(settlementIndex);
                }
            };
        }

        private void BeginUnload(SettlementLocation loc)
        {
            Scene existing = SceneManager.GetSceneByPath(loc.SceneAssetPath);
            if (!existing.IsValid() || !existing.isLoaded)
            {
                _states[loc.Index] = StreamState.Unloaded;
                _loadedIndices.Remove(loc.Index);
                return;
            }

            _states[loc.Index] = StreamState.Unloading;
            _loadedIndices.Remove(loc.Index);
            AsyncOperation op = SceneManager.UnloadSceneAsync(existing);
            if (op == null)
            {
                _states[loc.Index] = StreamState.Loaded;
                _loadedIndices.Add(loc.Index);
                return;
            }

            int settlementIndex = loc.Index;
            op.completed += _ =>
            {
                if (this == null)
                {
                    return;
                }

                _states[settlementIndex] = StreamState.Unloaded;
                _loadedIndices.Remove(settlementIndex);
                SettlementUnloaded?.Invoke(settlementIndex);
            };
        }
    }
}
