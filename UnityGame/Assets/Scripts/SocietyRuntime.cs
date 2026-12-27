using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TinySweet.Sim;
using UnityEngine;

namespace TinySweet.UnityGame
{
    public sealed class SettlementSummary
    {
        public int Index;
        public string Name;
        public string RegionTag;
        public Vector3 WorldPosition;
        public int ResidentCount;
        public string Districts;
        public string SampleSummary;
        public List<ResidentProfile> SampleResidents = new List<ResidentProfile>();
        public int Working;
        public int Eating;
        public int Market;
        public int Resting;
        public int Sleeping;
    }

    public sealed class SocietyRuntime : MonoBehaviour
    {
        public static SocietyRuntime Current { get; private set; }

        [SerializeField] private int worldSeed = 7301;
        [SerializeField] private float markerInteractRadius = 24.0f;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private SettlementStreamer streamer;
        [SerializeField] private SettlementMarker[] markers = Array.Empty<SettlementMarker>();

        public World World { get; private set; }
        public SettlementSummary[] Summaries { get; private set; } = Array.Empty<SettlementSummary>();
        public int NearbySettlementIndex { get; private set; } = -1;
        public float NearestMarkerDistance { get; private set; } = float.PositiveInfinity;
        public int SelectedSettlementIndex { get; private set; } = 0;

        public SettlementMarker[] Markers => markers;
        public SettlementStreamer Streamer => streamer;
        public Transform PlayerTransform => playerTransform;

        public void Configure(
            Transform player,
            SettlementMarker[] sceneMarkers,
            int seed = 7301,
            SettlementStreamer sceneStreamer = null)
        {
            playerTransform = player;
            markers = sceneMarkers ?? Array.Empty<SettlementMarker>();
            worldSeed = seed;
            streamer = sceneStreamer;
        }

        private void Awake()
        {
            Current = this;
            InitializeWorld(worldSeed);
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

            if (streamer == null)
            {
                streamer = GetComponent<SettlementStreamer>();
                if (streamer == null)
                {
                    streamer = FindFirstObjectByType<SettlementStreamer>();
                }
            }

            if (markers == null || markers.Length == 0)
            {
                markers = FindObjectsByType<SettlementMarker>(FindObjectsSortMode.None)
                    .OrderBy(m => m.SettlementIndex)
                    .ToArray();
            }

            UpdateProximity();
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
            UpdateProximity();
        }

        public void InitializeWorld(int seed)
        {
            worldSeed = seed;
            World = World.Create(seed);
            RefreshSummaries();
        }

        public bool LoadWorld(string path)
        {
            World loaded = Saves.Load(path, out bool backup);
            World = loaded;
            worldSeed = loaded.Seed;
            RefreshSummaries();
            return backup;
        }

        public void AdvanceMinutes(int minutes)
        {
            if (World == null || minutes <= 0)
            {
                return;
            }

            World.Advance(minutes);
            RefreshSummaries();
        }

        public void SelectSettlement(int index)
        {
            if (index >= 0 && index < World.SettlementNames.Count)
            {
                SelectedSettlementIndex = index;
                ApplyMarkerHighlights();
            }
        }

        public SettlementSummary GetActiveSummary()
        {
            if (Summaries == null || Summaries.Length == 0)
            {
                return null;
            }

            int idx = NearbySettlementIndex >= 0 ? NearbySettlementIndex : SelectedSettlementIndex;
            if (idx < 0 || idx >= Summaries.Length)
            {
                idx = 0;
            }

            return Summaries[idx];
        }

        public void UpdateProximity()
        {
            int previousNearby = NearbySettlementIndex;
            NearbySettlementIndex = -1;
            NearestMarkerDistance = float.PositiveInfinity;

            if (playerTransform != null)
            {
                Vector3 playerPos = playerTransform.position;
                int closestIndex = -1;
                float bestSq = float.PositiveInfinity;

                if (markers != null && markers.Length > 0)
                {
                    for (int i = 0; i < markers.Length; i++)
                    {
                        var marker = markers[i];
                        if (marker == null)
                        {
                            continue;
                        }

                        Vector3 delta = marker.transform.position - playerPos;
                        delta.y = 0f;
                        float distSq = delta.sqrMagnitude;
                        if (distSq < bestSq)
                        {
                            bestSq = distSq;
                            closestIndex = marker.SettlementIndex;
                        }
                    }
                }
                else
                {
                    closestIndex = WorldMapCatalog.FindNearest(playerPos, out float dist);
                    bestSq = dist * dist;
                }

                if (closestIndex >= 0)
                {
                    NearestMarkerDistance = Mathf.Sqrt(bestSq);
                    if (NearestMarkerDistance <= markerInteractRadius)
                    {
                        NearbySettlementIndex = closestIndex;
                        if (previousNearby != NearbySettlementIndex)
                        {
                            SelectedSettlementIndex = NearbySettlementIndex;
                        }
                    }
                }
            }

            ApplyMarkerHighlights();
        }

        public string SaveAndVerifyRoundTrip(string path)
        {
            if (World == null)
            {
                throw new InvalidOperationException("World is not initialized.");
            }

            string fullPath = Path.GetFullPath(path);
            Saves.Save(World, fullPath);
            World loaded = Saves.Load(fullPath, out bool usedBackup);
            if (usedBackup)
            {
                throw new InvalidOperationException("Expected primary save load without backup fallback.");
            }

            string originalDigest = Saves.Digest(World);
            string loadedDigest = Saves.Digest(loaded);
            if (!string.Equals(originalDigest, loadedDigest, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Digest mismatch: {originalDigest} != {loadedDigest}");
            }

            if (loaded.Minutes != World.Minutes || loaded.Seed != World.Seed || loaded.People.Length != World.Population)
            {
                throw new InvalidOperationException("Loaded world metadata mismatch.");
            }

            return loadedDigest;
        }

        public void RefreshSummaries()
        {
            if (World == null)
            {
                Summaries = Array.Empty<SettlementSummary>();
                return;
            }

            int townCount = World.SettlementNames.Count;
            var list = new SettlementSummary[townCount];
            var districtSets = new HashSet<string>[townCount];

            for (int t = 0; t < townCount; t++)
            {
                SettlementLocation loc = WorldMapCatalog.GetSettlement(t);
                list[t] = new SettlementSummary
                {
                    Index = t,
                    Name = World.SettlementNames[t],
                    RegionTag = loc.RegionTag,
                    WorldPosition = loc.WorldPosition
                };
                districtSets[t] = new HashSet<string>(StringComparer.Ordinal);
            }

            for (int id = 1; id <= World.Population; id++)
            {
                var resident = World.People[id - 1];
                int home = resident.Home;
                var summary = list[home];
                summary.ResidentCount++;

                switch (resident.State)
                {
                    case Activity.Working: summary.Working++; break;
                    case Activity.Eating: summary.Eating++; break;
                    case Activity.Market: summary.Market++; break;
                    case Activity.Resting: summary.Resting++; break;
                    case Activity.Sleeping: summary.Sleeping++; break;
                }

                var profile = World.Profile(id);
                districtSets[home].Add(profile.District);
                if (summary.SampleResidents.Count < 6)
                {
                    summary.SampleResidents.Add(profile);
                }
            }

            for (int t = 0; t < townCount; t++)
            {
                var summary = list[t];
                summary.Districts = string.Join(" / ", districtSets[t]);
                if (summary.SampleResidents.Count > 0)
                {
                    var sample = summary.SampleResidents[0];
                    summary.SampleSummary = $"{sample.Name} ({sample.District} · {sample.Occupation})";
                }
                else
                {
                    summary.SampleSummary = "无居民";
                }
            }

            Summaries = list;
        }

        private void ApplyMarkerHighlights()
        {
            if (markers == null)
            {
                return;
            }

            for (int i = 0; i < markers.Length; i++)
            {
                var marker = markers[i];
                if (marker == null)
                {
                    continue;
                }

                bool isNearby = marker.SettlementIndex == NearbySettlementIndex;
                bool isSelected = marker.SettlementIndex == SelectedSettlementIndex;
                marker.SetHighlighted(isNearby, isSelected);
            }
        }
    }
}
